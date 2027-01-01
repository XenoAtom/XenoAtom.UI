// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>The textures of an engine with Vulkan, and the commands of its frames.</summary>
internal sealed class VulkanSceneSurface : GpuSceneSurface
{
    private const PixelFormat ColorFormat = PixelFormat.B8_G8_R8_A8_UNorm_SRgb;

    private readonly IVulkanSceneEngine _engine;

    // The frames that the GPU may not have finished.
    private readonly Queue<(long Frame, SubmissionToken Token)> _submitted = new();
    private CommandBuffer? _commands;
    private SceneTargetOptions? _options;
    private TextureSampleCount _samples;
    private PixelFormat? _depthFormat;
    private bool _isCreated;
    private bool _isLost;
    private Textures? _textures;

    public VulkanSceneSurface(VulkanGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine)
    {
        _engine = (IVulkanSceneEngine)engine;
        graphics.Scenes.Add(this);
    }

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

    private TextureImage DrawImage()
    {
        var device = Graphics.Device;
        _options ??= Choose(device);
        if (_textures?.Size != Drawing.Size)
        {
            _textures = new Textures(device, Drawing.Size, _samples, _depthFormat, _options.IsOpaque);
        }

        var textures = _textures;
        BeginFrame();
        if (!_isCreated)
        {
            // Also when only a part of it is made, Release comes.
            _isCreated = true;
            _engine.Create(new VulkanSceneDevice(device, textures.Framebuffer.OutputDescription));
        }

        var commands = _commands ??= device.CreateCommandBuffer();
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
        var token = device.Submit(commands);
        Forget();
        _submitted.Enqueue((LastFrame, token));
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
        var limit = device.GetSampleCountLimit(ColorFormat, depthFormat: false);
        if (_depthFormat is { } depth && device.GetSampleCountLimit(depth, depthFormat: true) is var other && other < limit)
        {
            limit = other;
        }

        var wanted = options.SampleCount switch
        {
            1 => TextureSampleCount.Count1,
            2 => TextureSampleCount.Count2,
            4 => TextureSampleCount.Count4,
            _ => TextureSampleCount.Count8,
        };
        _samples = wanted < limit ? wanted : limit;
        return options;
    }

    // Takes the frames away that the GPU has finished.
    private void Forget()
    {
        while (_submitted.TryPeek(out var first) && first.Token.IsCompleted)
        {
            _submitted.Dequeue();
        }
    }

    /// <inheritdoc/>
    protected override bool IsCompleted(long frame)
    {
        Forget();

        // A frame that an exception has ended was never submitted.
        return !_submitted.TryPeek(out var first) || first.Frame > frame;
    }

    /// <inheritdoc/>
    protected override void Wait()
    {
        try
        {
            foreach (var (_, token) in _submitted)
            {
                token.Wait();
            }

            _submitted.Clear();
        }
        catch (GraphicsDeviceLostException)
        {
            _isLost = true;
        }
    }

    /// <inheritdoc/>
    protected override bool IsLoss(Exception exception) => exception is GraphicsDeviceLostException;

    /// <inheritdoc/>
    protected override Bitmap? Capture()
    {
        if (_textures is not { } textures)
        {
            return null;
        }

        var device = Graphics.Device;
        var (width, height) = (textures.Size.Width, textures.Size.Height);
        using var copy = device.CreateTexture(TextureDescription.Texture2D((uint)width, (uint)height, 1, 1, ColorFormat, TextureUsage.Staging));
        using var commands = device.CreateCommandBuffer();
        commands.Begin();
        commands.CopyTexture(textures.Color, copy);
        commands.End();
        device.Submit(commands).Wait();
        var mapped = device.Map(copy, MapMode.Read, 0);
        try
        {
            var stride = (int)mapped.RowPitch;
            var pixels = new byte[(stride * (height - 1)) + (width * 4)];
            Marshal.Copy(mapped.Data, pixels, 0, pixels.Length);
            return new Bitmap(textures.Size, BitmapFormat.Bgra8Srgb, textures.Image.Alpha, pixels, stride);
        }
        finally
        {
            device.Unmap(copy, 0);
        }
    }

    /// <inheritdoc/>
    protected override void ReleaseTargets()
    {
        Graphics.Scenes.Remove(this);
        _submitted.Clear();
        _commands?.Dispose();
        _textures?.Dispose();
        (_commands, _textures) = (null, null);
    }

    /// <summary>What an image of one size needs.</summary>
    private sealed class Textures : IDisposable
    {
        // What a renderer without this device draws, such as the one for the picture of a tool.
        private static readonly Bitmap s_gray = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque, [0x80, 0x80, 0x80, 0xFF]);
        private static readonly Bitmap s_nothing = new(new Size32(1, 1), BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight, new byte[4]);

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
                Image = new TextureImage(Color, isOpaque ? BitmapAlpha.Opaque : BitmapAlpha.PremultipliedLinear)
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
