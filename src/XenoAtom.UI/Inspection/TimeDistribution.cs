// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>How long something took that happened many times. Each value is a time that was measured, and no average.</summary>
/// <remarks>All values are zero when nothing was measured.</remarks>
public readonly record struct TimeDistribution
{
    /// <summary>Gets the time that half of them did not exceed.</summary>
    public TimeSpan P50 { get; init; }

    /// <summary>Gets the time that 95 of 100 did not exceed.</summary>
    public TimeSpan P95 { get; init; }

    /// <summary>Gets the time that 99 of 100 did not exceed. With less than 100 of them it is the same as <see cref="Worst"/>.</summary>
    public TimeSpan P99 { get; init; }

    /// <summary>Gets the longest time.</summary>
    public TimeSpan Worst { get; init; }

    /// <summary>Calculates the values from single times.</summary>
    /// <param name="times">The times, in any order. They are sorted.</param>
    internal static TimeDistribution Create(Span<TimeSpan> times)
    {
        if (times.IsEmpty)
        {
            return default;
        }

        times.Sort();
        return new TimeDistribution { P50 = Get(times, 50), P95 = Get(times, 95), P99 = Get(times, 99), Worst = times[^1] };

        // The nearest rank: the smallest time that at least so many percent do not exceed.
        static TimeSpan Get(ReadOnlySpan<TimeSpan> times, int percent) => times[(times.Length * percent + 99) / 100 - 1];
    }
}
