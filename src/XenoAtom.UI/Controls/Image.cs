// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows an image: a file, or one that the app has made.</summary>
/// <remarks>
/// <code>
/// new Image("photos/alps.jpg") { Name = "The Alps", Width = 240, Height = 160, Fit = ImageFit.Cover }
/// </code>
/// A file is read and decoded on other threads, and for the size in which it is shown. An image that comes again is taken from a cache of the application.
/// Give the image a <see cref="Visual.Width"/> and a <see cref="Visual.Height"/> when you know them: then nothing moves when the file is there.
/// <para>A screen reader says the <see cref="Visual.Name"/>, and nothing about an image without one.</para>
/// </remarks>
public sealed partial class Image : Control
{
    private ImageLoader? _loader;

    /// <summary>Initializes a new instance of the <see cref="Image"/> class.</summary>
    public Image()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Image"/> class for a file.</summary>
    /// <param name="path">The path of the file. See <see cref="Path"/>.</param>
    public Image(string? path) => Path = path;

    /// <summary>Initializes a new instance of the <see cref="Image"/> class for an image that is in memory.</summary>
    /// <param name="source">The image, such as a <see cref="Bitmap"/>.</param>
    public Image(ImageSource? source) => Source = source;

    /// <summary>Gets or sets an image that is in memory. It wins over <see cref="Path"/>.</summary>
    /// <remarks>
    /// A <see cref="PictureImage"/> is drawn with as many pixels as it covers on the screen, so its shapes are sharp at each size. Its own <see cref="ImageSource.Size"/>
    /// only gives its shape, and says how large it is without a <see cref="Visual.Width"/> and a <see cref="Visual.Height"/>. While its place changes in each frame, such as
    /// when somebody pulls the edge of the window, the last pixels are stretched, and the sharp ones come when it rests.
    /// </remarks>
    [Bindable(Kind = PropertyKind.Content)]
    public partial ImageSource? Source { get; set; }

    /// <summary>
    /// Gets or sets the path of a file. One that is not complete begins in the folder of the application, <see cref="AppContext.BaseDirectory"/>. With
    /// <see langword="null"/> there is none.
    /// </summary>
    [Bindable]
    public partial string? Path { get; set; }

    /// <summary>Gets or sets how the image fills its place. By default the whole image is seen.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    public partial ImageFit Fit { get; set; }

    /// <summary>Gets why the file cannot be shown, or <see langword="null"/>.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    public partial Exception? Error { get; private set; }

    /// <summary>Gets the image to draw, or <see langword="null"/> while there is none.</summary>
    /// <remarks>For a <see cref="PictureImage"/>, this is one with the pixels of the screen while the image is in a window.</remarks>
    public ImageSource? Shown => Source is { } source ? source is PictureImage picture && Drawn is { } drawn && IsSamePicture(picture, drawn) ? drawn : source : Loaded?.Bitmap;

    /// <summary>Gets whether the file is not there yet.</summary>
    public bool IsLoading => Shown is null && Path is not null && Error is null;

    /// <summary>Gets the size that the image has by itself, or nothing while nobody knows it. A file can say that it has more pixels than units.</summary>
    public SizeF64 NaturalSize => Source is { Size: var size } ? new SizeF64(size.Width, size.Height) : Loaded?.NaturalSize ?? default;

    /// <summary>Gets what the loader has found. The size can be known before the pixels.</summary>
    [Bindable(Kind = PropertyKind.Content)]
    internal partial LoadedImage? Loaded { get; private set; }

    /// <summary>Gets the picture of <see cref="Source"/> with the pixels of its place.</summary>
    [Bindable(Kind = PropertyKind.Picture)]
    internal partial PictureImage? Drawn { get; private set; }

    /// <inheritdoc/>
    protected override int FadingStates => 0;

    /// <summary>Reads the file again, also after an error. A file that has changed is seen after this.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Reload()
    {
        VerifyAccess();
        _loader?.Reload();
    }

    /// <summary>Gets the size of an image that fills a room.</summary>
    internal static SizeF64 GetSize(ImageFit fit, SizeF64 image, SizeF64 room)
    {
        if (fit == ImageFit.Fill || image.Width <= 0 || image.Height <= 0)
        {
            return room;
        }

        var (x, y) = (room.Width / image.Width, room.Height / image.Height);
        var scale = fit == ImageFit.Cover ? Math.Max(x, y) : Math.Min(x, y);
        return new SizeF64(image.Width * scale, image.Height * scale);
    }

    /// <summary>Gets the pixels that an image covers on the screen, at least one in each direction.</summary>
    internal static Size32 GetPixels(SizeF64 size, double scale)
    {
        return new Size32(Round(size.Width), Round(size.Height));

        // A PictureImage with too many pixels is drawn with fewer.
        int Round(double length) => (int)Math.Clamp(Math.Round(length * scale, MidpointRounding.AwayFromZero), 1, 1 << 24);
    }

    /// <summary>Gets whether two images show the same, maybe with different pixels.</summary>
    internal static bool IsSamePicture(PictureImage a, PictureImage b) => ReferenceEquals(a.Picture, b.Picture) && a.Area == b.Area && a.BlendSpace == b.BlendSpace;

    internal void Show(PictureImage? drawn) => Drawn = drawn;

    internal void Show(LoadedImage? loaded, Exception? error) => (Loaded, Error) = (loaded, error);

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetImage(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        if (Name is null)
        {
            return;
        }

        semantics.Role = Role.Image;
        if (IsLoading)
        {
            semantics.States |= SemanticStates.Busy;
        }
        else if (Shown is null && Error is not null)
        {
            semantics.Error = UIStrings.Of(this).ImageHasFailed;
        }
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        _loader = new ImageLoader(this, SystemWindow!);
        SystemWindow!.Queue.Enqueue(_loader);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        // The cache decides what stays in memory.
        _loader?.Stop();
        _loader = null;
    }
}
