// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>
/// The logo and the name, with five bands of color that bend around the logo and sweep out of the picture, as on the cover of a record from the 80s. It has its own colors for
/// a light and for a dark ground, and stands still. <c>img/XenoAtom.UI.banner.svg</c> and <c>img/XenoAtom.UI.banner.dark.svg</c> are made from the same shapes and colors.
/// </summary>
internal sealed class Banner(GalleryLook look) : ControlRenderer<Image>
{
    /// <summary>Creates the banner. For a screen reader it is an image with the name.</summary>
    public static Image Create(GalleryLook look) => new Image { Name = "XenoAtom.UI" }.Use(new Banner(look));

    public override SizeHints Measure(Image control, MeasureContext context)
    {
        var width = double.IsInfinity(context.Constraints.MaxWidth) ? 800 : context.Constraints.MaxWidth;
        var shape = BannerShape.Find(width);
        return new SizeHints(new SizeF64(width, context.Round(shape.Height * shape.Scale))) { GrowX = 1, ShrinkX = 1 };
    }

    public override void Render(Image control, DrawContext context)
    {
        var mode = context.Theme.Mode;
        var isPlain = mode == ThemeMode.HighContrast;
        var colors = mode == ThemeMode.Light ? BannerColors.Light : BannerColors.Dark;
        var isDraft = look.Skin.Value == SkinChoice.Draft;
        var radius = isDraft ? 0 : context.Theme.Sizes.PlateRadius;
        var recorder = context.Recorder;
        var shape = BannerShape.Find(context.Bounds.Width);
        var place = Matrix3x2F64.CreateScale(shape.Scale, shape.Scale) * context.Transform;

        // From right to left the bands come from the other side. The logo and the letters are never mirrored.
        var bandPlace = control.IsRightToLeft ? Matrix3x2F64.CreateScale(-1, 1) * Matrix3x2F64.CreateTranslation(shape.Width, 0) * place : place;

        // The height of the control is a whole number of pixels, and can be a little more than the one of the shape.
        var all = RectF64.FromSize(0, 0, shape.Width, context.Bounds.Height / shape.Scale);
        using (recorder.Clip(new RoundedRectF64(context.Bounds, radius), context.Transform))
        {
            if (isPlain)
            {
                recorder.FillRect(all, context.GetColor(ThemeColor.Plate), place);
            }
            else
            {
                recorder.FillRect(all, shape.CreateGround(colors), bandPlace);
                recorder.FillRect(all, shape.CreateBlueGlow(colors), bandPlace);
                recorder.FillRect(all, shape.CreateRoseGlow(colors), bandPlace);
                using (recorder.Layer(new LayerOptions { Blur = BannerShape.ShadowBlur * shape.Scale, Opacity = colors.Shadow }))
                {
                    recorder.Stroke(shape.CreateShadow(out var width), new Stroke(width), BannerColors.ShadowColor, bandPlace);
                }
            }

            for (var i = 0; i < BannerShape.Bands.Length; i++)
            {
                var (from, to) = isDraft ? ((i + .2) * shape.Band, (i + .8) * shape.Band) : shape.FindBand(i);
                recorder.Stroke(shape.CreateLine((from + to) / 2), new Stroke(to - from), shape.CreateBandColors(i), bandPlace);
            }

            var logo = new PointF64((control.IsRightToLeft ? shape.Width - shape.LogoCenter.X : shape.LogoCenter.X) - (shape.LogoSize / 2), shape.LogoCenter.Y - (shape.LogoSize / 2));
            Logo.Draw(recorder, logo, shape.LogoSize, place);
            Write(recorder, Logo.Name, 0, Logo.FullLength, shape.Name, shape.NameSize, colors.Ink);
            Write(recorder, Logo.Suffix, Logo.NameLength, Logo.FullLength, shape.Name, shape.NameSize, colors.Ink);
            Write(recorder, Logo.Tagline, 0, Logo.TaglineLength, shape.Tagline, shape.TaglineSize, colors.Tagline);
        }

        if (isPlain || isDraft)
        {
            context.Outline(context.Bounds, radius, 1, ThemeColor.LineStrong);
        }

        void Write(PictureRecorder recorder, GeometryPath path, double start, double length, PointF64 at, double size, Color color)
        {
            var scale = size / 100;
            var left = control.IsRightToLeft ? shape.Width - at.X - (length * scale) : at.X;
            recorder.Fill(path, color, Matrix3x2F64.CreateScale(scale, scale) * Matrix3x2F64.CreateTranslation(left + (start * scale), at.Y) * place);
        }
    }
}
