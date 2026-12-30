// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>A corner of a curve.</summary>
/// <param name="Time">The time in seconds, from a moment that the caller has chosen.</param>
/// <param name="Value">The value.</param>
/// <param name="IsStart">Whether nothing goes from the corner before to this one.</param>
internal readonly record struct CurveCorner(double Time, double Value, bool IsStart);

/// <summary>Makes a curve from the values of a <see cref="LiveHistory"/>.</summary>
internal static class HistoryCurve
{
    // A value that is a little late is still in time.
    private const double Slack = 1.25;

    /// <summary>Gets how long after its time a part of the curve is sure: no value that comes later changes it.</summary>
    public static TimeSpan GetDelay(LiveHistory history) => Slack * history.Interval;

    /// <summary>Gets how many corners there are at most.</summary>
    /// <param name="points">The number of values.</param>
    public static int GetMaxCount(int points) => (2 * points) + 1;

    /// <summary>
    /// Connects the values. After a pause, the curve stays at the last value until shortly before the next one. After four intervals without a value there is a gap.
    /// </summary>
    /// <param name="history">Whose values they are.</param>
    /// <param name="points">The values, the oldest one first.</param>
    /// <param name="origin">The moment from which the time of the corners counts.</param>
    /// <param name="holdsLast">Whether the curve goes on at the last value, as long as it counts.</param>
    /// <param name="corners">Gets the corners.</param>
    /// <returns>The number of corners.</returns>
    public static int Create(LiveHistory history, ReadOnlySpan<HistoryPoint> points, TimeSpan origin, bool holdsLast, Span<CurveCorner> corners)
    {
        var (slack, patience) = (GetDelay(history), history.Patience);
        var (count, hasLast, last) = (0, false, default(HistoryPoint));
        foreach (ref readonly var point in points)
        {
            var isStart = !hasLast;
            if (hasLast && double.IsNaN(point.Value))
            {
                Hold(point.Time, corners);
            }
            else if (hasLast && point.Time - last.Time > slack)
            {
                isStart = point.Time - slack - last.Time > patience;
                Hold(point.Time - slack, corners);
            }

            if (!double.IsNaN(point.Value))
            {
                corners[count++] = new CurveCorner((point.Time - origin).TotalSeconds, point.Value, isStart);
            }

            (last, hasLast) = (point, !double.IsNaN(point.Value));
        }

        if (hasLast && holdsLast)
        {
            Hold(TimeSpan.MaxValue, corners);
        }

        return count;

        void Hold(TimeSpan until, Span<CurveCorner> corners)
        {
            var end = last.Time + patience;
            corners[count++] = new CurveCorner(((until < end ? until : end) - origin).TotalSeconds, last.Value, false);
        }
    }
}
