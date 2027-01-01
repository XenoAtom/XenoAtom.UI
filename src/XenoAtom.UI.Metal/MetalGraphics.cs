// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Gpu;

namespace XenoAtom.UI.Metal;

/// <summary>The GPU of a Mac, and what all windows share on it: glyphs, tiles and pipelines. One thread at a time can use it.</summary>
/// <remarks>
/// When the GPU stops working for this process, the device is lost with all that is on it. This object then makes a new renderer, and <see cref="Restarted"/> asks for the frames of all
/// windows again. The application does not notice it.
/// </remarks>
public sealed class MetalGraphics : IDisposable
{
    private readonly bool _ownsQueue;
    private readonly List<MetalPresenter> _presenters = [];
    private MetalRenderer? _renderer;
    private volatile GpuFrames _frames;
    private bool _isReplacement;
    private volatile bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="MetalGraphics"/> class with the GPU of the computer.</summary>
    /// <exception cref="MetalException">There is no GPU that can draw.</exception>
    /// <exception cref="PlatformNotSupportedException">This is no Mac with Apple silicon and macOS 26. See <see cref="IsSupported"/>.</exception>
    public MetalGraphics()
    {
        ThrowIfNotSupported();
        _ownsQueue = true;
        _frames = new GpuFrames(OnFrameFailed);
        Create();
    }

    /// <summary>Initializes a new instance of the <see cref="MetalGraphics"/> class with a queue of somebody else.</summary>
    /// <param name="queue">
    /// The queue, which this object keeps. When its device is lost, <see cref="MetalPresenter.Present"/> throws, and the owner makes a new queue and new objects of these classes.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="queue"/> is null.</exception>
    /// <exception cref="PlatformNotSupportedException">This is no Mac with Apple silicon and macOS 26. See <see cref="IsSupported"/>.</exception>
    public MetalGraphics(MTLCommandQueueProtocol queue)
    {
        ThrowIfNotSupported();
        if (queue.Handle == 0)
        {
            throw new ArgumentNullException(nameof(queue));
        }

        _frames = new GpuFrames(OnFrameFailed);
        _renderer = new MetalRenderer(queue);
    }

    /// <summary>Gets whether this computer can use the classes of this package: a Mac with Apple silicon and macOS 26 or later.</summary>
    /// <remarks>
    /// A native program for Windows or Linux has nothing of what is used only after this. One for a Mac of Intel leaves it out only when the caller asks for
    /// <see cref="RuntimeInformation.ProcessArchitecture"/> first.
    /// </remarks>
    [SupportedOSPlatformGuard("macos26.0")]
    public static bool IsSupported => OperatingSystem.IsMacOSVersionAtLeast(26) && RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

    /// <summary>Called when the device was lost and all windows need their last frame again, inside of <see cref="MetalPresenter.Present"/>. Do not draw in it.</summary>
    public event Action? Restarted;

    /// <summary>
    /// Called when the GPU could not draw a frame, which it tells only later, on another thread. Present the last frame of each window again, or one that rests keeps its old picture.
    /// </summary>
    public event Action? FrameFailed;

    /// <summary>Gets the queue that all frames go through. After a loss it is another one.</summary>
    /// <exception cref="MetalException">The last device was lost, and there is no other one.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public MTLCommandQueueProtocol CommandQueue => Renderer.CommandQueue;

    /// <summary>Gets the device. After a loss it can be another one.</summary>
    /// <exception cref="MetalException">The last device was lost, and there is no other one.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public MTLDeviceProtocol Device => Renderer.Device;

    /// <summary>Gets the name of the GPU.</summary>
    /// <exception cref="MetalException">The last device was lost, and there is no other one.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public string Name
    {
        get
        {
            using var pool = new AutoreleasePool();
            return Device.Name().ToString();
        }
    }

    /// <summary>Gets the renderer, or <see langword="null"/> while there is none because the last device was lost.</summary>
    internal MetalRenderer? CurrentRenderer => _renderer;

    /// <summary>Gets what has become of the frames of <see cref="CurrentRenderer"/>.</summary>
    internal GpuFrames Frames => _frames;

    /// <summary>Gets whether the GPU has drawn nothing after the last loss, and a further renderer would not help.</summary>
    internal bool IsHopeless => _isReplacement && _frames is { IsBroken: true, HasDrawn: false };

    /// <summary>Gets what measures the frames of all windows. It is made when somebody asks for the first time.</summary>
    internal GpuMeter Meter => field ??= new GpuMeter();

    /// <summary>Gets the engines that draw with the device.</summary>
    internal GpuScenes Scenes => field ??= new GpuScenes(this);

    internal MetalRenderer Renderer
    {
        get
        {
            Create();
            return _renderer!;
        }
    }

    /// <summary>
    /// Compiles what the first frame of nearly each window needs, by drawing a small picture that nobody sees. Without this, the first frame does it. macOS keeps the result for the next run.
    /// </summary>
    /// <remarks>Another thread can call this while the application starts, before anything else uses this object.</remarks>
    /// <exception cref="MetalException">The GPU has failed.</exception>
    /// <exception cref="ObjectDisposedException">This object is disposed.</exception>
    public void Prepare()
    {
        const int size = 64;
        using var pool = new AutoreleasePool();
        var renderer = Renderer;
        var picture = new PictureRecorder();
        var (rect, ink) = (new RoundedRectF64(RectF64.FromSize(8, 8, 40, 24), 6), Color.FromSrgb(0x80, 0x80, 0x80, 0x80));
        picture.FillRect(rect.Rect, ink);
        picture.FillRoundedRect(rect, ink);
        picture.StrokeRoundedRect(rect, new Stroke(1), ink);
        picture.DrawShadow(rect, new Shadow { Color = ink, Blur = 4 });
        var target = CreateTexture(renderer.Device, new Size32(size, size), MetalPresenter.OpaqueFormat);
        try
        {
            var commands = CreateCommands(renderer);
            renderer.Render(commands, target, picture, new RenderOptions { Background = Colors.White });
            commands.Commit();
            commands.WaitUntilCompleted();
        }
        finally
        {
            objc_release(target);
        }
    }

    /// <summary>Releases the engines that draw with this device, and frees the memory on the GPU. Dispose each <see cref="MetalPresenter"/> before.</summary>
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            Scenes.Release(isLost: false);
            Release();
            _frames.Dispose();
        }
    }

    internal void Add(MetalPresenter presenter) => _presenters.Add(presenter);

    internal void Remove(MetalPresenter presenter) => _presenters.Remove(presenter);

    /// <summary>The device is lost. The next use makes another renderer.</summary>
    /// <returns>Whether this is possible: the queue is ours.</returns>
    internal bool Restart()
    {
        if (!_ownsQueue)
        {
            return false;
        }

        Scenes.Release(isLost: true);
        foreach (var presenter in _presenters)
        {
            presenter.Release();
        }

        Release();
        _frames.Dispose();
        (_frames, _isReplacement) = (new GpuFrames(OnFrameFailed), true);
        Restarted?.Invoke();
        return true;
    }

    /// <summary>Creates the commands of a frame. They live until the end of the pool.</summary>
    /// <exception cref="MetalException">There is no memory for them.</exception>
    internal static MTLCommandBufferProtocol CreateCommands(MetalRenderer renderer)
    {
        var commands = renderer.CommandQueue.CommandBuffer();
        return commands.Handle != 0 ? commands : throw new MetalException("Metal has no memory for the commands of a frame.");
    }

    /// <summary>Creates a texture that only the GPU uses. The caller releases it.</summary>
    /// <exception cref="MetalException">There is no memory for it.</exception>
    internal static MTLTextureProtocol CreateTexture(MTLDeviceProtocol device, Size32 size, MTLPixelFormat format)
    {
        using var pool = new AutoreleasePool();
        var description = MTLTextureDescriptor.Texture2DDescriptorWithPixelFormatWidthHeightMipmapped(format, (nuint)size.Width, (nuint)size.Height, false);
        description.SetUsage(MTLTextureUsage.MTLTextureUsageShaderRead | MTLTextureUsage.MTLTextureUsageRenderTarget);
        description.SetStorageMode(MTLStorageMode.MTLStorageModePrivate);
        var texture = device.NewTextureWithDescriptor(description);
        return texture.Handle != 0 ? texture : throw new MetalException($"There is no memory for a picture of {size.Width} × {size.Height} pixels.");
    }

    private void OnFrameFailed(GpuFrames frames)
    {
        // A frame of a renderer that was lost has come again already.
        if (ReferenceEquals(frames, _frames) && !_isDisposed)
        {
            FrameFailed?.Invoke();
        }
    }

    private static void ThrowIfNotSupported()
    {
        if (!IsSupported)
        {
            throw new PlatformNotSupportedException("XenoAtom.UI.Metal needs a Mac with Apple silicon and macOS 26.");
        }
    }

    private void Create()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _renderer ??= new MetalRenderer();
    }

    private void Release()
    {
        var renderer = _renderer;
        _renderer = null;
        renderer?.Dispose();
    }
}
