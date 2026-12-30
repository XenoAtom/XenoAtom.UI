// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Samples;
using XenoAtom.Drawing;
using XenoAtom.Drawing.Svg;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;

namespace Gallery.Looks;

/// <summary>An SVG file on the wall of its page.</summary>
/// <param name="File">The name of the file in <c>Svg</c>.</param>
/// <param name="Name">What it is.</param>
/// <param name="Text">What to see in it, or who has made it.</param>
/// <param name="Focus">What stays in sight when the drawing is enlarged, from 0 to 1 in both directions.</param>
/// <param name="Fill">How much of the paper it fills, up to 1.</param>
internal sealed record SvgDrawing(string File, string Name, string Text, PointF64 Focus, double Fill = .86)
{
    // It is read when somebody comes to the page. It never changes, so all windows share it.
    private readonly Lazy<SvgPicture> _picture = new(() => SvgSample.Load(File));

    public SvgPicture Picture => _picture.Value;

    /// <summary>Gets the part of the drawing that covers a paper. It can be larger than the drawing.</summary>
    /// <param name="paper">The size of the paper.</param>
    /// <param name="zoom">How much the drawing is enlarged, from 1 on.</param>
    public RectF64 GetPart(SizeF64 paper, double zoom)
    {
        var all = Picture.Size;
        var scale = Math.Min(paper.Width / all.Width, paper.Height / all.Height) * Fill * zoom;
        var (width, height) = (paper.Width / scale, paper.Height / scale);
        return RectF64.FromSize(Find(all.Width, width, Focus.X), Find(all.Height, height, Focus.Y), width, height);

        // In the middle while all of it is seen.
        static double Find(double all, double part, double focus) => (all - part) * (part >= all ? .5 : focus);
    }
}

/// <summary>
/// Draws an SVG file on a sheet of light paper, in each theme: most files are made for it. All sheets have one shape, so nothing moves when another file is chosen.
/// </summary>
/// <param name="drawing">The file.</param>
/// <param name="zoom">How much it is enlarged in percent, or nothing for 100.</param>
/// <param name="hasPixels">Whether it shows what an image without shapes has: the pixels of 100 %, enlarged.</param>
internal sealed class SvgPaper(SvgDrawing drawing, State<double>? zoom = null, State<bool>? hasPixels = null) : ControlRenderer<Image>
{
    private const double Shape = 484d / 276;

    private static readonly Color s_paper = Color.Parse("#f8f9fc");

    public override SizeHints Measure(Image control, MeasureContext context)
    {
        var width = Math.Min(context.Constraints.MaxWidth, control.MaxWidth);
        width = double.IsInfinity(width) ? 484 : width;
        return new SizeHints(new SizeF64(width, context.Round(width / Shape))) { Min = default, ShrinkX = 1 };
    }

    public override void Render(Image control, DrawContext context)
    {
        var (bounds, screen, enlarged) = (context.Bounds, control.Window!.Scale, (zoom?.Value ?? 100) / 100);
        if (bounds.IsEmpty)
        {
            return;
        }

        var detail = hasPixels?.Value == true ? screen / enlarged : screen;
        var pixels = new Size32((int)Math.Ceiling(bounds.Width * detail), (int)Math.Ceiling(bounds.Height * detail));
        var part = drawing.GetPart(bounds.Size, enlarged);
        using (context.Recorder.Clip(new RoundedRectF64(bounds, 6), context.Transform))
        {
            // Below a drawing that covers all of it, the paper would shine through at the round corners.
            if (part.Width > drawing.Picture.Size.Width + 1e-6 || part.Height > drawing.Picture.Size.Height + 1e-6 || drawing.Fill < 1)
            {
                context.Fill(bounds, s_paper);
            }

            Keep(control, static () => new SvgSample.SvgImage()).Draw(context, drawing.Picture, part, bounds, pixels);
        }

        context.Outline(bounds, 6, 1, ThemeColor.Line);
    }
}
