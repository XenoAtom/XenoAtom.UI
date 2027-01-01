// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using Pomme;
using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;
using static Pomme.CoreGraphics;

namespace XenoAtom.UI.Metal;

/// <summary>Shows the frames of one window in its <c>CAMetalLayer</c>. It draws only the pixels that have changed, and does nothing for a frame that is the same as the last one.</summary>
/// <remarks>
/// <para>
/// When frames come faster than the display shows them and no image is free, <see cref="Present"/> answers <see cref="PresentResult.Later"/> at once. A window that waited for an image would
/// take no input meanwhile, and then show a frame that is old. <see cref="ImageReady"/> tells when there is one, and <see cref="Patience"/> lets a frame wait.
/// </para>
/// <para>
/// Metal does not promise that an image still has the pixels of an earlier frame. So the changes go into a picture of this object, which is copied into the image. A frame that changes
/// most pixels is drawn right into the image.
/// </para>
/// </remarks>
public sealed class MetalPresenter : IDisposable
{
    // With sRGB, transparent colors are mixed in linear light. The window server mixes the stored numbers, so a transparent window needs colors that are multiplied by their alpha after the encoding.
    internal const MTLPixelFormat OpaqueFormat = MTLPixelFormat.MTLPixelFormatBGRA8Unorm_sRGB;
    internal const MTLPixelFormat TransparentFormat = MTLPixelFormat.MTLPixelFormatBGRA8Unorm;

    // One frame can fail and the next one work. Then the GPU does not come back by itself.
    private const int MaxFailures = 2;

    private readonly MetalGraphics _graphics;
    private readonly CAMetalLayer _layer;
    private readonly DrawableSource _images;
    private readonly ShownFrames _shown;
    private readonly RedrawHistory _history = new();
    private GpuMeter.WindowMeter? _meter;

    // The layer has the device of the renderer.
    private bool _isConnected;
    private Size32 _size;
    private bool _isInTransaction;

    // The picture that has all pixels, and how many frames were shown since it was drawn into.
    private MTLTextureProtocol _picture;
    private int _pictureAge;

    // The commands whose end nobody has looked at, and how many in a row have failed.
    private readonly Queue<MTLCommandBufferProtocol> _commands = new(8);
    private int _failures;

    // The device was lost, and this window has shown nothing on the new one yet.
    private bool _isRetry;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="MetalPresenter"/> class.</summary>
    /// <param name="graphics">The GPU.</param>
    /// <param name="layer">The layer of the window, which this object keeps and sets up. Nobody else draws into it.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public MetalPresenter(MetalGraphics graphics, CAMetalLayer layer) : this(graphics, layer, isTransparent: false)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MetalPresenter"/> class, for a window through which what is behind it can be seen.</summary>
    /// <param name="graphics">The GPU.</param>
    /// <param name="layer">The layer of the window, which this object keeps and sets up. Nobody else draws into it.</param>
    /// <param name="isTransparent">Whether a transparent part of a frame shows what is behind the window.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public MetalPresenter(MetalGraphics graphics, CAMetalLayer layer, bool isTransparent)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        if (layer.IsNull)
        {
            throw new ArgumentNullException(nameof(layer));
        }

        (_graphics, _layer, IsTransparent) = (graphics, layer, isTransparent);
        objc_retain(layer);
        _shown = new ShownFrames();

        // The thread of the images can still be in a call of the layer after the end of this object.
        _images = new DrawableSource(GetNextImage, static image => objc_release(new ObjCObject(image)), () => objc_release(layer));
        graphics.Add(this);
    }

    /// <summary>
    /// Gets or sets how long <see cref="Present"/> waits for an image when none is free. It is zero, except where the system waits for a frame, such as while the user drags the edge of a
    /// window. Then the frame also comes to the screen together with the new size of the window.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan Patience
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            field = value;
        }
    }

    /// <summary>
    /// Gets or sets what is called after <see cref="Present"/> has answered <see cref="PresentResult.Later"/>, when it is worth to present again: an image is free, or the system has given none
    /// for about a second. It is called on another thread.
    /// </summary>
    public Action? ImageReady
    {
        get => _images.Ready;
        set => _images.Ready = value;
    }

    /// <summary>Gets or sets what is called with the image of each frame before the GPU gets it, so that a test can copy it, or play an error.</summary>
    internal Action<MTLCommandBufferProtocol, MTLTextureProtocol>? Showing { get; set; }

    /// <summary>Gets how many frames the GPU has got whose end nobody has looked at yet.</summary>
    internal int WatchedFrames => _commands.Count;

    /// <summary>Gets whether an image waits for the next frame.</summary>
    internal bool HasImage => _images.HasImage;

    /// <summary>Gets whether <see cref="Rest"/> would give memory back: a picture of this object, which has the size of the window.</summary>
    public bool CanRest => _picture.Handle != 0;

    /// <summary>Gets whether what is behind the window is seen through a transparent part of a frame.</summary>
    public bool IsTransparent { get; }

    /// <summary>Gets how many frames the window system has got. One that is the same as the last one is not given to it.</summary>
    public long FrameCount { get; private set; }

    /// <summary>Gets which pixels of the last frame can differ from the one that the window system got before it. All pixels can differ in the first frame, and in the first one with another size.</summary>
    public PixelArea LastChanges { get; private set; }

    /// <summary>Gets how long the last frame that the window system got has waited for an image. Without a <see cref="Patience"/> this is next to nothing.</summary>
    public TimeSpan LastWait { get; private set; }

    /// <summary>Gets how many frames the window system has got that the display has not shown yet.</summary>
    public int WaitingFrames => _shown.Waiting;

    /// <summary>Gets what tells how much work the frames are, for <see cref="IPlatformWindow.Meter"/>. It costs nothing until it is on.</summary>
    public IFrameMeter Meter => _meter ??= new GpuMeter.WindowMeter(_graphics);

    /// <summary>Reads when the display has shown a frame, without waiting. Each frame comes once, in their order. One that nobody could see does not come.</summary>
    /// <param name="frame">The number of the frame: <see cref="FrameCount"/> directly after it was presented.</param>
    /// <param name="frameId">Its <see cref="WindowFrame.FrameId"/>, for <see cref="IWindowSink.FrameShown"/>.</param>
    /// <param name="timestamp">When it was shown, on the clock of <see cref="Stopwatch"/>.</param>
    /// <returns>Whether there was one.</returns>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public bool TryReadShown(out long frame, out long frameId, out long timestamp)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        return _shown.TryRead(out frame, out frameId, out timestamp);
    }

    /// <summary>Shows a frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="metrics">How large the window is now, which can differ from <see cref="WindowFrame.Metrics"/>.</param>
    /// <returns>What has become of it.</returns>
    /// <exception cref="ArgumentNullException">The picture of <paramref name="frame"/> is <see langword="null"/>.</exception>
    /// <exception cref="MetalException">The GPU has failed. When the device is lost, this happens only after a second try with a new one.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public PresentResult Present(in WindowFrame frame, in WindowMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(frame.Picture);
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _meter?.Forget();

        // What Metal returns without a reference lives until the end of the pool. Without it, the images are not given back in time.
        using var pool = new AutoreleasePool();
        try
        {
            CheckCommands();
            return PresentOnDevice(frame, metrics);
        }
        catch (MetalDeviceLostException)
        {
            // When it is lost for a second time without a frame between, the GPU does not come back. Another window does not count.
            var isRetry = _isRetry;
            _isRetry = !isRetry;
            if (!_graphics.Restart() || isRetry)
            {
                throw;
            }

            return PresentResult.Again;
        }
        catch
        {
            // The picture can have a part of a frame.
            Release();
            throw;
        }
    }

    /// <summary>Makes the next frame a complete one, because the window has lost its pixels.</summary>
    public void Invalidate() => _history.Invalidate();

    /// <summary>Gives back what only the next frame needs, because the window is hidden or needs no frame for some time. The next frame is a complete one.</summary>
    public void Rest()
    {
        _images.Drop();
        if (CanRest)
        {
            ReleasePicture();
            _history.Invalidate();
        }
    }

    /// <summary>Lets the layer go. The platform can then destroy the window.</summary>
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _meter?.IsOn = false;
            _graphics.Remove(this);
            Release();
            _shown.Dispose();
            _images.Dispose();
        }
    }

    /// <summary>Lets all go that is on the device.</summary>
    internal void Release()
    {
        ReleasePicture();
        ForgetCommands();
        _shown.Forget();
        (_isConnected, _failures, _size) = (false, 0, default);
        _images.Drop();
        _history.Invalidate();
    }

    private PresentResult PresentOnDevice(in WindowFrame frame, in WindowMetrics metrics)
    {
        var size = metrics.Pixels;
        if (size.Width <= 0 || size.Height <= 0)
        {
            Rest();
            return PresentResult.Hidden;
        }

        var renderer = _graphics.Renderer;
        SetUp(renderer, size);
        var options = new RenderOptions { Background = frame.Background, Transform = Matrix3x2F64.CreateScale(metrics.Scale) };
        _history.Update(frame.Picture, options);
        if (!_history.HasChanges(size) && !frame.WantsShown)
        {
            _images.Drop();
            return PresentResult.Shown;
        }

        var start = Stopwatch.GetTimestamp();
        if (!_images.TryTake(size, Patience, out var handle))
        {
            return PresentResult.Later;
        }

        var wait = Stopwatch.GetElapsedTime(start);
        var image = new CAMetalDrawableProtocol(handle);
        try
        {
            _meter?.Begin(renderer);
            LastChanges = _history.GetArea(size, age: 1);
            var commands = MetalGraphics.CreateCommands(renderer);
            var isDirect = ChangesMostPixels(LastChanges, size);
            if (!isDirect && _picture.Handle == 0)
            {
                (_picture, _pictureAge) = (MetalGraphics.CreateTexture(renderer.Device, size, _layer.PixelFormat()), 0);
            }

            // The renderer has to draw what the history has compared, also when another thread gives an image slot something else meanwhile.
            var area = _history.GetArea(size, isDirect ? 0 : _pictureAge);
            var result = renderer.Render(commands, isDirect ? image.Texture() : _picture, frame.Picture, options with { Area = area, History = _history });
            if (!isDirect)
            {
                var copy = commands.BlitCommandEncoder();
                if (copy.Handle == 0)
                {
                    throw new MetalException("Metal has no memory for the commands of a frame.");
                }

                copy.CopyFromTextureToTexture(_picture, image.Texture());
                copy.AsMTLCommandEncoderProtocol.EndEncoding();
            }

            Showing?.Invoke(commands, image.Texture());
            _shown.Watch(image.AsMTLDrawableProtocol, FrameCount + 1, frame.FrameId);
            Show(commands, image.AsMTLDrawableProtocol);
            _meter?.End(renderer, LastChanges, frame.FrameId);
            _history.EndFrame(result);
            _pictureAge = !isDirect ? 1 : _pictureAge == 0 ? 0 : _pictureAge + 1;
        }
        finally
        {
            objc_release(image);
        }

        FrameCount++;
        LastWait = wait;
        if (!_isInTransaction)
        {
            // While the size changes, the next frame has another one.
            _images.Prepare(Environment.TickCount64);
        }

        return PresentResult.Shown;
    }

    private void Show(MTLCommandBufferProtocol commands, MTLDrawableProtocol image)
    {
        if (_isInTransaction)
        {
            // The system changes the size of the window when this event ends, and the picture comes with it.
            commands.Commit();
            commands.WaitUntilScheduled();
            image.Present();
        }
        else
        {
            commands.PresentDrawable(image);
            commands.Commit();
        }

        objc_retain(commands);
        _commands.Enqueue(commands);
    }

    /// <summary>Gives the layer the device, the size, and the way in which its images come to the screen.</summary>
    private void SetUp(MetalRenderer renderer, Size32 size)
    {
        if (!_isConnected)
        {
            _layer.SetDevice(renderer.Device);
            _layer.SetPixelFormat(IsTransparent ? TransparentFormat : OpaqueFormat);

            // A picture is copied into the images.
            _layer.SetFramebufferOnly(false);
            _layer.AsCALayer.SetOpaque(!IsTransparent);
            var space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
            _layer.SetColorspace(space);
            objc_release(new ObjCObject(space.Handle));

            // Somebody can have used the layer before. With two images, a display of 120 Hz shows only each second frame, and without the timeout the thread for the images could wait
            // without an end.
            _layer.SetMaximumDrawableCount(3);
            _layer.SetAllowsNextDrawableTimeout(true);
            _layer.SetDisplaySyncEnabled(true);
            _layer.SetPresentsWithTransaction(_isInTransaction);
            _isConnected = true;
        }

        if (size != _size)
        {
            _layer.SetDrawableSize(new CoreFoundation.CGSize { width = size.Width, height = size.Height });
            _size = size;
            ReleasePicture();
            _images.Drop();
            _history.Invalidate();
        }

        var isInTransaction = Patience > TimeSpan.Zero;
        if (isInTransaction != _isInTransaction)
        {
            _isInTransaction = isInTransaction;
            _layer.SetPresentsWithTransaction(isInTransaction);
            _images.Drop();
        }
    }

    /// <summary>Looks at the commands of the last frames. Metal tells only later that the GPU has not done them, and the window then has an old picture or a part of one.</summary>
    private void CheckCommands()
    {
        while (_commands.TryPeek(out var commands))
        {
            switch (commands.Status())
            {
                case MTLCommandBufferStatus.MTLCommandBufferStatusCompleted:
                    objc_release(_commands.Dequeue());
                    (_isRetry, _failures) = (false, 0);
                    break;
                case MTLCommandBufferStatus.MTLCommandBufferStatusError:
                    // The commands own the error.
                    var error = commands.Error();
                    var isLost = !error.IsNull && (MTLCommandBufferError)error.Code() is MTLCommandBufferError.MTLCommandBufferErrorAccessRevoked or MTLCommandBufferError.MTLCommandBufferErrorDeviceRemoved;
                    var reason = error.IsNull ? "Metal does not say why." : error.LocalizedDescription().ToString();

                    // The frames after it can fail for the same reason, and the next one is a complete one.
                    ForgetCommands();
                    OnFailed(isLost, reason);
                    return;
                default:
                    return;
            }
        }
    }

    /// <summary>The GPU has not done the commands of a frame.</summary>
    /// <exception cref="MetalDeviceLostException">The next frame needs a new device.</exception>
    internal void OnFailed(bool isLost, string reason)
    {
        if (isLost || ++_failures == MaxFailures)
        {
            throw new MetalDeviceLostException($"The GPU could not draw a frame: {reason}");
        }

        ReleasePicture();
        _history.Invalidate();
    }

    private void ForgetCommands()
    {
        while (_commands.TryDequeue(out var commands))
        {
            objc_release(commands);
        }
    }

    private void ReleasePicture()
    {
        var picture = _picture;
        (_picture, _pictureAge) = (default, 0);
        if (picture.Handle != 0)
        {
            // The commands of the GPU keep it.
            objc_release(picture);
        }
    }

    /// <summary>Gets whether it is less work to draw all pixels than to draw the changes and copy the picture. The copy costs the GPU about a third of drawing them all.</summary>
    private static bool ChangesMostPixels(in PixelArea changes, Size32 size)
    {
        if (changes.IsEverything)
        {
            return true;
        }

        var pixels = 0L;
        for (var i = 0; i < changes.Count; i++)
        {
            pixels += (long)changes[i].Width * changes[i].Height;
        }

        return pixels > (long)size.Width * size.Height / 2;
    }

    // Any thread can call it.
    private (nint Drawable, Size32 Size) GetNextImage()
    {
        using var pool = new AutoreleasePool();
        var image = _layer.NextDrawable();
        if (image.IsNull)
        {
            return default;
        }

        var texture = image.Texture();
        objc_retain(image);
        return (image.Handle, new Size32((int)texture.Width(), (int)texture.Height()));
    }
}
