// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Scenes;

/// <summary>Where a group is that passes through places, each at its moment on the clock of the application.</summary>
internal static class SceneWay
{
    // What moves by less than this, in pixels, looks the same.
    private const double LeastStep = .125;

    // What needs longer for a step waits for it. A faster one goes with each refresh of the display, because a timer would not be in step with it.
    private static readonly TimeSpan s_shortestWait = TimeSpan.FromMilliseconds(30);

    /// <summary>Gets the place at a moment.</summary>
    /// <param name="points">The places, at least one.</param>
    /// <param name="time">The moment.</param>
    public static PointF64 GetOffset(ReadOnlySpan<WayPoint> points, TimeSpan time)
    {
        var next = FindNext(points, time);
        if (next == 0 || next == points.Length)
        {
            return points[next == 0 ? 0 : ^1].Offset;
        }

        var (from, to) = (points[next - 1], points[next]);
        var part = (time - from.Time) / (to.Time - from.Time);
        return new PointF64(from.Offset.X + (part * (to.Offset.X - from.Offset.X)), from.Offset.Y + (part * (to.Offset.Y - from.Offset.Y)));
    }

    /// <summary>Gets when it is somewhere else than at a moment.</summary>
    /// <param name="points">The places.</param>
    /// <param name="time">The moment.</param>
    /// <param name="scale">The number of pixels in a unit.</param>
    /// <returns>The time, <paramref name="time"/> for the next refresh of the display, or <see cref="TimeSpan.MaxValue"/> when it stays.</returns>
    public static TimeSpan GetNextChange(ReadOnlySpan<WayPoint> points, TimeSpan time, double scale)
    {
        for (var next = FindNext(points, time); next < points.Length; next++)
        {
            var (from, to) = (points[Math.Max(0, next - 1)], points[next]);
            var way = Math.Max(Math.Abs(to.Offset.X - from.Offset.X), Math.Abs(to.Offset.Y - from.Offset.Y)) * scale;
            if (way == 0)
            {
                continue;
            }

            if (from.Time > time)
            {
                // It rests until then.
                return from.Time;
            }

            var step = (to.Time - from.Time) * Math.Min(1, LeastStep / way);
            return step < s_shortestWait ? time : Min(time + step, to.Time);
        }

        return TimeSpan.MaxValue;

        static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
    }

    /// <summary>Gets how far it goes from its place at a moment until the end of the way, to each side.</summary>
    public static RectF64 GetReach(ReadOnlySpan<WayPoint> points, TimeSpan time)
    {
        var now = GetOffset(points, time);
        var (left, top, right, bottom) = (0d, 0d, 0d, 0d);
        foreach (ref readonly var point in points[FindNext(points, time)..])
        {
            var (x, y) = (point.Offset.X - now.X, point.Offset.Y - now.Y);
            (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
        }

        return new RectF64(left, top, right, bottom);
    }

    /// <summary>Finds the first place whose moment is still to come. Of several with the same moment, the last one counts when it is there.</summary>
    private static int FindNext(ReadOnlySpan<WayPoint> points, TimeSpan time)
    {
        var next = 0;
        while (next < points.Length && points[next].Time <= time)
        {
            next++;
        }

        return next;
    }
}
