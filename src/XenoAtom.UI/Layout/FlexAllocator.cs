// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Layout;

/// <summary>Shares the room in one direction.</summary>
/// <remarks>
/// As in XenoAtom.Terminal.UI, with two differences. Lengths are not whole numbers, so they are brought to pixels at the end. And whoever is large
/// gives up more: a text of two words beside a long one would vanish if both lost the same.
/// </remarks>
internal static class FlexAllocator
{
    // Parts of a unit that are left over from calculations with double.
    private const double Epsilon = 1e-6;

    /// <summary>
    /// Gets the room for the items, without the gaps between them. Gaps can be negative, so that the items overlap, such as pictures of persons. When they
    /// take more than there is, a panel asks for no room at all. The items keep their natural lengths then: they must not grow to fill what the gaps take.
    /// </summary>
    public static double WithoutGaps(double room, double gaps, ReadOnlySpan<FlexItem> items)
    {
        if (gaps >= 0)
        {
            return room - gaps;
        }

        var natural = 0d;
        foreach (ref readonly var item in items)
        {
            natural += item.Natural;
        }

        return WithoutGaps(room, gaps, natural);
    }

    /// <inheritdoc cref="WithoutGaps(double, double, ReadOnlySpan{FlexItem})"/>
    public static double WithoutGaps(double room, double gaps, double natural) => room > 0 ? room - gaps : Math.Min(-gaps, natural);

    /// <summary>Gives each item its length.</summary>
    /// <param name="available">The room for all. When it is infinite, each one gets its natural length.</param>
    /// <param name="scale">The pixels in one unit. An item whose limits are whole pixels gets whole pixels.</param>
    /// <param name="items">The items.</param>
    /// <param name="result">Their lengths. The sum is <paramref name="available"/>, except when the limits of the items do not allow it.</param>
    public static void Allocate(double available, double scale, ReadOnlySpan<FlexItem> items, Span<double> result)
    {
        var sum = 0d;
        for (var i = 0; i < items.Length; i++)
        {
            sum += result[i] = items[i].Natural;
        }

        var rest = Math.Max(0, available) - sum;
        if (Math.Abs(rest) <= Epsilon || double.IsPositiveInfinity(rest) || !double.IsFinite(sum))
        {
            return;
        }

        var isGrowing = rest > 0;
        while (Math.Abs(rest) > Epsilon)
        {
            var weights = 0d;
            for (var i = 0; i < items.Length; i++)
            {
                weights += GetWeight(items[i], result[i], isGrowing);
            }

            if (weights <= 0)
            {
                break;
            }

            // Those that reach their limit get exactly this, and what they leave goes to the others in the next round.
            var next = rest;
            for (var i = 0; i < items.Length; i++)
            {
                var item = items[i];
                var weight = GetWeight(item, result[i], isGrowing);
                if (weight <= 0)
                {
                    continue;
                }

                var limit = isGrowing ? item.Max : item.Min;
                var toLimit = limit - result[i];
                if (Math.Abs(rest * (weight / weights)) >= Math.Abs(toLimit))
                {
                    result[i] = limit;
                    next -= toLimit;
                }
            }

            if (next != rest)
            {
                rest = next;
                continue;
            }

            for (var i = 0; i < items.Length; i++)
            {
                result[i] += rest * (GetWeight(items[i], result[i], isGrowing) / weights);
            }

            break;
        }

        RoundToPixels(scale, result);
    }

    /// <summary>Gets the part of an item in what is shared, or 0 when it is at its limit.</summary>
    private static double GetWeight(in FlexItem item, double length, bool isGrowing)
        => isGrowing
            ? (length < item.Max ? item.Grow : 0)
            : (length > item.Min ? item.Shrink * item.Natural : 0);

    /// <summary>
    /// Brings the lengths to whole pixels and keeps their sum. One that is whole stays as it is, so no item goes over a limit.
    /// </summary>
    internal static void RoundToPixels(double scale, Span<double> lengths)
    {
        var missing = 0d;
        for (var i = 0; i < lengths.Length; i++)
        {
            var pixels = lengths[i] * scale;
            var whole = Math.Floor(pixels + Epsilon);
            var part = pixels - whole;
            missing += part;
            if (part > Epsilon && missing >= .5)
            {
                whole++;
                missing--;
            }

            lengths[i] = whole / scale;
        }
    }
}
