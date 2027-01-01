// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Metal;

/// <summary>What all engines with Metal need: it knows what our queue has finished, and reads an image back.</summary>
internal abstract class MetalEngineSurface : GpuSceneSurface
{
    // macOS stops commands that run for some seconds. So this is the end of a device that answers nothing any more.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(10);

    // What a renderer without this device draws, such as the one for the picture of a tool.
    private static readonly Bitmap s_gray = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, [0x80, 0x80, 0x80, 0xFF]);
    private static readonly Bitmap s_nothing = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, new byte[4]);

    private readonly MTLCommandBufferHandler _handler;
    private readonly Lock _lock = new();
    private readonly ManualResetEventSlim _isIdle = new(true);
    private long _committed;
    private long _completed;
    private long _committedFrame;
    private List<long>? _failed;
    private int _failureCount;
    private bool _isLost;

    protected MetalEngineSurface(MetalGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine)
    {
        _failureCount = graphics.Frames.FailureCount;
        _handler = new MTLCommandBufferHandler(commands => OnCompleted(commands.Status() == MTLCommandBufferStatus.MTLCommandBufferStatusError));
        graphics.Scenes.Add(this);
    }

    /// <summary>Gets whether the GPU could not draw something since the last image. It tells that only later.</summary>
    protected bool HasLostImage => _failureCount != Graphics.Frames.FailureCount;

    /// <inheritdoc/>
    protected override bool IsLost => _isLost;

    /// <summary>Makes what the window draws of a texture.</summary>
    protected static TextureImage CreateImage(MTLTextureProtocol texture, bool isOpaque) => new(texture, isOpaque ? BitmapAlpha.Opaque : BitmapAlpha.PremultipliedLinear)
    {
        UsesExplicitInvalidation = true,
        Fallback = isOpaque ? s_gray : s_nothing,
    };

    /// <summary>Releases an object of Metal. The commands of the GPU keep what they use.</summary>
    protected static void ReleaseObject(nint handle)
    {
        if (handle != 0)
        {
            objc_release(new ObjCObject(handle));
        }
    }

    /// <summary>Forgets what has failed before the image that is drawn now.</summary>
    protected void ResetFailures() => _failureCount = Graphics.Frames.FailureCount;

    /// <summary>Gives the commands of the frame to the GPU.</summary>
    protected void Commit(MTLCommandBufferProtocol commands)
    {
        Graphics.Frames.Watch(commands);
        commands.AddCompletedHandler(_handler);
        lock (_lock)
        {
            _committed++;
            _committedFrame = LastFrame;
            _isIdle.Reset();
        }

        commands.Commit();
    }

    // On a thread of Metal. The commands of a queue complete in their order, also those that have failed.
    private void OnCompleted(bool hasFailed)
    {
        lock (_lock)
        {
            _completed++;
            if (hasFailed)
            {
                (_failed ??= []).Add(_committedFrame - (_committed - _completed));
            }

            if (_completed == _committed)
            {
                _isIdle.Set();
            }
        }
    }

    /// <inheritdoc/>
    protected override bool IsCompleted(long frame)
    {
        lock (_lock)
        {
            return _completed == _committed || _committedFrame - (_committed - _completed) >= frame;
        }
    }

    /// <inheritdoc/>
    protected override bool HasFailed(long frame)
    {
        lock (_lock)
        {
            return _failed?.Contains(frame) == true;
        }
    }

    /// <inheritdoc/>
    public override void OnLost()
    {
        Wait();
        _isLost = true;
    }

    /// <inheritdoc/>
    protected override void Wait() => _isLost = !_isIdle.Wait(s_patience) || Graphics.Frames.IsBroken;

    /// <inheritdoc/>
    protected override bool IsLoss(Exception exception) => exception is MetalDeviceLostException;

    /// <summary>Copies an image into memory.</summary>
    /// <param name="texture">The image.</param>
    /// <param name="format">Its format.</param>
    /// <param name="size">Its size, in pixels.</param>
    /// <param name="alpha">What its alpha means.</param>
    protected unsafe Bitmap? Capture(MTLTextureProtocol texture, MTLPixelFormat format, Size32 size, BitmapAlpha alpha)
    {
        var (bitmapFormat, pixelSize) = format switch
        {
            MTLPixelFormat.MTLPixelFormatBGRA8Unorm_sRGB => (BitmapFormat.Bgra8Srgb, 4),
            MTLPixelFormat.MTLPixelFormatRGBA8Unorm_sRGB => (BitmapFormat.Rgba8Srgb, 4),
            _ => (BitmapFormat.RgbaF16Linear, 8),
        };
        using var pool = new AutoreleasePool();
        var renderer = Graphics.Renderer;
        var (width, height) = (size.Width, size.Height);
        var length = width * height * pixelSize;
        var pixels = renderer.Device.NewBufferWithLengthOptions((nuint)length, MTLResourceOptions.MTLResourceStorageModeShared);
        if (pixels.Handle == 0)
        {
            return null;
        }

        try
        {
            var commands = MetalGraphics.CreateCommands(renderer);
            var copy = commands.BlitCommandEncoder();
            copy.CopyFromTextureSourceSliceSourceLevelSourceOriginSourceSizeToBufferDestinationOffsetDestinationBytesPerRowDestinationBytesPerImage(
                texture, 0, 0, default, new MTLSize { width = (nuint)width, height = (nuint)height, depth = 1 }, pixels, 0, (nuint)(width * pixelSize), (nuint)length);
            copy.AsMTLCommandEncoderProtocol.EndEncoding();
            commands.Commit();
            commands.WaitUntilCompleted();
            return new Bitmap(size, bitmapFormat, alpha, new ReadOnlySpan<byte>(pixels.Contents(), length));
        }
        finally
        {
            objc_release(pixels);
        }
    }

    /// <inheritdoc/>
    protected override void ReleaseTargets()
    {
        Graphics.Scenes.Remove(this);
        _handler.Dispose();
    }
}
