// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Vulkan;
using XenoAtom.Graphics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Vulkan;

/// <summary>Shows in a <see cref="SceneView{TState}"/> what an engine draws with a device of its own, such as one for Direct3D, or for Vulkan with its own thread.</summary>
/// <typeparam name="TState">What it draws.</typeparam>
/// <typeparam name="TImage">An image of the engine: a <see cref="VulkanSceneImage"/>, or a class derived from it with what the engine needs to draw into it.</typeparam>
/// <remarks>
/// <para>
/// The window asks with <see cref="BeginRender"/> for one image at a time. The engine draws it when and where it wants, and calls <see cref="EndRender"/> when its GPU has finished. Until then the window
/// shows the last image, and is never held up. It copies each image, so the engine gets it back soon.
/// </para>
/// <code>
/// using XenoAtom.Drawing;
/// using XenoAtom.Graphics;
/// using XenoAtom.UI.Vulkan;
///
/// sealed class OtherEngine : VulkanSceneFeed&lt;Camera, VulkanSceneImage&gt;
/// {
///     private readonly RenderThread _thread = new();
///
///     protected override VulkanSceneImage CreateImage(Size32 size)
///         =&gt; new(size, PixelFormat.B8_G8_R8_A8_UNorm, _thread.Share(size));
///
///     protected override void BeginRender(VulkanFeedFrame&lt;VulkanSceneImage&gt; frame)
///         =&gt; _thread.Draw(State, frame.Image, finished: () =&gt; EndRender(frame));
///
///     protected override void Release() =&gt; _thread.Stop();
/// }
/// </code>
/// </remarks>
public abstract class VulkanSceneFeed<TState, TImage> : SceneEngine<TState>, IGpuSceneFeed
    where TImage : VulkanSceneImage
{
    private volatile GpuFeed? _feed;

    /// <summary>Initializes a new instance of the <see cref="VulkanSceneFeed{TState, TImage}"/> class.</summary>
    protected VulkanSceneFeed()
    {
    }

    /// <summary>Gets whether the images cover all that is behind them. By default they do, and their alpha does not count. Otherwise their linear colors are multiplied by their alpha.</summary>
    protected virtual bool IsOpaque => true;

    /// <summary>
    /// Called on the window thread before the first image, and again for each other device of the windows. The engine has to use the same GPU, which <see cref="GraphicsAdapter.DeviceLuid"/> of
    /// <see cref="GraphicsDevice.Adapter"/> names on Windows, and <see cref="GraphicsAdapter.DeviceUuid"/> elsewhere.
    /// </summary>
    /// <param name="device">The device of the windows.</param>
    protected virtual void Create(GraphicsDevice device)
    {
    }

    /// <summary>Makes an image that the engine can draw into, and that both devices can use. It is called on the window thread, for up to three images of each size.</summary>
    /// <param name="size">How many pixels it has to have.</param>
    /// <returns>The image, a new one each time. The window releases it.</returns>
    protected abstract TImage CreateImage(Size32 size);

    /// <summary>
    /// Asks the engine for an image, because the last one is not right any more. It is called on the window thread, and returns at once: the engine draws on a thread of its own. The next call comes only
    /// after <see cref="EndRender"/>.
    /// </summary>
    /// <param name="frame">The image to draw into, with the time and the scale.</param>
    protected abstract void BeginRender(VulkanFeedFrame<TImage> frame);

    /// <summary>
    /// Shows an image. Call it when the GPU has finished drawing it, which a fence or a query of the engine tells, and not before: the window does not wait for it. Any thread can call it.
    /// </summary>
    /// <param name="frame">What the last <see cref="BeginRender"/> has got.</param>
    /// <returns>Whether somebody shows it. After the engine was released it is <see langword="false"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="frame"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The image has ended already.</exception>
    protected bool EndRender(VulkanFeedFrame<TImage> frame)
    {
        if (frame.Image is null)
        {
            throw new ArgumentException("It is not from BeginRender.", nameof(frame));
        }

        return _feed is { } feed && feed.End(frame.Image.Shared, frame.Number);
    }

    /// <summary>Says that the engine cannot draw any more. The view says it in its place, as after an exception. Any thread can call it.</summary>
    /// <param name="exception">What has happened.</param>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    protected void Fail(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        _feed?.Fail(exception);
    }

    bool IGpuSceneFeed.IsOpaque => IsOpaque;

    GpuFeed? IGpuSceneFeed.Feed
    {
        set => _feed = value;
    }

    void IGpuSceneFeed.Create(VulkanGraphics graphics) => Create(graphics.Device);

    GpuFeedImage IGpuSceneFeed.CreateImage(Size32 size) => (CreateImage(size) ?? throw new InvalidOperationException("The engine has made no image.")).Shared;

    void IGpuSceneFeed.BeginRender(GpuFeedImage image) => BeginRender(new((TImage)image.Image, image.Request));

    GpuSceneSurface IGpuSceneEngine.CreateSurface(VulkanGraphics graphics, SceneDrawing drawing) => new VulkanFeedSurface(graphics, drawing, this);
}

/// <summary>One request for an image, for an engine with a device of its own.</summary>
/// <typeparam name="TImage">The image.</typeparam>
public readonly struct VulkanFeedFrame<TImage>
    where TImage : VulkanSceneImage
{
    private readonly (long Number, double Scale, TimeSpan Time, TimeSpan Elapsed) _request;

    internal VulkanFeedFrame(TImage image, in (long, double, TimeSpan, TimeSpan) request) => (Image, _request) = (image, request);

    /// <summary>Gets the image to draw into. The same one can come again with a later request.</summary>
    public TImage Image { get; }

    /// <inheritdoc cref="SceneDrawing.Scale"/>
    public double Scale => _request.Scale;

    /// <inheritdoc cref="SceneDrawing.Time"/>
    public TimeSpan Time => _request.Time;

    /// <inheritdoc cref="SceneDrawing.Elapsed"/>
    public TimeSpan Elapsed => _request.Elapsed;

    internal long Number => _request.Number;
}

/// <summary>An image of a <see cref="VulkanSceneFeed{TState, TImage}"/>: a texture in memory that the engine shares with the device of the windows.</summary>
public class VulkanSceneImage
{
    /// <summary>Initializes a new instance of the <see cref="VulkanSceneImage"/> class.</summary>
    /// <param name="size">How many pixels it has.</param>
    /// <param name="format">
    /// The format: <see cref="PixelFormat.B8_G8_R8_A8_UNorm"/> or <see cref="PixelFormat.R8_G8_B8_A8_UNorm"/>, with or without sRGB, whose numbers are colors in sRGB in any case, or
    /// <see cref="PixelFormat.R16_G16_B16_A16_Float"/> with linear colors.
    /// </param>
    /// <param name="memory">The handle of the texture. It has to stay open until <see cref="Release"/>, and is not closed.</param>
    /// <exception cref="ArgumentException">The format is another one, or there is no pixel.</exception>
    public VulkanSceneImage(Size32 size, PixelFormat format, TextureImportDescription memory)
        : this(TextureDescription.Texture2D((uint)Math.Max(0, size.Width), (uint)Math.Max(0, size.Height), 1, 1, format, TextureUsage.Sampled | TextureUsage.TransferSource), memory)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="VulkanSceneImage"/> class, for memory that needs the same description on both sides, such as an opaque handle.</summary>
    /// <param name="description">What the engine has made the texture with: one image without mip levels. Its usage contains <see cref="TextureUsage.TransferSource"/>.</param>
    /// <param name="memory">The handle of the texture. It has to stay open until <see cref="Release"/>, and is not closed.</param>
    /// <exception cref="ArgumentException">The description has another format than those of the other constructor, has no pixel, more than one image, or does not allow the copy.</exception>
    public VulkanSceneImage(in TextureDescription description, TextureImportDescription memory)
    {
        ColorFormat = description.Format switch
        {
            PixelFormat.B8_G8_R8_A8_UNorm or PixelFormat.B8_G8_R8_A8_UNorm_SRgb => PixelFormat.B8_G8_R8_A8_UNorm_SRgb,
            PixelFormat.R8_G8_B8_A8_UNorm or PixelFormat.R8_G8_B8_A8_UNorm_SRgb => PixelFormat.R8_G8_B8_A8_UNorm_SRgb,
            PixelFormat.R16_G16_B16_A16_Float => PixelFormat.R16_G16_B16_A16_Float,
            _ => throw new ArgumentException($"A scene cannot have the format {description.Format}.", nameof(description)),
        };
        if (description is not { Kind: TextureKind.Texture2D, Width: > 0, Height: > 0, Depth: 1, MipLevels: 1, ArrayLayers: 1, SampleCount: TextureSampleCount.Count1 })
        {
            throw new ArgumentException("An image of a scene has two dimensions with at least one pixel, and no mip levels, layers or samples.", nameof(description));
        }

        if ((description.Usage & TextureUsage.TransferSource) == 0)
        {
            throw new ArgumentException($"The usage needs {nameof(TextureUsage.TransferSource)}.", nameof(description));
        }

        (Description, Memory) = (description, memory);
        Shared = new GpuFeedImage(this, new Size32((int)description.Width, (int)description.Height), Release);
    }

    /// <summary>Gets how many pixels it has.</summary>
    public Size32 Size => Shared.Size;

    /// <summary>
    /// Gets how the engine leaves the texture, and expects it back. By default it is in the layout <see cref="TextureLayout.General"/> and belongs to another device, as all textures of Direct3D do. Only an
    /// engine with Vulkan can need another state.
    /// </summary>
    public ExternalTextureState? Outside { get; init; }

    internal TextureDescription Description { get; }

    internal TextureImportDescription Memory { get; }

    /// <summary>Gets the format in which a shader of ours reads linear colors. A copy does not change the numbers.</summary>
    internal PixelFormat ColorFormat { get; }

    internal GpuFeedImage Shared { get; }

    /// <summary>Gets or sets the texture on our device.</summary>
    internal Texture? Texture { get; set; }

    /// <summary>Frees what the engine has made for the image, and closes the handle. Neither the window nor its GPU uses it any more. It is called on the window thread.</summary>
    protected virtual void Release()
    {
    }
}

/// <summary>Copies the images of a <see cref="VulkanSceneFeed{TState, TImage}"/>.</summary>
internal sealed class VulkanFeedSurface : VulkanEngineSurface, IGpuFeedSurface
{
    private readonly GpuFeed _feed;
    private readonly CommandBuffer[] _submitted = new CommandBuffer[1];
    private readonly ExternalTextureTransfer[] _transfers = new ExternalTextureTransfer[1];
    private Texture? _texture;
    private TextureImage? _image;

    public VulkanFeedSurface(VulkanGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine)
    {
        _feed = new GpuFeed(this, this, (IGpuSceneFeed)engine);
    }

    /// <inheritdoc/>
    public override bool NeedsImage => IsLost || _feed.HasWork(Drawing.NeedsFrame);

    /// <inheritdoc/>
    public override void Draw()
    {
        try
        {
            CheckLoss();
            _feed.Draw(isLost: false);
        }
        catch (Exception exception) when (_feed.IsInEngine || !base.IsLoss(exception))
        {
            Drawing.Fail(exception);
        }
    }

    /// <inheritdoc/>
    /// <remarks>An exception of the engine is about its own device.</remarks>
    protected override bool IsLoss(Exception exception) => false;

    /// <inheritdoc/>
    public void Open(GpuFeedImage image)
    {
        var shared = (VulkanSceneImage)image.Image;
        shared.Texture = Graphics.Device.ImportTexture(shared.Description, shared.Memory);
    }

    /// <inheritdoc/>
    public ImageSource Copy(GpuFeedImage image)
    {
        var shared = (VulkanSceneImage)image.Image;
        var device = Graphics.Device;
        BeginFrame();
        var last = _texture;
        if (last is null || last.Width != image.Size.Width || last.Height != image.Size.Height || last.Format != shared.ColorFormat)
        {
            var next = device.CreateTexture(TextureDescription.Texture2D((uint)image.Size.Width, (uint)image.Size.Height, 1, 1, shared.ColorFormat, TextureUsage.Sampled));
            (_texture, _image) = (next, CreateImage(next, _feed.IsOpaque));

            // XenoAtom.Graphics keeps it until the GPU has finished.
            last?.Dispose();
        }

        var commands = Commands;
        commands.Begin();
        // With the same numbers, but not always with the same format
        commands.CopyTexture(shared.Texture!, 0, 0, 0, 0, 0, _texture!, 0, 0, 0, 0, 0, _texture!.Width, _texture.Height, 1, 1);
        commands.End();
        _submitted[0] = commands;
        _transfers[0] = new ExternalTextureTransfer(shared.Texture!, shared.Outside ?? GetOutside(device, shared.Memory.HandleType));
        OnSubmitted(device.Submit(new SubmitDescription { CommandBuffers = _submitted, AcquiredTextures = _transfers, ReleasedTextures = _transfers }));
        _image!.Invalidate();
        return _image;
    }

    /// <inheritdoc/>
    public void Close(GpuFeedImage image)
    {
        var shared = (VulkanSceneImage)image.Image;
        shared.Texture?.Dispose();
        shared.Texture = null;
    }

    /// <inheritdoc/>
    protected override Bitmap? Capture() => _texture is { } texture ? Capture(texture, _image!.Alpha) : null;

    /// <inheritdoc/>
    protected override void ReleaseTargets()
    {
        _feed.Release();
        _texture?.Dispose();
        (_texture, _image) = (null, null);
        base.ReleaseTargets();
    }

    // Direct3D and DMA-BUF are not Vulkan, and the other handles come from a device of Vulkan or are treated as one.
    private static ExternalTextureState GetOutside(GraphicsDevice device, ExternalMemoryHandleType type)
    {
        var isForeign = type is ExternalMemoryHandleType.D3D11Texture or ExternalMemoryHandleType.DmaBuf && (device.Features & GraphicsFeatures.ForeignQueueFamily) != 0;
        return new ExternalTextureState(TextureLayout.General, isForeign ? ExternalTextureOwner.Foreign : ExternalTextureOwner.External);
    }
}
