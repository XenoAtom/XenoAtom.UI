// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Metal;

/// <summary>The textures of an engine with Metal, and the commands of its frames.</summary>
internal sealed class MetalSceneSurface : GpuSceneSurface
{
    private const MTLPixelFormat ColorFormat = MTLPixelFormat.MTLPixelFormatBGRA8Unorm_sRGB;

    // macOS stops commands that run for some seconds. So this is the end of a device that answers nothing any more.
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(10);

    private readonly IMetalSceneEngine _engine;
    private readonly MTLCommandBufferHandler _handler;
    private readonly Lock _lock = new();
    private readonly ManualResetEventSlim _isIdle = new(true);
    private long _committed;
    private long _completed;
    private long _committedFrame;
    private SceneTargetOptions? _options;
    private MTLPixelFormat _depthFormat;
    private int _samples;
    private int _failureCount;
    private bool _isCreated;
    private bool _isLost;
    private Textures? _textures;

    // Only while the engine draws
    private MTLCommandBufferProtocol _commands;
    private MTLRenderCommandEncoderProtocol _encoder;

    public MetalSceneSurface(MetalGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine)
    {
        _engine = (IMetalSceneEngine)engine;
        _failureCount = graphics.Frames.FailureCount;
        _handler = new MTLCommandBufferHandler(_ => OnCompleted());
        graphics.Scenes.Add(this);
    }

    /// <summary>Gets whether the view needs a new image, also because the GPU could not draw the last one. It tells that only later.</summary>
    public override bool NeedsImage => Drawing.NeedsFrame || _failureCount != Graphics.Frames.FailureCount;

    /// <inheritdoc/>
    protected override bool IsLost => _isLost;

    /// <inheritdoc/>
    public override void Draw()
    {
        // The last image stays until the next one is shown.
        var last = _textures;
        try
        {
            var image = DrawImage();
            image.Invalidate();
            Drawing.Show(image);
        }
        catch (Exception exception) when (!IsLoss(exception))
        {
            Drawing.Fail(exception);
        }

        if (!ReferenceEquals(last, _textures))
        {
            last?.Dispose();
        }
    }

    /// <summary>Begins the pass of the engine.</summary>
    public MTLRenderCommandEncoderProtocol BeginPass(MTLClearColor color, double depth)
    {
        if (_commands.Handle == 0 || _encoder.Handle != 0)
        {
            throw new InvalidOperationException(_commands.Handle == 0 ? "The frame has ended." : "The pass has begun already. There is one for each image.");
        }

        var encoder = _commands.RenderCommandEncoderWithDescriptor(_textures!.GetPass(color, depth));
        return _encoder = encoder.Handle != 0 ? encoder : throw new MetalException("Metal has no memory for the commands of a scene.");
    }

    private TextureImage DrawImage()
    {
        var renderer = Graphics.Renderer;
        _options ??= Choose(renderer.Device);
        if (_textures?.Size != Drawing.Size)
        {
            _textures = new Textures(renderer.Device, Drawing.Size, _samples, _depthFormat, _options.IsOpaque);
        }

        BeginFrame();
        if (!_isCreated)
        {
            // Also when only a part of it is made, Release comes.
            _isCreated = true;
            var stencil = _options.Depth == SceneDepth.DepthAndStencil ? _depthFormat : MTLPixelFormat.MTLPixelFormatInvalid;
            _engine.Create(new MetalSceneDevice(renderer.CommandQueue, renderer.Device, ColorFormat, _depthFormat, stencil, _samples));
        }

        _failureCount = Graphics.Frames.FailureCount;
        _commands = MetalGraphics.CreateCommands(renderer);
        try
        {
            _engine.Render(new MetalSceneFrame(this, _commands));
            if (_encoder.Handle == 0)
            {
                // Nothing is seen then, and not the image before the last one.
                BeginPass(default, 1);
            }

            EndPass();
            Graphics.Frames.Watch(_commands);
            _commands.AddCompletedHandler(_handler);
            lock (_lock)
            {
                _committed++;
                _committedFrame = LastFrame;
                _isIdle.Reset();
            }

            _commands.Commit();
        }
        finally
        {
            // Commands that nobody commits are gone with the pool, but Metal wants the end of the pass.
            EndPass();
            _commands = default;
        }

        return _textures.Image;
    }

    private void EndPass()
    {
        if (_encoder.Handle != 0)
        {
            _encoder.AsMTLCommandEncoderProtocol.EndEncoding();
            _encoder = default;
        }
    }

    private SceneTargetOptions Choose(MTLDeviceProtocol device)
    {
        var options = _engine.Target ?? SceneTargetOptions.Default;
        _depthFormat = options.Depth switch
        {
            SceneDepth.None => MTLPixelFormat.MTLPixelFormatInvalid,
            SceneDepth.Depth => MTLPixelFormat.MTLPixelFormatDepth32Float,
            _ => MTLPixelFormat.MTLPixelFormatDepth32Float_Stencil8,
        };
        for (_samples = options.SampleCount; _samples > 1 && !device.SupportsTextureSampleCount((nuint)_samples); _samples /= 2)
        {
        }

        return options;
    }

    // On a thread of Metal. The commands of a queue complete in their order, also those that have failed.
    private void OnCompleted()
    {
        lock (_lock)
        {
            if (++_completed == _committed)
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
    protected override void Wait() => _isLost = !_isIdle.Wait(s_patience) || Graphics.Frames.IsBroken;

    /// <inheritdoc/>
    protected override bool IsLoss(Exception exception) => exception is MetalDeviceLostException;

    /// <inheritdoc/>
    protected override unsafe Bitmap? Capture()
    {
        if (_textures is not { } textures)
        {
            return null;
        }

        using var pool = new AutoreleasePool();
        var renderer = Graphics.Renderer;
        var (width, height) = (textures.Size.Width, textures.Size.Height);
        var pixels = renderer.Device.NewBufferWithLengthOptions((nuint)(width * height * 4), MTLResourceOptions.MTLResourceStorageModeShared);
        if (pixels.Handle == 0)
        {
            return null;
        }

        try
        {
            var commands = MetalGraphics.CreateCommands(renderer);
            var copy = commands.BlitCommandEncoder();
            copy.CopyFromTextureSourceSliceSourceLevelSourceOriginSourceSizeToBufferDestinationOffsetDestinationBytesPerRowDestinationBytesPerImage(
                textures.Color, 0, 0, default, new MTLSize { width = (nuint)width, height = (nuint)height, depth = 1 }, pixels, 0, (nuint)width * 4, (nuint)(width * height * 4));
            copy.AsMTLCommandEncoderProtocol.EndEncoding();
            commands.Commit();
            commands.WaitUntilCompleted();
            return new Bitmap(textures.Size, BitmapFormat.Bgra8Srgb, textures.Image.Alpha, new ReadOnlySpan<byte>(pixels.Contents(), width * height * 4));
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
        _textures?.Dispose();
        _textures = null;
    }

    /// <summary>What an image of one size needs.</summary>
    private sealed class Textures : IDisposable
    {
        // What a renderer without this device draws, such as the one for the picture of a tool.
        private static readonly Bitmap s_gray = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, [0x80, 0x80, 0x80, 0xFF]);
        private static readonly Bitmap s_nothing = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, new byte[4]);

        private readonly MTLTextureProtocol _color;
        private readonly MTLTextureProtocol _samples;
        private readonly MTLTextureProtocol _depth;
        private readonly MTLRenderPassDescriptor _pass;

        public Textures(MTLDeviceProtocol device, Size32 size, int samples, MTLPixelFormat depthFormat, bool isOpaque)
        {
            Size = size;
            try
            {
                _color = MetalGraphics.CreateTexture(device, size, ColorFormat);
                _pass = MTLRenderPassDescriptor.New();
                var color = _pass.ColorAttachments().ObjectAtIndexedSubscript(0).AsMTLRenderPassAttachmentDescriptor;
                color.SetLoadAction(MTLLoadAction.MTLLoadActionClear);
                if (samples > 1)
                {
                    _samples = CreateForPass(ColorFormat);
                    color.SetTexture(_samples);
                    color.SetResolveTexture(_color);
                    color.SetStoreAction(MTLStoreAction.MTLStoreActionMultisampleResolve);
                }
                else
                {
                    color.SetTexture(_color);
                    color.SetStoreAction(MTLStoreAction.MTLStoreActionStore);
                }

                if (depthFormat != MTLPixelFormat.MTLPixelFormatInvalid)
                {
                    _depth = CreateForPass(depthFormat);
                    SetUp(_pass.DepthAttachment().AsMTLRenderPassAttachmentDescriptor);
                    if (depthFormat == MTLPixelFormat.MTLPixelFormatDepth32Float_Stencil8)
                    {
                        SetUp(_pass.StencilAttachment().AsMTLRenderPassAttachmentDescriptor);
                    }
                }

                Image = new TextureImage(_color, isOpaque ? BitmapAlpha.Opaque : BitmapAlpha.PremultipliedLinear)
                {
                    UsesExplicitInvalidation = true,
                    Fallback = isOpaque ? s_gray : s_nothing,
                };
            }
            catch
            {
                Dispose();
                throw;
            }

            void SetUp(MTLRenderPassAttachmentDescriptor attachment)
            {
                attachment.SetTexture(_depth);
                attachment.SetLoadAction(MTLLoadAction.MTLLoadActionClear);
                attachment.SetStoreAction(MTLStoreAction.MTLStoreActionDontCare);
            }

            // Without memory for it, which Metal allows, the GPU cannot complete a pass with millions of triangles.
            MTLTextureProtocol CreateForPass(MTLPixelFormat format)
            {
                using var pool = new AutoreleasePool();
                var description = MTLTextureDescriptor.Texture2DDescriptorWithPixelFormatWidthHeightMipmapped(format, (nuint)size.Width, (nuint)size.Height, false);
                description.SetUsage(MTLTextureUsage.MTLTextureUsageRenderTarget);
                description.SetStorageMode(MTLStorageMode.MTLStorageModePrivate);
                if (samples > 1)
                {
                    description.SetTextureType(MTLTextureType.MTLTextureType2DMultisample);
                    description.SetSampleCount((nuint)samples);
                }

                var texture = device.NewTextureWithDescriptor(description);
                return texture.Handle != 0 ? texture : throw new MetalException($"There is no memory for a scene of {size.Width} × {size.Height} pixels.");
            }
        }

        public Size32 Size { get; }

        public TextureImage Image { get; }

        public MTLTextureProtocol Color => _color;

        public MTLRenderPassDescriptor GetPass(MTLClearColor color, double depth)
        {
            _pass.ColorAttachments().ObjectAtIndexedSubscript(0).SetClearColor(color);
            if (_depth.Handle != 0)
            {
                _pass.DepthAttachment().SetClearDepth(depth);
            }

            return _pass;
        }

        // The commands of the GPU keep what they use.
        public void Dispose()
        {
            Image?.Dispose();
            Release(_pass.Handle);
            Release(_color.Handle);
            Release(_samples.Handle);
            Release(_depth.Handle);

            static void Release(nint handle)
            {
                if (handle != 0)
                {
                    objc_release(new ObjCObject(handle));
                }
            }
        }
    }
}
