// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>A point of a curve, see <see cref="ChartData"/>.</summary>
/// <param name="X">Where it is. A moment is the number of seconds since the start of 1970 in UTC, see <see cref="GetX"/>.</param>
/// <param name="Y">The value, or <see cref="double.NaN"/> when there is none.</param>
public readonly record struct ChartPoint(double X, double Y)
{
    /// <summary>Initializes a new instance of the <see cref="ChartPoint"/> struct for a moment.</summary>
    /// <param name="time">The moment.</param>
    /// <param name="y">The value, or <see cref="double.NaN"/> when there is none.</param>
    public ChartPoint(DateTimeOffset time, double y) : this(GetX(time), y)
    {
    }

    /// <summary>Gets where a moment is.</summary>
    /// <param name="time">The moment.</param>
    /// <returns>The seconds since the start of 1970 in UTC.</returns>
    public static double GetX(DateTimeOffset time) => (time.UtcTicks - DateTimeOffset.UnixEpoch.Ticks) / (double)TimeSpan.TicksPerSecond;

    /// <summary>Gets the moment of a place.</summary>
    /// <param name="x">The seconds since the start of 1970 in UTC.</param>
    /// <returns>The moment, in UTC. A place that no date has gives the nearest one.</returns>
    public static DateTimeOffset GetTime(double x)
    {
        // The start of 1970 is added as an integer: a double does not have each tick of a date.
        var ticks = x * TimeSpan.TicksPerSecond;
        return !(ticks > -DateTimeOffset.UnixEpoch.Ticks) ? DateTimeOffset.MinValue
            : ticks >= DateTimeOffset.MaxValue.Ticks - DateTimeOffset.UnixEpoch.Ticks ? DateTimeOffset.MaxValue
            : new DateTimeOffset(DateTimeOffset.UnixEpoch.Ticks + (long)ticks, TimeSpan.Zero);
    }
}
