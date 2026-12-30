// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>What stands above each chart: a header, and the names of the series in rows.</summary>
internal static class ChartParts
{
    private const double Gap = 8;

    /// <summary>Measures the parts that all charts have.</summary>
    /// <returns>The height of what stands above the chart.</returns>
    public static double Measure(Chart chart, MeasureContext context)
    {
        var (room, height) = (new LayoutConstraints(context.Constraints.MaxWidth, double.PositiveInfinity), 0d);
        if (chart.Header is { } header && context.Measure(header, room).Natural is var above && !header.IsCollapsed)
        {
            height += above.Height + Gap;
        }

        var keys = context.Measure(chart.KeysPart, room).Natural;
        context.Measure(chart.TablePart, room);
        return height + (chart.KeysPart.IsCollapsed ? 0 : keys.Height + Gap);
    }

    /// <summary>Gives the header and the names their places.</summary>
    /// <param name="chart">The chart.</param>
    /// <param name="context">What it arranges with.</param>
    /// <param name="hasKeys">Whether the names stand here, when they are there at all.</param>
    /// <returns>Where the chart begins, and the height of the first row.</returns>
    public static (double Top, double FirstRow) Arrange(Chart chart, ArrangeContext context, bool hasKeys)
    {
        var (bounds, room, top, first) = (context.Bounds, new LayoutConstraints(context.Bounds.Width, double.PositiveInfinity), 0d, 0d);
        if (chart.Header is { IsCollapsed: false } header)
        {
            first = context.Measure(header, room).Natural.Height;
            context.Arrange(header, new RectF64(0, 0, bounds.Right, first), HorizontalAlignment.Start, VerticalAlignment.Center);
            top = first + Gap;
        }

        if (hasKeys && !chart.KeysPart.IsCollapsed)
        {
            var height = context.Measure(chart.KeysPart, room).Natural.Height;
            context.Arrange(chart.KeysPart, RectF64.FromSize(0, top, bounds.Width, height));
            first = top == 0 ? height : first;
            top += height + Gap;
        }

        return (top, first);
    }

    /// <summary>Draws the ring of the keyboard around the plot or the table, and around the whole chart when there is no room for them.</summary>
    public static void DrawFocus(Chart chart, DrawContext context, RectF64 plot)
    {
        const double least = 24;
        _ = chart.FrameVersion;
        var place = chart.ShowsTable ? chart.PlaceOfTable : plot;
        context.FocusRing(place.Width >= least && place.Height >= least && place.Bottom <= context.Bounds.Bottom + 1 ? place : context.Bounds, context.Theme.Sizes.CapRadius);
    }

    /// <summary>Draws a line at a value that matters, with dashes.</summary>
    /// <param name="context">What it draws with.</param>
    /// <param name="plot">The room that it crosses.</param>
    /// <param name="place">Its left or its upper side.</param>
    /// <param name="isVertical">Whether it goes from above to below.</param>
    /// <param name="color">Its color.</param>
    public static void DrawLimit(DrawContext context, RectF64 plot, double place, bool isVertical, ThemeColor color)
    {
        const double dash = 6;
        const double gap = 4;
        const double width = 1.5;
        var (paint, end) = (context.GetColor(color), isVertical ? plot.Bottom : plot.Right);
        for (var at = isVertical ? plot.Top : plot.Left; at < end; at += dash + gap)
        {
            var to = Math.Min(end, at + dash);
            context.Recorder.FillRect(isVertical ? new RectF64(place, at, place + width, to) : new RectF64(at, place, to, place + width), paint, context.Transform);
        }
    }

    /// <summary>Draws the plate behind the values at the pointer.</summary>
    public static void DrawPlate(DrawContext context, RectF64 place)
    {
        var radius = context.Theme.Sizes.ControlRadius;
        context.Shadow(place, radius, context.Theme.FloatShadow);
        context.Surface(place, radius, ThemeColor.Float, Relief.Float);
    }
}
