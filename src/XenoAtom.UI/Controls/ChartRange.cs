// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The part of the points that a <see cref="LineChart"/> shows.</summary>
/// <example><code>chart.VisibleRange = ChartRange.Last(TimeSpan.FromMinutes(1));</code></example>
public readonly record struct ChartRange
{
    /// <summary>Initializes a new instance of the <see cref="ChartRange"/> struct that ends at the newest point, and goes on with it.</summary>
    /// <param name="length">The <see cref="Length"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is not positive, or not finite.</exception>
    public ChartRange(double length) : this(length, double.PositiveInfinity)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ChartRange"/> struct.</summary>
    /// <param name="length">The <see cref="Length"/>.</param>
    /// <param name="end">The <see cref="End"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is not positive or not finite, or <paramref name="end"/> is no place.</exception>
    public ChartRange(double length, double end) => (Length, End) = (length, end);

    /// <summary>Gets how long it is, in the unit of <see cref="ChartPoint.X"/>. For moments these are seconds. Only <see langword="default"/> has 0, and a chart shows all points for it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive, or not finite.</exception>
    public double Length
    {
        get;
        init => field = value > 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(Length), value, "A range has a positive length.");
    }

    /// <summary>Gets where it ends. With <see cref="double.PositiveInfinity"/> it ends at the newest point, and goes on with it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is <see cref="double.NaN"/> or <see cref="double.NegativeInfinity"/>.</exception>
    public double End
    {
        get;
        init => field = value > double.NegativeInfinity ? value : throw new ArgumentOutOfRangeException(nameof(End), value, "A range ends at a place, or at the newest point.");
    }

    /// <summary>Gets whether it goes on with the newest point.</summary>
    public bool IsFollowing => double.IsPositiveInfinity(End);

    /// <summary>Gets the time before the newest point, which goes on with it.</summary>
    /// <param name="time">How much.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="time"/> is not positive.</exception>
    public static ChartRange Last(TimeSpan time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(time, TimeSpan.Zero);
        return new ChartRange(time.TotalSeconds);
    }

    /// <summary>Gets the part between two places. It stays there.</summary>
    /// <param name="from">Where it begins.</param>
    /// <param name="to">Where it ends.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentException"><paramref name="to"/> is not after <paramref name="from"/>, or one of them is not finite.</exception>
    public static ChartRange Between(double from, double to)
        => to - from is > 0 and var length && double.IsFinite(length) ? new ChartRange(length, to) : throw new ArgumentException($"A range cannot go from {from} to {to}.", nameof(to));

    /// <summary>Gets the time between two moments. It stays there.</summary>
    /// <param name="from">When it begins.</param>
    /// <param name="to">When it ends.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentException"><paramref name="to"/> is not after <paramref name="from"/>.</exception>
    public static ChartRange Between(DateTimeOffset from, DateTimeOffset to) => Between(ChartPoint.GetX(from), ChartPoint.GetX(to));
}
