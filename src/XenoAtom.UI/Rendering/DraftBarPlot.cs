// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the bars of a <see cref="BarChart"/> with a thin edge and a light ground, and without round ends.</summary>
public class DraftBarPlot : TimbreBarPlot
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftBarPlot Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawGrid(BarPlot control, DrawContext context, RectF64 plot)
    {
        base.DrawGrid(control, context, plot);
        context.Outline(plot, 0, 1, ThemeColor.LineStrong);
    }

    /// <inheritdoc/>
    protected override void DrawBar(BarPlot control, DrawContext context, ChartSeries series, RoundedRectF64 bar)
    {
        var (place, color, pattern) = (bar.Rect, GetColor(control, series), BarShape.GetPattern(context, series));
        if (pattern > 0)
        {
            BarShape.Draw(context, new RoundedRectF64(place, 0), color, pattern);
            return;
        }

        context.Recorder.FillRect(place, context.GetColor(color).WithAlpha(.35), context.Transform);
        context.Outline(place, 0, 1, color);
    }
}
