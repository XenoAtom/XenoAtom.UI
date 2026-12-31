// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>Gives the parts of a <see cref="BarChart"/> their places: a header, the names of the series, and the bars.</summary>
public class TimbreBarChart : ControlRenderer<BarChart>
{
    // Bars to the side need this height for each item, up to a number of items.
    private const double Row = 26;
    private const double BarOfGroup = 14;
    private const int MaxRows = 12;

    /// <summary>Gets the renderer.</summary>
    public static TimbreBarChart Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(BarChart control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var above = ChartParts.Measure(control, context);
        context.Measure(control.PlotPart, context.Constraints);
        context.Measure(control.CursorPart, context.Constraints);
        var height = 280d;
        if (control.IsHorizontal)
        {
            var bars = 0;
            for (var i = 0; i < control.SeriesCount; i++)
            {
                bars += control.GetSeries(i).IsShown ? 1 : 0;
            }

            // Below the bars there can be an axis.
            var row = control.IsStacked || bars < 2 ? Row : (bars * BarOfGroup) + (Row - BarOfGroup);
            var axis = control.Values == BarValues.Bars || (control.Values == BarValues.Auto && bars < 2) ? 0 : context.Sizes.GetText(TextKind.Caption).LineHeight + 6;
            height = above + (Math.Clamp(control.ItemCount, 1, MaxRows) * row * context.Sizes.TextScale) + axis;
        }

        return new SizeHints(context.RoundUp(new SizeF64(560, height))) { Min = new SizeF64(120, 100), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(BarChart control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (top, _) = ChartParts.Arrange(control, context, hasKeys: true);
        control.ArrangePlot(context, new RectF64(0, top, context.Bounds.Right, context.Bounds.Bottom));
    }

    /// <inheritdoc/>
    public override void Render(BarChart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Content(control, ThemeColor.Ink);
    }

    /// <inheritdoc/>
    /// <remarks>The ring is around the bars, without the axis.</remarks>
    protected override void DrawFocus(BarChart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        ChartParts.DrawFocus(control, context, control.Frame.Plot);
    }
}
