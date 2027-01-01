// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Metal;

/// <summary>The textures of an engine with Metal, and the commands of its frames.</summary>
internal sealed class MetalSceneSurface : MetalEngineSurface
{
    private const MTLPixelFormat ColorFormat = MTLPixelFormat.MTLPixelFormatBGRA8Unorm_sRGB;

    private readonly IMetalSceneEngine _engine;
    private SceneTargetOptions? _options;
    private MTLPixelFormat _depthFormat;
    private int _samples;
    private bool _isCreated;
    private Textures? _textures;

    // Only while the engine draws
    private MTLCommandBufferProtocol _commands;
    private MTLRenderCommandEncoderProtocol _encoder;

    public MetalSceneSurface(MetalGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine) => _engine = (IMetalSceneEngine)engine;

    /// <inheritdoc/>
    public override bool NeedsImage => Drawing.NeedsFrame || HasLostImage;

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
        finally
        {
            if (!ReferenceEquals(last, _textures))
            {
                last?.Dispose();
            }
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
        try
        {
            return Record(renderer, _textures, _options);
        }
        catch
        {
            AbandonFrame();
            throw;
        }
    }

    private TextureImage Record(MetalRenderer renderer, Textures textures, SceneTargetOptions options)
    {
        if (!_isCreated)
        {
            // Also when only a part of it is made, Release comes.
            _isCreated = true;
            var stencil = options.Depth == SceneDepth.DepthAndStencil ? _depthFormat : MTLPixelFormat.MTLPixelFormatInvalid;
            _engine.Create(new MetalSceneDevice(renderer.CommandQueue, renderer.Device, ColorFormat, _depthFormat, stencil, _samples));
        }

        ResetFailures();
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
            Commit(_commands);
        }
        finally
        {
            // Commands that nobody commits are gone with the pool, but Metal wants the end of the pass.
            EndPass();
            _commands = default;
        }

        return textures.Image;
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

    /// <inheritdoc/>
    protected override Bitmap? Capture() => _textures is { } textures ? Capture(textures.Color, ColorFormat, textures.Size, textures.Image.Alpha) : null;

    /// <inheritdoc/>
    protected override void ReleaseTargets()
    {
        _textures?.Dispose();
        _textures = null;
        base.ReleaseTargets();
    }

    /// <summary>What an image of one size needs.</summary>
    private sealed class Textures : IDisposable
    {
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

                Image = CreateImage(_color, isOpaque);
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
            ReleaseObject(_pass.Handle);
            ReleaseObject(_color.Handle);
            ReleaseObject(_samples.Handle);
            ReleaseObject(_depth.Handle);
        }
    }
}
