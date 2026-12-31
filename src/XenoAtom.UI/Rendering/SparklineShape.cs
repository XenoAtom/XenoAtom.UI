// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Rendering;

/// <summary>The curve of a sparkline, the same in each skin.</summary>
internal static class SparklineShape
{
    private static readonly SizeF64 s_size = new(76, 16);

    public static SizeHints Measure(MeasureContext context) => new(context.RoundUp(s_size)) { Min = new SizeF64(24, 8), ShrinkX = 1 };

    /// <summary>Gets the values at the bottom and at the top. Those that the app has not given come from the curve.</summary>
    public static (double Minimum, double Maximum) GetRange(Sparkline control, ReadOnlySpan<HistoryPoint> points)
    {
        var (minimum, maximum) = (control.Minimum, control.Maximum);
        if (!double.IsNaN(minimum) && !double.IsNaN(maximum))
        {
            return (minimum, maximum);
        }

        var (least, most) = (double.PositiveInfinity, double.NegativeInfinity);
        foreach (ref readonly var point in points)
        {
            if (!double.IsNaN(point.Value))
            {
                (least, most) = (Math.Min(least, point.Value), Math.Max(most, point.Value));
            }
        }

        return (double.IsNaN(minimum) ? least : minimum, double.IsNaN(maximum) ? most : maximum);
    }

    /// <summary>Makes the curve, with the last value at the right end. The time goes to the right in each language, as in a table of numbers.</summary>
    /// <param name="control">The sparkline.</param>
    /// <param name="place">Where the curve goes.</param>
    /// <param name="column">The width of a pixel. Of many values in one, only the smallest and the largest are drawn.</param>
    /// <param name="path">Gets the curve.</param>
    /// <returns>Whether there is one.</returns>
    public static bool TryCreate(Sparkline control, RectF64 place, double column, PathBuilder path)
    {
        path.Clear();
        if (control.History is not { } history || !(place.Width > 0))
        {
            return false;
        }

        history.UseClock(control.SystemWindow!.Application!.TimeProvider);
        using var points = new PooledBuffer<HistoryPoint>(history.Capacity);
        var values = points.Span[..history.CopyTo(points.Span)];
        if (values.IsEmpty)
        {
            return false;
        }

        var last = values[^1].Time;
        using var corners = new PooledBuffer<CurveCorner>(HistoryCurve.GetMaxCount(values.Length));
        var curve = corners.Span[..HistoryCurve.Create(history, values, last, holdsLast: false, corners.Span)];
        var (minimum, maximum) = GetRange(control, values);
        var speed = place.Width / history.Span.TotalSeconds;
        var writer = new CurveWriter(path, column, double.NaN);
        var begin = -history.Span.TotalSeconds;
        for (var i = 0; i < curve.Length; i++)
        {
            var corner = curve[i];
            if (corner.Time < begin)
            {
                // What is older than the place is wide is not seen, and the line that comes in begins at the edge.
                if (i + 1 == curve.Length || curve[i + 1].IsStart || curve[i + 1].Time < begin)
                {
                    continue;
                }

                var next = curve[i + 1];
                corner = new CurveCorner(begin, corner.Value + ((next.Value - corner.Value) * (begin - corner.Time) / (next.Time - corner.Time)), IsStart: true);
            }

            // A value that never changes is in the middle.
            var fraction = maximum > minimum ? RangeMath.GetFraction(corner.Value, minimum, maximum) : .5;
            writer.Add(new PointF64(place.Right + (corner.Time * speed), place.Bottom - (fraction * place.Height)), corner.IsStart);
        }

        writer.End();
        return !path.IsEmpty;
    }
}
