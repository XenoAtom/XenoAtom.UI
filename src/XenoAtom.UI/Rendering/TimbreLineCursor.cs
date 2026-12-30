// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the moment that somebody looks at in a <see cref="LineChart"/>: a line across it, the sign of each series on its line, and a plate with the values.</summary>
public class TimbreLineCursor : ControlRenderer<LineCursor>
{
    private const double Sign = 9;
    private const double Ring = 2;
    private const double Gap = 12;

    /// <summary>Gets the renderer.</summary>
    public static TimbreLineCursor Default { get; } = new();

    /// <inheritdoc/>
    public override void Render(LineCursor control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var chart = control.Chart;
        _ = chart.FrameVersion;
        var frame = chart.Frame;
        if (chart.Choice is { } choice)
        {
            DrawChoice(control, context, new RectF64(frame.GetX(choice.From), frame.Plot.Top, frame.GetX(choice.To), frame.Plot.Bottom));
        }

        if (chart.CurrentX is not { } x || !frame.HasPoints || !chart.IsEffectivelyEnabled)
        {
            return;
        }

        var place = frame.GetX(x);
        if (!(place >= frame.Plot.Left - 1 && place <= frame.Plot.Right + 1))
        {
            return;
        }

        DrawLine(control, context, new RectF64(Math.Round(place) - .5, frame.Plot.Top, Math.Round(place) + .5, frame.Plot.Bottom));
        for (var i = 0; i < chart.Series.Count; i++)
        {
            if (chart.FindPoint(i, x, out var point) >= 0 && !double.IsNaN(point.Y))
            {
                var at = new PointF64(frame.GetX(point.X), frame.GetY(point.Y));
                if (at.Y >= frame.Plot.Top - 1 && at.Y <= frame.Plot.Bottom + 1 && at.X >= frame.Plot.Left - 1 && at.X <= frame.Plot.Right + 1)
                {
                    var size = i == chart.CurrentSeries ? Sign + 3 : Sign;
                    ChartSign.DrawRing(context, chart.Series[i], at, size, Ring, ThemeColor.Plate);
                    ChartSign.Draw(context, chart.Series[i], at, size, chart.Series[i].ShownColor);
                }
            }
        }

        DrawValues(control, context, x, place);
    }

    /// <summary>Draws the line at the moment.</summary>
    /// <param name="control">What follows the pointer.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line.</param>
    protected virtual void DrawLine(LineCursor control, DrawContext context, RectF64 place) => context.Fill(place, ThemeColor.LineStrong);

    /// <summary>Draws the part over which somebody drags to see only it.</summary>
    /// <param name="control">What follows the pointer.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the part.</param>
    protected virtual void DrawChoice(LineCursor control, DrawContext context, RectF64 place)
    {
        context.Recorder.FillRect(place, context.GetColor(ThemeColor.Accent).WithAlpha(.16), context.Transform);
        context.Fill(new RectF64(place.Left, place.Top, place.Left + 1, place.Bottom), ThemeColor.Accent);
        context.Fill(new RectF64(place.Right - 1, place.Top, place.Right, place.Bottom), ThemeColor.Accent);
    }

    /// <summary>Draws the plate behind the values.</summary>
    /// <param name="control">What follows the pointer.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the plate.</param>
    protected virtual void DrawFace(LineCursor control, DrawContext context, RectF64 place) => ChartParts.DrawPlate(context, place);

    private void DrawValues(LineCursor control, DrawContext context, double x, double line)
    {
        var chart = control.Chart;
        var size = ChartPlate.Write(chart, control.Texts, x, chart.CurrentSeries, chart.Frame.Plot.Width / 2);
        var place = FindPlace(chart, context.Bounds, size, line);
        DrawFace(control, context, place);
        ChartPlate.Draw(context, chart, control.Texts, x, place);
    }

    /// <summary>Finds a place for the values beside the moment: at the side with more room, and away from the lines and from the texts of limits when there is such a place.</summary>
    private static RectF64 FindPlace(LineChart chart, RectF64 bounds, SizeF64 size, double line)
    {
        var plot = chart.Frame.Plot;
        var (top, bottom) = (plot.Top + 6, plot.Bottom - 6 - size.Height);
        var isRight = plot.Right - line >= line - plot.Left;
        var (best, least) = (default(RectF64), double.PositiveInfinity);
        for (var i = 0; i < 6; i++)
        {
            var left = (i < 3) == isRight ? line + Gap : line - Gap - size.Width;
            if (left < plot.Left - Ring || left + size.Width > plot.Right + Gap)
            {
                continue;
            }

            var place = RectF64.FromSize(Math.Round(left), Math.Round(Math.Max(0, (i % 3) switch { 0 => top, 1 => bottom, _ => (top + bottom) / 2 })), size.Width, size.Height);
            var covered = GetCovered(chart, place);

            // One that is only a little better would let the values jump while the pointer moves.
            if (covered < (least * .8) - 1)
            {
                (best, least) = (place, covered);
            }

            if (least == 0)
            {
                break;
            }
        }

        if (double.IsPositiveInfinity(least))
        {
            // There is no room beside it, so it lies above it.
            var left = Math.Clamp(Math.Round(line + (isRight ? Gap : -Gap - size.Width)), 0, Math.Max(0, bounds.Right - size.Width));
            best = RectF64.FromSize(left, Math.Round(Math.Clamp(top, 0, Math.Max(0, bounds.Bottom - size.Height))), size.Width, size.Height);
        }

        return best;
    }

    /// <summary>Gets how much of the lines and of the texts of limits is behind a place.</summary>
    private static double GetCovered(LineChart chart, RectF64 place)
    {
        const int slices = 8;
        const double around = 4;
        var (frame, covered, width) = (chart.Frame, 0d, place.Width / slices);
        foreach (var limit in frame.Limits)
        {
            var text = chart.Texts[limit.Text];
            var box = RectF64.FromSize(limit.Left, limit.Top, text.Width, text.Height);
            covered += 4 * Math.Max(0, Math.Min(place.Right, box.Right) - Math.Max(place.Left, box.Left)) * Math.Max(0, Math.Min(place.Bottom, box.Bottom) - Math.Max(place.Top, box.Top));
        }

        for (var i = 0; i < chart.Series.Count; i++)
        {
            var (span, data) = (frame.GetSpan(i), chart.Series[i].Data);
            for (var slice = 0; slice < slices && span.Count > 0; slice++)
            {
                var left = place.Left + (slice * width);
                var first = data.Find(span, frame.GetPoint(left));
                var end = data.Find(new ChartSpan(first, span.End), frame.GetPoint(left + width));
                var values = data.GetValues(new ChartSpan(Math.Max(span.First, first - 1), Math.Min(span.End, end + 1)));
                if (!values.IsEmpty)
                {
                    covered += width * Math.Max(0, Math.Min(place.Bottom, frame.GetY(values.Minimum) + around) - Math.Max(place.Top, frame.GetY(values.Maximum) - around));
                }
            }
        }

        return covered;
    }
}
