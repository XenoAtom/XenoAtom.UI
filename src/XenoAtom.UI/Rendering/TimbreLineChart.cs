// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>Gives the parts of a <see cref="LineChart"/> their places: a header, the names of the series when they stand in rows, and the lines with their axes.</summary>
public class TimbreLineChart : ControlRenderer<LineChart>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreLineChart Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(LineChart control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        _ = ChartParts.Measure(control, context);
        context.Measure(control.ResetPart, new LayoutConstraints(context.Constraints.MaxWidth, double.PositiveInfinity));
        context.Measure(control.PlotPart, context.Constraints);
        context.Measure(control.CursorPart, context.Constraints);
        return new SizeHints(context.RoundUp(new SizeF64(560, 280))) { Min = new SizeF64(120, 100), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(LineChart control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var (top, height) = ChartParts.Arrange(control, context, hasKeys: !control.HasNamesAtEnds(bounds.Size));

        // The button lies in the first row, at its end, so nothing moves when it comes.
        var reset = context.Measure(control.ResetPart, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural;
        context.Arrange(control.ResetPart, RectF64.FromSize(bounds.Right - reset.Width, Math.Max(0, (height - reset.Height) / 2), reset.Width, reset.Height));
        control.ArrangePlot(context, new RectF64(0, top, bounds.Right, bounds.Bottom));
    }

    /// <inheritdoc/>
    public override void Render(LineChart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Content(control, ThemeColor.Ink);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the lines, without the axes.</remarks>
    protected override void DrawFocus(LineChart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        ChartParts.DrawFocus(control, context, control.Frame.Plot);
    }
}
