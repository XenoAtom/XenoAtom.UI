// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the lines of a <see cref="LineChart"/> on a quiet grid, with a light ground below those that are filled, and the sign of each at its end.</summary>
public class TimbreLinePlot : ControlRenderer<LinePlot>
{
    private const double Line = 2;
    private const double Sign = 8;
    private const double Ring = 2;

    // The way between two signs on a line in a high contrast.
    private const double SignStep = 72;

    /// <summary>Gets the renderer.</summary>
    public static TimbreLinePlot Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(LinePlot control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var chart = control.Chart;
        _ = chart.FrameVersion;
        var frame = chart.Frame;
        DrawGrid(control, context, frame.Plot);
        if (!frame.HasPoints)
        {
            var (texts, index) = (chart.Texts, chart.Texts.Count);
            texts.Add(chart, UIStrings.Of(chart).NoData, TextKind.BodySmall);
            var text = texts[index];
            texts.Draw(context, index, frame.Plot.Center.X - (text.Width / 2), frame.Plot.Center.Y - (text.Height / 2), ThemeColor.InkFaint);
            texts.Count = index;
        }

        var shapes = Keep(control, static () => new LineShapes());
        var ground = frame.GetY(Math.Clamp(0, frame.Values.From, frame.Values.To));
        using (context.Clipping(new RectF64(frame.Plot.Left, frame.Plot.Top - Line, frame.Plot.Right + Line, frame.Plot.Bottom + Line)))
        {
            for (var i = 0; i < chart.Series.Count; i++)
            {
                if (chart.Series[i].IsFilled && frame.GetSpan(i).Count > 0)
                {
                    DrawGround(control, context, chart.Series[i], shapes[i].Write(chart, i, ground), frame.Plot);
                }
            }

            for (var i = 0; i < chart.Series.Count; i++)
            {
                if (frame.GetSpan(i).Count > 0)
                {
                    DrawLine(control, context, chart.Series[i], shapes[i].Write(chart, i, double.NaN));
                }
            }
        }

        for (var i = 0; i < chart.Series.Count; i++)
        {
            DrawSigns(control, context, i);
        }

        DrawLimits(control, context, frame.Plot);
    }

    /// <summary>Draws the grid with the labels of both axes.</summary>
    /// <param name="control">The lines.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="plot">Where the lines are.</param>
    protected virtual void DrawGrid(LinePlot control, DrawContext context, RectF64 plot)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (chart, pixel) = (control.Chart, 1 / control.Window!.Scale);
        var (frame, texts, color) = (chart.Frame, chart.Texts, chart.IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff);
        if (frame.Unit >= 0)
        {
            texts.Draw(context, frame.Unit, 0, plot.Top - (1.5 * texts[frame.Unit].Height), color);
        }

        foreach (var mark in frame.ValueMarks)
        {
            context.Fill(new RectF64(plot.Left, mark.Place, plot.Right, mark.Place + pixel), mark.Value == 0 ? ThemeColor.LineStrong : ThemeColor.Line);
            texts.Draw(context, mark.Text, mark.Left, mark.Top, color);
        }

        foreach (var mark in frame.Marks)
        {
            texts.Draw(context, mark.Text, mark.Left, mark.Top, color);
        }
    }

    /// <summary>Draws a line.</summary>
    /// <param name="control">The lines.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="series">The series.</param>
    /// <param name="path">The line. It belongs to the chart and is another one later.</param>
    protected virtual void DrawLine(LinePlot control, DrawContext context, LineSeries series, PathBuilder path)
    {
        ArgumentNullException.ThrowIfNull(series);
        context.Recorder.Stroke(path, new Stroke(Line) { Cap = LineCap.Round, Join = LineJoin.Round }, context.GetColor(GetColor(control, series)), context.Transform);
    }

    /// <summary>Draws the area between a line that is filled and zero.</summary>
    /// <param name="control">The lines.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="series">The series.</param>
    /// <param name="path">The area. It belongs to the chart and is another one later.</param>
    /// <param name="plot">Where the lines are.</param>
    protected virtual void DrawGround(LinePlot control, DrawContext context, LineSeries series, PathBuilder path, RectF64 plot)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(series);
        var grounds = Keep(control, static () => new LineShapes());
        context.Recorder.Fill(path, grounds[control.Chart.Series.IndexOf(series)].GetGround(context.GetColor(GetColor(control, series)), GetGroundOpacity(control, context), plot.Top, plot.Bottom), context.Transform);
    }

    /// <summary>
    /// Gets how much of its color a line has right below it. Light adds up, so on a dark plate a little of a color is as much to see as a lot of it on a light one. With other lines the
    /// area must not look as if it belonged to them.
    /// </summary>
    private static double GetGroundOpacity(LinePlot control, DrawContext context)
    {
        var shown = 0;
        for (var i = 0; i < control.Chart.Series.Count; i++)
        {
            shown += control.Chart.Series[i].IsShown ? 1 : 0;
        }

        return (context.Theme.Mode == ThemeMode.Light ? .28 : .09) * (shown > 1 ? .6 : 1);
    }

    /// <summary>Draws the sign at the end of a line when its name with the same sign does not stand there, and in a high contrast some along it.</summary>
    private static void DrawSigns(LinePlot control, DrawContext context, int index)
    {
        var (chart, frame) = (control.Chart, control.Chart.Frame);
        var (series, color) = (chart.Series[index], GetColor(control, chart.Series[index]));
        if (frame.GetSpan(index).Count == 0)
        {
            return;
        }

        var visible = frame.GetVisible(index, hasNeighbors: false);
        Span<ChartPoint> point = stackalloc ChartPoint[1];
        if (frame.Ends.Length == 0 && visible.Count > 0 && series.Data.Read(new ChartSpan(visible.End - 1, visible.End), point) > 0)
        {
            DrawSign(context, series, point[0], color);
        }

        if (context.Theme.Mode == ThemeMode.HighContrast)
        {
            for (var x = frame.Plot.Left + (SignStep * (.5 + (.15 * index))); x < frame.Plot.Right - (SignStep / 4); x += SignStep)
            {
                if (chart.FindPoint(index, frame.GetPoint(x), out var near) >= 0 && Math.Abs(frame.GetX(near.X) - x) < SignStep / 2)
                {
                    DrawSign(context, series, near, color);
                }
            }
        }
    }

    private static void DrawSign(DrawContext context, LineSeries series, ChartPoint point, ThemeColor color)
    {
        var frame = ((LineChart)series.Chart!).Frame;
        var place = new PointF64(frame.GetX(point.X), frame.GetY(point.Y));
        if (!double.IsNaN(point.Y) && place.Y >= frame.Plot.Top - 1 && place.Y <= frame.Plot.Bottom + 1 && place.X >= frame.Plot.Left)
        {
            ChartSign.DrawRing(context, series, place, Sign, Ring, ThemeColor.Plate);
            ChartSign.Draw(context, series, place, Sign, color);
        }
    }

    /// <summary>Draws the lines at values that matter, with dashes and their text above them.</summary>
    private static void DrawLimits(LinePlot control, DrawContext context, RectF64 plot)
    {
        const double dash = 6;
        const double gap = 4;
        var (chart, texts) = (control.Chart, control.Chart.Texts);
        var seen = 0;
        foreach (var mark in chart.Frame.Limits)
        {
            // The marks are those of the limits that are seen, in the same order.
            while (!chart.Limits[seen].Value.Equals(mark.Value))
            {
                seen++;
            }

            var color = context.GetColor(chart.IsEffectivelyEnabled ? chart.Limits[seen++].Color : ThemeColor.InkOff);
            for (var x = plot.Left; x < plot.Right; x += dash + gap)
            {
                context.Recorder.FillRect(new RectF64(x, mark.Place, Math.Min(plot.Right, x + dash), mark.Place + 1.5), color, context.Transform);
            }

            texts.Draw(context, mark.Text, mark.Left, mark.Top, chart.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);
        }
    }

    /// <summary>Gets the color of a line.</summary>
    /// <param name="control">The lines.</param>
    /// <param name="series">The series.</param>
    /// <returns>The color.</returns>
    protected static ThemeColor GetColor(LinePlot control, LineSeries series)
    {
        ArgumentNullException.ThrowIfNull(control);
        ArgumentNullException.ThrowIfNull(series);
        return control.IsEffectivelyEnabled ? series.ShownColor : ThemeColor.InkOff;
    }
}
