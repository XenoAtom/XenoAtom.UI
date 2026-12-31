// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the values of a <see cref="Chart"/> as rows, with the names of the series and their signs above them.</summary>
public class TimbreChartTable : ControlRenderer<ChartTable>
{
    private const double Sign = 8;
    private const double SignRoom = 14;
    private const double Side = 10;
    private const double ColumnGap = 16;
    private const double Bar = 3;

    /// <summary>Gets the renderer.</summary>
    public static TimbreChartTable Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ChartTable control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        foreach (var child in control.Children)
        {
            context.Measure(child, context.Constraints);
        }

        var row = context.Sizes.Row;
        return new SizeHints(context.RoundUp(new SizeF64(480, 9 * row))) { Min = new SizeF64(120, 3 * row), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <inheritdoc/>
    public override void Arrange(ChartTable control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeRows(context, context.Round(context.Sizes.Row), context.Round(context.Sizes.Row));
    }

    /// <inheritdoc/>
    public override void Render(ChartTable control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        _ = control.RowsVersion;
        var (chart, texts, bounds) = (control.Chart, control.Texts, context.Bounds);
        var rows = control.Rows;
        texts.Count = 0;

        // The width of the names says where the values begin, so they come first.
        Span<char> text = stackalloc char[ChartAxis.MaxLength];
        var distance = 0d;
        for (var i = 1; i < rows.Length; i++)
        {
            distance = distance == 0 ? rows[i] - rows[i - 1] : Math.Min(distance, rows[i] - rows[i - 1]);
        }

        var (start, isEnabled) = (0d, chart.IsEffectivelyEnabled);
        foreach (var row in rows)
        {
            start = Math.Max(start, texts[texts.Add(control, chart.GetRowName(row, distance, text), TextKind.BodySmall, bounds.Width * .4)].Width);
        }

        var shown = 0;
        for (var i = 0; i < chart.SeriesCount; i++)
        {
            shown += chart.GetSeries(i).IsShown ? 1 : 0;
        }

        start += Side + ColumnGap;
        var width = Math.Max(1, (bounds.Width - start - Side) / Math.Max(1, shown));
        for (var i = 0; i < rows.Length; i++)
        {
            var place = RectF64.FromSize(0, control.Children[i].Position.Y, bounds.Width, control.Children[i].Size.Height);
            DrawRow(control, context, place, chart.CurrentRow == rows[i]);
            Write(control, context, i, (0, start - ColumnGap), place, isEnd: false, isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }

        var (column, top) = (0, rows.Length > 0 ? control.Children[0].Position.Y : context.Theme.Sizes.Row);
        for (var i = 0; i < chart.SeriesCount; i++)
        {
            var series = chart.GetSeries(i);
            if (!series.IsShown)
            {
                continue;
            }

            var (left, right) = (start + (column * width), start + (++column * width));
            var name = texts.Add(control, series.Name, TextKind.BodySmall, Math.Max(1, width - SignRoom - ColumnGap));
            Write(control, context, name, (left, right), new RectF64(0, 0, bounds.Width, top), isEnd: true, isEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
            var sign = right - texts[name].Width - SignRoom + (Sign / 2);
            ChartSign.Draw(context, series, new PointF64(control.IsRightToLeft ? bounds.Width - sign : sign, top / 2), Sign, isEnabled ? series.ShownColor : ThemeColor.InkOff);
            for (var j = 0; j < rows.Length; j++)
            {
                if (chart.TryGetValue(i, rows[j], out var value))
                {
                    var cell = texts.Add(control, text[..chart.WriteValue(value, text)], TextKind.Numeric, Math.Max(1, width - 4));
                    Write(control, context, cell, (left, right), RectF64.FromSize(0, control.Children[j].Position.Y, bounds.Width, control.Children[j].Size.Height), isEnd: true, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
                }
            }
        }

        context.Fill(new RectF64(0, top - 1, bounds.Width, top), ThemeColor.LineStrong);
        DrawBar(control, context, top);
        if (rows.Length == 0)
        {
            var none = texts.Add(control, UIStrings.Of(control).NoData, TextKind.BodySmall);
            texts.Draw(context, none, (bounds.Width - texts[none].Width) / 2, top + 8, ThemeColor.InkFaint);
        }
    }

    /// <summary>Draws what is behind a row.</summary>
    /// <param name="control">The table.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the row.</param>
    /// <param name="isCurrent">Whether somebody has gone to this row.</param>
    protected virtual void DrawRow(ChartTable control, DrawContext context, RectF64 place, bool isCurrent)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (isCurrent)
        {
            var isFocused = control.Chart.IsFocused;
            context.Surface(place, context.Theme.Sizes.ControlRadius, isFocused ? ThemeColor.AccentSoft : ThemeColor.Choice, isFocused ? Relief.Selection : Relief.Choice);
        }
        else
        {
            context.Fill(new RectF64(place.Left, place.Bottom - (1 / control.SystemWindow!.Scale), place.Right, place.Bottom), ThemeColor.Line);
        }
    }

    /// <summary>Draws a cell. From right to left the columns begin at the right.</summary>
    private static void Write(ChartTable control, DrawContext context, int index, (double Left, double Right) column, RectF64 row, bool isEnd, ThemeColor color)
    {
        var text = control.Texts[index];
        var place = isEnd ? column.Right - text.Width : column.Left + Side;
        control.Texts.Draw(context, index, control.IsRightToLeft ? context.Bounds.Width - place - text.Width : place, row.Center.Y - (text.Height / 2), color);
    }

    /// <summary>Draws at the side which part of all rows is seen.</summary>
    private static void DrawBar(ChartTable control, DrawContext context, double top)
    {
        var (from, to) = control.Chart.RowRange;
        var rows = control.Rows;
        if (rows.Length < 2 || !(rows[^1] - rows[0] < to - from))
        {
            return;
        }

        var (seen, room) = (rows[^1] - rows[0], context.Bounds.Height - top);
        var height = Math.Max(Math.Min(24, room), seen / (to - from) * room);
        var place = top + ((rows[0] - from) / (to - from - seen) * (room - height));
        context.Fill(RectF64.FromSize(control.IsRightToLeft ? 0 : context.Bounds.Width - Bar, place, Bar, height), Bar / 2, ThemeColor.LineStrong);
    }
}
