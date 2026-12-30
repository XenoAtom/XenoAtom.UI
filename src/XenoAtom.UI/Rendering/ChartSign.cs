// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The sign of a series, so that nobody needs to know its color: a circle, a square, a diamond, two triangles and a cross. From the seventh series on they are hollow. A series of bars has a small bar.</summary>
internal static class ChartSign
{
    // Each has about the same area, around 0, 0.
    private static GeometryPath Circle => field ??= new PathBuilder().AddEllipse(RectF64.FromSize(-.5, -.5, 1, 1)).Build();

    private static GeometryPath Square => field ??= new PathBuilder().AddRect(RectF64.FromSize(-.45, -.45, .9, .9)).Build();

    private static GeometryPath Diamond => field ??= new PathBuilder().AddPolygon(new(0, -.64), new(.64, 0), new(0, .64), new(-.64, 0)).Build();

    private static GeometryPath Up => field ??= new PathBuilder().AddPolygon(new(0, -.6), new(.64, .5), new(-.64, .5)).Build();

    private static GeometryPath Down => field ??= new PathBuilder().AddPolygon(new(0, .6), new(-.64, -.5), new(.64, -.5)).Build();

    private static GeometryPath Cross => field ??= new PathBuilder().AddPolygon(
        new(-.2, -.58), new(.2, -.58), new(.2, -.2), new(.58, -.2), new(.58, .2), new(.2, .2), new(.2, .58), new(-.2, .58), new(-.2, .2), new(-.58, .2), new(-.58, -.2), new(-.2, -.2)).Build();

    /// <summary>Draws the sign of a series.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="series">The series.</param>
    /// <param name="center">Its middle.</param>
    /// <param name="size">Its size.</param>
    /// <param name="color">Its color.</param>
    /// <param name="isHollow">Whether only its edge is there.</param>
    public static void Draw(DrawContext context, ChartSeries series, PointF64 center, double size, ThemeColor color, bool isHollow = false)
    {
        if (series.IsOfBars)
        {
            // A small bar, with the pattern that the large ones have.
            var bar = new RoundedRectF64(RectF64.FromSize(center.X - (size / 2) - .5, center.Y - (size / 2) - .5, size + 1, size + 1), 2);
            if (isHollow)
            {
                BarShape.Outline(context, bar, context.GetColor(color));
            }
            else
            {
                BarShape.Draw(context, bar, color, BarShape.GetPattern(context, series));
            }

            return;
        }

        var path = GetPath(series.Slot);
        if (isHollow || series.Slot >= ChartSeries.ColorCount)
        {
            const double line = 1.5;
            context.Recorder.Stroke(path, new Stroke(line / (size - line)) { Join = LineJoin.Miter }, context.GetColor(color), GetTransform(context, center, size - line));
        }
        else
        {
            context.Recorder.Fill(path, context.GetColor(color), GetTransform(context, center, size));
        }
    }

    /// <summary>Draws what is around a sign that lies on lines, so that it stands out.</summary>
    public static void DrawRing(DrawContext context, ChartSeries series, PointF64 center, double size, double width, ThemeColor color)
    {
        var path = GetPath(series.Slot);
        var transform = GetTransform(context, center, size);
        context.Recorder.Stroke(path, new Stroke(2 * width / size) { Join = LineJoin.Round }, context.GetColor(color), transform);
        context.Recorder.Fill(path, context.GetColor(color), transform);
    }

    private static Matrix3x2F64 GetTransform(DrawContext context, PointF64 center, double size) => new Matrix3x2F64(size, 0, 0, size, center.X, center.Y) * context.Transform;

    private static GeometryPath GetPath(int slot) => (slot % ChartSeries.ColorCount) switch
    {
        1 => Square,
        2 => Diamond,
        3 => Up,
        4 => Down,
        5 => Cross,
        _ => Circle,
    };
}
