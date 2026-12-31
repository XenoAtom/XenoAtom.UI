// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>Draws what a drag shows with square corners and lines, and without a tint: the part of a <see cref="DraftSkin"/> for drag and drop.</summary>
public class DraftDropLook : DropLook
{
    // Lines that lean, so that a slot is not taken for a box.
    private const double Hatch = 8;

    /// <summary>Gets the look.</summary>
    public static new DraftDropLook Default { get; } = new();

    /// <inheritdoc/>
    public override void DrawOffer(DrawContext context, RectF64 area, double radius) => base.DrawOffer(context, area, 0);

    /// <inheritdoc/>
    public override void DrawTarget(DrawContext context, RectF64 area, double radius) => context.Outline(area, 0, 3, ThemeColor.Accent);

    /// <inheritdoc/>
    public override void DrawTargetGround(DrawContext context, RectF64 area, double radius)
    {
    }

    /// <inheritdoc/>
    public override void DrawRefusal(DrawContext context, RectF64 area, double radius) => base.DrawRefusal(context, area, 0);

    /// <inheritdoc/>
    public override void DrawRefusalGround(DrawContext context, RectF64 area, double radius)
    {
    }

    /// <inheritdoc/>
    public override void DrawSlot(DrawContext context, RectF64 area)
    {
        context.Outline(area, 0, 1, ThemeColor.Accent);
        using (context.Clipping(area.Deflate(1)))
        {
            var color = context.GetColor(ThemeColor.Accent);
            for (var x = area.Left - area.Height; x < area.Right; x += Hatch)
            {
                context.Recorder.StrokeLine(new PointF64(x, area.Bottom), new PointF64(x + area.Height, area.Top), new Stroke(1), color.WithAlpha(color.A * .5), context.Transform);
            }
        }
    }
}
