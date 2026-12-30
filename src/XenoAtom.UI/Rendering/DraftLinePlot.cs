// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the lines of a <see cref="LineChart"/> thin, in a frame, with a very light ground of one color.</summary>
public class DraftLinePlot : TimbreLinePlot
{
    /// <summary>Gets the renderer.</summary>
    public static new DraftLinePlot Default { get; } = new();

    /// <inheritdoc/>
    protected override void DrawGrid(LinePlot control, DrawContext context, RectF64 plot)
    {
        base.DrawGrid(control, context, plot);
        context.Outline(plot, 0, 1, ThemeColor.LineStrong);
    }

    /// <inheritdoc/>
    protected override void DrawLine(LinePlot control, DrawContext context, LineSeries series, PathBuilder path)
        => context.Recorder.Stroke(path, new Stroke(1) { Cap = LineCap.Round, Join = LineJoin.Round }, context.GetColor(GetColor(control, series)), context.Transform);

    /// <inheritdoc/>
    protected override void DrawGround(LinePlot control, DrawContext context, LineSeries series, PathBuilder path, RectF64 plot)
        => context.Recorder.Fill(path, context.GetColor(GetColor(control, series)).WithAlpha(.1), context.Transform);
}
