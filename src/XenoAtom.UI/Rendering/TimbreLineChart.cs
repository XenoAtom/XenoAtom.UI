// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>Gives the parts of a <see cref="LineChart"/> their places: a header, the names of the series when they stand in rows, and the lines with their axes.</summary>
public class TimbreLineChart : ControlRenderer<LineChart>
{
    private const double Gap = 8;

    /// <summary>Gets the renderer.</summary>
    public static TimbreLineChart Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(LineChart control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var room = new LayoutConstraints(context.Constraints.MaxWidth, double.PositiveInfinity);
        if (control.Header is { } header)
        {
            context.Measure(header, room);
        }

        context.Measure(control.KeysPart, room);
        context.Measure(control.ResetPart, room);
        context.Measure(control.PlotPart, room);
        context.Measure(control.TablePart, room);
        context.Measure(control.CursorPart, room);
        return new SizeHints(context.RoundUp(new SizeF64(560, 280))) { Min = new SizeF64(120, 100), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(LineChart control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, room) = (context.Bounds, new LayoutConstraints(context.Bounds.Width, double.PositiveInfinity));
        var keys = context.Measure(control.KeysPart, room).Natural;
        var hasRow = !control.KeysPart.IsCollapsed && !control.HasNamesAtEnds(bounds.Size);
        var reset = context.Measure(control.ResetPart, room).Natural;
        var (top, height) = (0d, 0d);
        if (control.Header is { IsCollapsed: false } header)
        {
            height = context.Measure(header, room).Natural.Height;
            context.Arrange(header, new RectF64(0, 0, bounds.Right, height), HorizontalAlignment.Start, VerticalAlignment.Center);
            top = height + Gap;
        }

        if (hasRow)
        {
            context.Arrange(control.KeysPart, RectF64.FromSize(0, top, bounds.Width, keys.Height));
            height = top == 0 ? keys.Height : height;
            top += keys.Height + Gap;
        }

        // The button lies in the first row, at its end, so nothing moves when it comes.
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
    /// <remarks>The ring is around the lines, without the axes, and around all of the chart when there is no room for them.</remarks>
    protected override void DrawFocus(LineChart control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double least = 24;
        _ = control.FrameVersion;
        var place = control.ShowsTable ? control.PlaceOfTable : control.Frame.Plot;
        context.FocusRing(place.Width >= least && place.Height >= least && place.Bottom <= context.Bounds.Bottom + 1 ? place : context.Bounds, context.Theme.Sizes.CapRadius);
    }
}
