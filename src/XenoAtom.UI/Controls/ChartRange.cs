// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The part of the points that a <see cref="LineChart"/> shows.</summary>
/// <param name="Length">How long it is, in the unit of <see cref="ChartPoint.X"/>. For moments these are seconds.</param>
/// <param name="End">Where it ends. With <see cref="double.PositiveInfinity"/> it ends at the newest point, and goes on with it.</param>
/// <example><code>chart.VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(1));</code></example>
public readonly record struct ChartRange(double Length, double End = double.PositiveInfinity)
{
    /// <summary>Gets whether it goes on with the newest point.</summary>
    public bool IsFollowing => double.IsPositiveInfinity(End);

    /// <summary>Gets the time before the newest point, which goes on with it.</summary>
    /// <param name="time">How much.</param>
    /// <returns>The range.</returns>
    public static ChartRange Last(TimeSpan time) => new(time.TotalSeconds);

    /// <summary>Gets the part between two places. It stays there.</summary>
    /// <param name="from">Where it begins.</param>
    /// <param name="to">Where it ends.</param>
    /// <returns>The range.</returns>
    public static ChartRange Between(double from, double to) => new(to - from, to);

    /// <summary>Gets the time between two moments. It stays there.</summary>
    /// <param name="from">When it begins.</param>
    /// <param name="to">When it ends.</param>
    /// <returns>The range.</returns>
    public static ChartRange Between(DateTimeOffset from, DateTimeOffset to) => Between(ChartPoint.GetX(from), ChartPoint.GetX(to));
}
