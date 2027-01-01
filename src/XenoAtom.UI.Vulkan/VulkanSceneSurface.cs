// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>The textures of an engine with Vulkan, and the commands of its frames.</summary>
internal sealed class VulkanSceneSurface : VulkanEngineSurface
{
    private const PixelFormat ColorFormat = PixelFormat.B8_G8_R8_A8_UNorm_SRgb;

    private readonly IVulkanSceneEngine _engine;

    private SceneTargetOptions? _options;
    private TextureSampleCount _samples;
    private PixelFormat? _depthFormat;
    private bool _isCreated;
    private Textures? _textures;

    public VulkanSceneSurface(VulkanGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine) => _engine = (IVulkanSceneEngine)engine;

    /// <inheritdoc/>
    public override void Draw()
    {
        CheckLoss();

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

    private TextureImage DrawImage()
    {
        var device = Graphics.Device;
        _options ??= Choose(device);
        if (_textures?.Size != Drawing.Size)
        {
            _textures = new Textures(device, Drawing.Size, _samples, _depthFormat, _options.IsOpaque);
        }

        BeginFrame();
        try
        {
            return Record(device, _textures);
        }
        catch
        {
            AbandonFrame();
            throw;
        }
    }

    private TextureImage Record(GraphicsDevice device, Textures textures)
    {
        if (!_isCreated)
        {
            // Also when only a part of it is made, Release comes.
            _isCreated = true;
            _engine.Create(new VulkanSceneDevice(device, textures.Framebuffer.OutputDescription));
        }

        var commands = Commands;
        commands.Begin();
        commands.SetFramebuffer(textures.Framebuffer);
        commands.SetFullViewports();
        commands.SetFullScissorRects();
        commands.ClearColorTarget(0, default);
        if (_depthFormat is not null)
        {
            commands.ClearDepthStencil(1);
        }

        _engine.Render(new VulkanSceneFrame(this, commands, textures.Framebuffer));
        if (textures.Samples is { } samples)
        {
            commands.ResolveTexture(samples, textures.Color);
        }

        commands.End();
        OnSubmitted(device.Submit(commands));
        return textures.Image;
    }

    private SceneTargetOptions Choose(GraphicsDevice device)
    {
        var options = _engine.Target ?? SceneTargetOptions.Default;
        _depthFormat = options.Depth switch
        {
            SceneDepth.None => null,
            SceneDepth.Depth => PixelFormat.R32_Float,

            // Each GPU has one of them.
            _ => device.GetPixelFormatSupport(PixelFormat.D32_Float_S8_UInt, TextureKind.Texture2D, TextureUsage.DepthStencil) ? PixelFormat.D32_Float_S8_UInt : PixelFormat.D24_UNorm_S8_UInt,
        };
        _samples = options.SampleCount switch
        {
            1 => TextureSampleCount.Count1,
            2 => TextureSampleCount.Count2,
            4 => TextureSampleCount.Count4,
            _ => TextureSampleCount.Count8,
        };

        // A GPU can have 4 and not 2.
        while (_samples > TextureSampleCount.Count1 && !(Supports(ColorFormat, TextureUsage.RenderTarget) && (_depthFormat is not { } depth || Supports(depth, TextureUsage.DepthStencil))))
        {
            _samples--;
        }

        return options;

        bool Supports(PixelFormat format, TextureUsage usage) => device.GetPixelFormatSupport(format, TextureKind.Texture2D, usage, out var properties) && properties.IsSampleCountSupported(_samples);
    }

    /// <inheritdoc/>
    protected override Bitmap? Capture() => _textures is { } textures ? Capture(textures.Color, textures.Image.Alpha) : null;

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
        private readonly Texture? _depth;

        public Textures(GraphicsDevice device, Size32 size, TextureSampleCount samples, PixelFormat? depthFormat, bool isOpaque)
        {
            Size = size;
            try
            {
                Color = Create(ColorFormat, TextureUsage.RenderTarget | TextureUsage.Sampled, TextureSampleCount.Count1);
                Samples = samples == TextureSampleCount.Count1 ? null : Create(ColorFormat, TextureUsage.RenderTarget, samples);
                _depth = depthFormat is { } format ? Create(format, TextureUsage.DepthStencil, samples) : null;
                Framebuffer = device.CreateFramebuffer(new FramebufferDescription(_depth, Samples ?? Color));
                Image = CreateImage(Color, isOpaque);
            }
            catch
            {
                Dispose();
                throw;
            }

            Texture Create(PixelFormat format, TextureUsage usage, TextureSampleCount count)
                => device.CreateTexture(TextureDescription.Texture2D((uint)size.Width, (uint)size.Height, 1, 1, format, usage, count));
        }

        public Size32 Size { get; }

        public Texture Color { get; }

        public Texture? Samples { get; }

        public Framebuffer Framebuffer { get; }

        public TextureImage Image { get; }

        // XenoAtom.Graphics keeps them until the GPU has finished.
        public void Dispose()
        {
            Framebuffer?.Dispose();
            _depth?.Dispose();
            Samples?.Dispose();
            Color?.Dispose();
        }
    }
}
