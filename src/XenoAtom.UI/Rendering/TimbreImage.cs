// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws an image. Before its file is there, its place is a quiet field, and a file that cannot be shown leaves an icon in it.</summary>
public class TimbreImage : ControlRenderer<Image>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreImage Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Image control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var natural = control.NaturalSize;
        if (natural.Width <= 0 || natural.Height <= 0)
        {
            // Nobody knows its size. An error is seen in any case.
            var side = control.Error is null ? 0 : context.Sizes.Control;
            return new SizeHints(new SizeF64(side, side));
        }

        // Where the app gives one side, the other one follows. It is never larger than the room.
        var scale = !double.IsNaN(control.Width) ? control.Width / natural.Width : !double.IsNaN(control.Height) ? control.Height / natural.Height : 1;
        scale = Math.Min(scale, Math.Min(context.Constraints.MaxWidth / natural.Width, context.Constraints.MaxHeight / natural.Height));
        return new SizeHints(context.RoundUp(new SizeF64(natural.Width * scale, natural.Height * scale))) { Min = default, ShrinkX = 1 };
    }

    /// <inheritdoc/>
    public override void Render(Image control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Shown is not { } image)
        {
            if (control.IsLoading || control.Error is not null)
            {
                DrawPlace(control, context);
            }

            return;
        }

        var bounds = context.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        // The pixels can be fewer, and are rounded then. The shape of the image is not.
        var size = Image.GetSize(control.Fit, control.NaturalSize, bounds.Size);
        var place = RectF64.FromSize((bounds.Width - size.Width) / 2, (bounds.Height - size.Height) / 2, size.Width, size.Height);
        if (image is PictureImage)
        {
            // Its pixels are those of the screen, so it begins at one.
            var scale = control.SystemWindow!.Scale;
            var pixels = Image.GetPixels(size, scale);
            size = new SizeF64(pixels.Width / scale, pixels.Height / scale);
            place = RectF64.FromSize(Begin(bounds.Width - size.Width), Begin(bounds.Height - size.Height), size.Width, size.Height);

            // A little more, because a whole number of pixels can be rounded to less than that.
            double Begin(double space) => Math.Floor((space / 2 * scale) + 1e-6) / scale;
        }

        var options = default(ImageOptions);
        if (control.Fit == ImageFit.Cover && size.Width > 0 && size.Height > 0)
        {
            // Only the part that is seen.
            var (x, y) = (image.Size.Width / size.Width, image.Size.Height / size.Height);
            options = new ImageOptions { Source = new RectF64(-place.Left * x, -place.Top * y, (bounds.Width - place.Left) * x, (bounds.Height - place.Top) * y) };
            place = bounds;
        }

        context.Recorder.DrawImage(image, place, options, context.Transform);
    }

    /// <summary>Draws the place while no image is there.</summary>
    /// <param name="control">The image.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawPlace(Image control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Surface(context.Bounds, 0, ThemeColor.Well, Relief.Well);
        if (control.Error is not null)
        {
            DrawIcon(control, context);
        }
    }

    /// <summary>Draws the icon of an image that cannot be shown.</summary>
    /// <param name="control">The image.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawIcon(Image control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (center, side) = (context.Bounds.Center, Math.Min(context.Theme.Sizes.Icon, Math.Min(context.Bounds.Width, context.Bounds.Height)));
        context.Icon(Icons.Warning, RectF64.FromSize(center.X - (side / 2), center.Y - (side / 2), side, side), ThemeColor.InkFaint);
    }
}
