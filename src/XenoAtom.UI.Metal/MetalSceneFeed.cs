// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Metal;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Gpu;
using XenoAtom.UI.Hosting;
using static Pomme.CoreGraphics;

namespace XenoAtom.UI.Metal;

/// <summary>Shows in a <see cref="SceneView{TState}"/> what an engine draws by itself: with a queue and a thread of its own, or in another process.</summary>
/// <typeparam name="TState">What it draws.</typeparam>
/// <typeparam name="TImage">An image of the engine: a <see cref="MetalSceneImage"/>, or a class derived from it with what the engine needs to draw into it.</typeparam>
/// <remarks>
/// <para>
/// The window asks with <see cref="BeginRender"/> for one image at a time. The engine draws it when and where it wants, and calls <see cref="EndRender"/> when its GPU has finished. Until then the window
/// shows the last image, and is never held up. It copies each image, so the engine gets it back soon.
/// </para>
/// <code>
/// using XenoAtom.Drawing;
/// using XenoAtom.UI.Metal;
///
/// sealed class OtherEngine : MetalSceneFeed&lt;Camera, MetalSceneImage&gt;
/// {
///     private readonly RenderThread _thread = new();
///
///     protected override MetalSceneImage CreateImage(Size32 size) =&gt; new(_thread.CreateTexture(size));
///
///     protected override void BeginRender(MetalFeedFrame&lt;MetalSceneImage&gt; frame)
///         =&gt; _thread.Draw(State, frame.Image.Texture, finished: () =&gt; EndRender(frame));
///
///     protected override void Release() =&gt; _thread.Stop();
/// }
/// </code>
/// </remarks>
public abstract class MetalSceneFeed<TState, TImage> : SceneEngine<TState>, IGpuSceneFeed
    where TImage : MetalSceneImage
{
    private volatile GpuFeed? _feed;

    /// <summary>Initializes a new instance of the <see cref="MetalSceneFeed{TState, TImage}"/> class.</summary>
    protected MetalSceneFeed()
    {
    }

    /// <summary>Gets whether the images cover all that is behind them. By default they do, and their alpha does not count. Otherwise their linear colors are multiplied by their alpha.</summary>
    protected virtual bool IsOpaque => true;

    /// <summary>Called on the window thread before the first image, and again for each other device of the windows.</summary>
    /// <param name="device">The device of the windows. An engine in the same program can use it with a queue of its own.</param>
    protected virtual void Create(MTLDeviceProtocol device)
    {
    }

    /// <summary>Makes an image that the engine can draw into. It is called on the window thread, for up to three images of each size.</summary>
    /// <param name="size">How many pixels it has to have.</param>
    /// <returns>The image, a new one each time. The window releases it.</returns>
    protected abstract TImage CreateImage(Size32 size);

    /// <summary>
    /// Asks the engine for an image, because the last one is not right any more. It is called on the window thread, and returns at once: the engine draws on a thread of its own. The next call comes only
    /// after <see cref="EndRender"/>.
    /// </summary>
    /// <param name="frame">The image to draw into, with the time and the scale.</param>
    protected abstract void BeginRender(MetalFeedFrame<TImage> frame);

    /// <summary>
    /// Shows an image. Call it when the GPU has finished drawing it, which a completed handler of its commands tells, and not before: the window does not wait for it. Any thread can call it.
    /// </summary>
    /// <param name="frame">What the last <see cref="BeginRender"/> has got.</param>
    /// <returns>Whether somebody shows it. After the engine was released it is <see langword="false"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="frame"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">The image has ended already.</exception>
    protected bool EndRender(MetalFeedFrame<TImage> frame)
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

    void IGpuSceneFeed.Create(MetalGraphics graphics) => Create(graphics.Renderer.Device);

    GpuFeedImage IGpuSceneFeed.CreateImage(Size32 size) => (CreateImage(size) ?? throw new InvalidOperationException("The engine has made no image.")).Shared;

    void IGpuSceneFeed.BeginRender(GpuFeedImage image) => BeginRender(new((TImage)image.Image, image.Request));

    GpuSceneSurface IGpuSceneEngine.CreateSurface(MetalGraphics graphics, SceneDrawing drawing) => new MetalFeedSurface(graphics, drawing, this);
}

/// <summary>One request for an image, for an engine with a device of its own.</summary>
/// <typeparam name="TImage">The image.</typeparam>
public readonly struct MetalFeedFrame<TImage>
    where TImage : MetalSceneImage
{
    private readonly (long Number, double Scale, TimeSpan Time, TimeSpan Elapsed) _request;

    internal MetalFeedFrame(TImage image, in (long, double, TimeSpan, TimeSpan) request) => (Image, _request) = (image, request);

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

/// <summary>An image of a <see cref="MetalSceneFeed{TState, TImage}"/>: a texture that both the engine and the windows can use.</summary>
public class MetalSceneImage
{
    private readonly IOSurfaceRef _surface;
    private MTLTextureProtocol _texture;

    /// <summary>Initializes a new instance of the <see cref="MetalSceneImage"/> class with a texture of an engine in the same program.</summary>
    /// <param name="texture">
    /// A 2D texture without mip levels. Its format is <c>BGRA8Unorm</c> or <c>RGBA8Unorm</c>, with or without sRGB, whose numbers are colors in sRGB in any case, or <c>RGBA16Float</c> with linear
    /// colors. The image keeps it until <see cref="Release"/>.
    /// </param>
    /// <exception cref="ArgumentException">There is no texture, its format is another one, or it has mip levels or samples.</exception>
    public MetalSceneImage(MTLTextureProtocol texture)
        : this(GetSize(texture), texture.PixelFormat())
    {
        objc_retain(texture);
        _texture = texture;
    }

    /// <summary>Initializes a new instance of the <see cref="MetalSceneImage"/> class with a surface, which an engine in another process or with another API can share.</summary>
    /// <param name="surface">The surface, with one plane. It has to live until <see cref="Release"/>.</param>
    /// <param name="size">How many pixels it has.</param>
    /// <param name="format">Its format, one of those of the other constructor.</param>
    /// <exception cref="ArgumentException">There is no surface or no pixel, or the format is another one.</exception>
    public MetalSceneImage(IOSurfaceRef surface, Size32 size, MTLPixelFormat format)
        : this(size, format)
    {
        if (surface.Handle == 0)
        {
            throw new ArgumentException("There is no surface.", nameof(surface));
        }

        _surface = surface;
    }

    private MetalSceneImage(Size32 size, MTLPixelFormat format)
    {
        ColorFormat = format switch
        {
            MTLPixelFormat.MTLPixelFormatBGRA8Unorm or MTLPixelFormat.MTLPixelFormatBGRA8Unorm_sRGB => MTLPixelFormat.MTLPixelFormatBGRA8Unorm_sRGB,
            MTLPixelFormat.MTLPixelFormatRGBA8Unorm or MTLPixelFormat.MTLPixelFormatRGBA8Unorm_sRGB => MTLPixelFormat.MTLPixelFormatRGBA8Unorm_sRGB,
            MTLPixelFormat.MTLPixelFormatRGBA16Float => MTLPixelFormat.MTLPixelFormatRGBA16Float,
            _ => throw new ArgumentException($"A scene cannot have the format {format}.", nameof(format)),
        };
        if (size is not { Width: > 0, Height: > 0 })
        {
            throw new ArgumentException("An image of a scene has at least one pixel.", nameof(size));
        }

        Format = format;
        Shared = new GpuFeedImage(this, size, Release);
    }

    /// <summary>Gets how many pixels it has.</summary>
    public Size32 Size => Shared.Size;

    /// <summary>Gets the texture. Of a surface it is there as soon as the window has the image.</summary>
    public MTLTextureProtocol Texture => _texture;

    internal MTLPixelFormat Format { get; }

    /// <summary>Gets the format in which a shader of ours reads linear colors. A copy does not change the numbers.</summary>
    internal MTLPixelFormat ColorFormat { get; }

    internal GpuFeedImage Shared { get; }

    /// <summary>Frees what the engine has made for the image. Neither the window nor its GPU uses it any more. It is called on the window thread.</summary>
    protected virtual void Release()
    {
    }

    private static Size32 GetSize(MTLTextureProtocol texture)
    {
        if (texture.Handle == 0)
        {
            throw new ArgumentException("There is no texture.", nameof(texture));
        }

        return texture.TextureType() == MTLTextureType.MTLTextureType2D && texture.MipmapLevelCount() == 1
            ? new Size32((int)texture.Width(), (int)texture.Height())
            : throw new ArgumentException("An image of a scene has two dimensions, and no mip levels or samples.", nameof(texture));
    }

    /// <summary>Makes the texture of a surface.</summary>
    internal void Open(MTLDeviceProtocol device)
    {
        if (_surface.Handle == 0)
        {
            return;
        }

        using var pool = new AutoreleasePool();
        var description = MTLTextureDescriptor.Texture2DDescriptorWithPixelFormatWidthHeightMipmapped(Format, (nuint)Size.Width, (nuint)Size.Height, false);
        description.SetUsage(MTLTextureUsage.MTLTextureUsageShaderRead | MTLTextureUsage.MTLTextureUsageRenderTarget);
        _texture = device.NewTextureWithDescriptorIosurfacePlane(description, _surface, 0);
        if (_texture.Handle == 0)
        {
            throw new MetalException($"Metal cannot use the surface of a scene with {Size.Width} × {Size.Height} pixels.");
        }
    }

    internal void Close()
    {
        if (_texture.Handle != 0)
        {
            objc_release(_texture);
            _texture = default;
        }
    }
}

/// <summary>Copies the images of a <see cref="MetalSceneFeed{TState, TImage}"/>.</summary>
internal sealed class MetalFeedSurface : MetalEngineSurface, IGpuFeedSurface
{
    private readonly GpuFeed _feed;
    private Copies? _copies;

    public MetalFeedSurface(MetalGraphics graphics, SceneDrawing drawing, SceneEngine engine) : base(graphics, drawing, engine)
    {
        _feed = new GpuFeed(this, this, (IGpuSceneFeed)engine);
    }

    /// <inheritdoc/>
    public override bool NeedsImage => _feed.HasWork(Drawing.NeedsFrame || HasLostImage);

    /// <inheritdoc/>
    public override void Draw()
    {
        try
        {
            _feed.Draw(HasLostImage);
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
    public void Open(GpuFeedImage image) => ((MetalSceneImage)image.Image).Open(Graphics.Renderer.Device);

    /// <inheritdoc/>
    public ImageSource Copy(GpuFeedImage image)
    {
        var shared = (MetalSceneImage)image.Image;
        var renderer = Graphics.Renderer;
        BeginFrame();
        ResetFailures();
        if (_copies is not { } copies || copies.Size != image.Size || copies.Format != shared.Format)
        {
            copies = new Copies(renderer.Device, shared, _feed.IsOpaque);
            _copies?.Dispose();
            _copies = copies;
        }

        var commands = MetalGraphics.CreateCommands(renderer);
        var copy = commands.BlitCommandEncoder();
        if (copy.Handle == 0)
        {
            throw new MetalException("Metal has no memory for the commands of a scene.");
        }

        copy.CopyFromTextureToTexture(shared.Texture, copies.Target);
        copy.AsMTLCommandEncoderProtocol.EndEncoding();
        Commit(commands);
        copies.Image.Invalidate();
        return copies.Image;
    }

    /// <inheritdoc/>
    public void Close(GpuFeedImage image) => ((MetalSceneImage)image.Image).Close();

    /// <inheritdoc/>
    protected override Bitmap? Capture() => _copies is { } copies ? Capture(copies.Color, copies.ColorFormat, copies.Size, copies.Image.Alpha) : null;

    /// <inheritdoc/>
    protected override void ReleaseTargets()
    {
        _feed.Release();
        _copies?.Dispose();
        _copies = null;
        base.ReleaseTargets();
    }

    /// <summary>The image that the window shows.</summary>
    private sealed class Copies : IDisposable
    {
        private readonly MTLTextureProtocol _view;

        public Copies(MTLDeviceProtocol device, MetalSceneImage image, bool isOpaque)
        {
            (Size, Format, ColorFormat) = (image.Size, image.Format, image.ColorFormat);
            try
            {
                // Metal copies only between the same formats. So one without sRGB is read through a view.
                Target = MetalGraphics.CreateTexture(device, image.Size, image.Format);
                if (image.Format != image.ColorFormat)
                {
                    _view = Target.NewTextureViewWithPixelFormat(image.ColorFormat);
                    if (_view.Handle == 0)
                    {
                        throw new MetalException("Metal has no memory for the image of a scene.");
                    }
                }

                Image = CreateImage(Color, isOpaque);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public Size32 Size { get; }

        public MTLPixelFormat Format { get; }

        public MTLPixelFormat ColorFormat { get; }

        public MTLTextureProtocol Target { get; }

        /// <summary>Gets the texture with its colors in sRGB, or the linear ones.</summary>
        public MTLTextureProtocol Color => _view.Handle != 0 ? _view : Target;

        public TextureImage Image { get; }

        // The commands of the GPU keep what they use.
        public void Dispose()
        {
            Image?.Dispose();
            ReleaseObject(_view.Handle);
            ReleaseObject(Target.Handle);
        }
    }
}
