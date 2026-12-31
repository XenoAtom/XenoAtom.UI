// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>A range with its scale. Nothing here fails, whatever the numbers are and whatever a scale of the app answers.</summary>
internal readonly record struct ScaledRange(double Minimum, double Maximum, ValueScale Scale)
{
    /// <summary>Gets whether the same distance is the same difference everywhere.</summary>
    public bool IsLinear => ReferenceEquals(Scale, ValueScale.Linear);

    /// <summary>Gets whether there is more than one place. Half of each end, because the whole range can be larger than the largest number.</summary>
    private bool HasPlaces => (Maximum / 2) - (Minimum / 2) is > 0 and < double.PositiveInfinity;

    /// <summary>Gets where a value is, from 0 to 1. One outside of the range is at its end.</summary>
    public double GetFraction(double value)
    {
        if (IsLinear)
        {
            return RangeMath.GetFraction(value, Minimum, Maximum);
        }

        if (!(value > Minimum) || !HasPlaces)
        {
            return 0;
        }

        return value >= Maximum ? 1 : Scale.GetFraction(value, Minimum, Maximum) is > 0 and var fraction ? Math.Min(1, fraction) : 0;
    }

    /// <summary>Gets the value at a place, from 0 to 1.</summary>
    public double GetValue(double fraction)
        => IsLinear || !(fraction > 0) || fraction >= 1 || !HasPlaces
            ? RangeMath.GetValue(fraction, Minimum, Maximum, step: 0)
            : RangeMath.Clamp(Scale.GetValue(fraction, Minimum, Maximum), Minimum, Maximum);

    /// <summary>Gets where the color of a value is. On a linear scale it can be outside of the range, which is seen of a blend.</summary>
    public double GetStop(double value)
        => !IsLinear ? GetFraction(value) : (Maximum / 2) - (Minimum / 2) is > 0 and var range ? ((value / 2) - (Minimum / 2)) / range : 0;

    /// <summary>Goes a part of the way from a value. The result has only as many digits as this way needs: from 1,000 to 1,070, and not to 1,071.5.</summary>
    /// <param name="value">The value.</param>
    /// <param name="part">The part of the whole way, less than 0 for back.</param>
    public double GetNext(double value, double part)
    {
        value = RangeMath.Clamp(value, Minimum, Maximum);
        var next = GetValue(GetFraction(value) + part);
        var way = Math.Abs(next - value);
        if (!(way > 0) || !double.IsFinite(way) || next == Minimum || next == Maximum)
        {
            return next;
        }

        // The rest is less than half of the way, so it never stays where it is. Below 1 the digits are rounded, because 3 times 0.1 is not 0.3.
        const int MostDigits = 15;
        for (var digits = -(int)Math.Floor(Math.Log10(way)); digits <= MostDigits; digits++)
        {
            var unit = Math.Pow(10, -digits);
            var rounded = digits > 0 ? Math.Round(next, digits) : Math.Round(next / unit) * unit;
            if (rounded >= Minimum && rounded <= Maximum)
            {
                return rounded;
            }

            // Where a step is a large factor, such as from 1e20 to 1e10, so few digits are 0, which is not in the range.
        }

        return next;
    }
}
