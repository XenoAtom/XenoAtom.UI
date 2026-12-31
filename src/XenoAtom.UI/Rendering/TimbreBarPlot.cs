// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the bars of a <see cref="BarChart"/> thin, with a round end only where the value is, their names, and their values or a quiet grid.</summary>
public class TimbreBarPlot : ControlRenderer<BarPlot>
{
    private const double Radius = 4;
    private const double ScrollBar = 3;

    /// <summary>Gets the renderer.</summary>
    public static TimbreBarPlot Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(BarPlot control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var chart = control.Chart;
        _ = chart.FrameVersion;
        var frame = chart.Frame;
        DrawGrid(control, context, frame.Plot);
        if (frame.Count == 0)
        {
            var (texts, index) = (chart.Texts, chart.Texts.Count);
            texts.Add(chart, UIStrings.Of(chart).NoData, TextKind.BodySmall);
            var text = texts[index];
            texts.Draw(context, index, frame.Plot.Center.X - (text.Width / 2), frame.Plot.Center.Y - (text.Height / 2), ThemeColor.InkFaint);
            texts.Count = index;
        }

        if (frame.CanScroll)
        {
            // Items that are seen in part end with the plot.
            using (context.Clipping(chart.IsHorizontal ? new RectF64(0, frame.Plot.Top, context.Bounds.Right, frame.Plot.Bottom) : new RectF64(frame.Plot.Left, 0, frame.Plot.Right, context.Bounds.Bottom)))
            {
                DrawItems(control, context);
            }

            DrawScrollBar(control, context);
        }
        else
        {
            DrawItems(control, context);
        }

        DrawLimits(control, context, frame.Plot);
    }

    /// <summary>Draws the grid with the labels of the axis, and the line at which the bars begin.</summary>
    /// <param name="control">The bars.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="plot">Where the bars are.</param>
    protected virtual void DrawGrid(BarPlot control, DrawContext context, RectF64 plot)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (chart, pixel) = (control.Chart, 1 / control.SystemWindow!.Scale);
        var (frame, texts, color) = (chart.Frame, chart.Texts, chart.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
        if (frame.Unit.Text >= 0)
        {
            texts.Draw(context, frame.Unit.Text, frame.Unit.Left, frame.Unit.Top, color);
        }

        foreach (var mark in frame.Marks)
        {
            if (mark.Value != 0)
            {
                context.Fill(GetLine(chart, plot, mark.Place, pixel), ThemeColor.Line);
            }

            texts.Draw(context, mark.Text, mark.Left, mark.Top, color);
        }

        context.Fill(GetLine(chart, plot, frame.GetPlace(0), pixel), ThemeColor.LineStrong);
    }

    /// <summary>Draws a bar.</summary>
    /// <param name="control">The bars.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="series">The series.</param>
    /// <param name="bar">Its shape: round where its value is.</param>
    protected virtual void DrawBar(BarPlot control, DrawContext context, ChartSeries series, RoundedRectF64 bar)
    {
        ArgumentNullException.ThrowIfNull(series);
        BarShape.Draw(context, bar, GetColor(control, series), BarShape.GetPattern(context, series));
    }

    /// <summary>Gets the color of a bar.</summary>
    /// <param name="control">The bars.</param>
    /// <param name="series">The series.</param>
    /// <returns>The color.</returns>
    protected static ThemeColor GetColor(BarPlot control, ChartSeries series)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(series);
        return control.IsEffectivelyEnabled ? series.ShownColor : ThemeColor.InkOff;
    }

    private static RectF64 GetLine(BarChart chart, RectF64 plot, double place, double width)
        => chart.IsHorizontal ? new RectF64(place, plot.Top, place + width, plot.Bottom) : new RectF64(plot.Left, place, plot.Right, place + width);

    private void DrawItems(BarPlot control, DrawContext context)
    {
        var (chart, frame, texts) = (control.Chart, control.Chart.Frame, control.Chart.Texts);
        for (var i = frame.First; i < frame.End; i++)
        {
            for (var j = 0; j < chart.SeriesCount; j++)
            {
                if (frame.TryGetBar(i, j, out var bar))
                {
                    var length = chart.IsHorizontal ? bar.Place.Width : bar.Place.Height;
                    var radius = bar.IsLast ? Math.Min(Radius, Math.Min(length, (chart.IsHorizontal ? bar.Place.Height : bar.Place.Width) / 2)) : 0;
                    DrawBar(control, context, chart.GetSeries(j), new RoundedRectF64(
                        bar.Place,
                        bar.End is BarSide.Left or BarSide.Top ? radius : 0,
                        bar.End is BarSide.Right or BarSide.Top ? radius : 0,
                        bar.End is BarSide.Right or BarSide.Bottom ? radius : 0,
                        bar.End is BarSide.Left or BarSide.Bottom ? radius : 0));
                }
            }
        }

        var isEnabled = chart.IsEffectivelyEnabled;
        foreach (var name in frame.Names)
        {
            texts.Draw(context, name.Text, name.Left, name.Top, isEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }

        foreach (var label in frame.Labels)
        {
            texts.Draw(context, label.Text, label.Left, label.Top, isEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        }
    }

    /// <summary>Draws the lines at values that matter, with dashes and their texts.</summary>
    private static void DrawLimits(BarPlot control, DrawContext context, RectF64 plot)
    {
        var (chart, texts, seen) = (control.Chart, control.Chart.Texts, 0);
        foreach (var mark in chart.Frame.Limits)
        {
            // The marks are those of the limits that are seen, in the same order.
            while (!chart.Limits[seen].Value.Equals(mark.Value))
            {
                seen++;
            }

            ChartParts.DrawLimit(context, plot, mark.Place, chart.IsHorizontal, chart.IsEffectivelyEnabled ? chart.Limits[seen].Color : ThemeColor.InkOff);
            seen++;
            texts.Draw(context, mark.Text, mark.Left, mark.Top, chart.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }
    }

    /// <summary>Draws at the edge which part of the items is seen.</summary>
    private static void DrawScrollBar(BarPlot control, DrawContext context)
    {
        var (chart, frame) = (control.Chart, control.Chart.Frame);
        var room = chart.IsHorizontal ? frame.Plot.Height : frame.Plot.Width;
        var length = Math.Max(Math.Min(24, room), frame.Seen / frame.Count * room);
        var place = frame.Scroll / frame.MaxScroll * (room - length);
        var bar = chart.IsHorizontal
            ? RectF64.FromSize(chart.IsRightToLeft ? 0 : context.Bounds.Right - ScrollBar, frame.Plot.Top + place, ScrollBar, length)
            : RectF64.FromSize(chart.IsRightToLeft ? frame.Plot.Right - place - length : frame.Plot.Left + place, context.Bounds.Bottom - ScrollBar, length, ScrollBar);
        context.Fill(bar, ScrollBar / 2, ThemeColor.LineStrong);
    }
}
