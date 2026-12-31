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

    /// <summary>Gets where a value is, from 0 to 1. One outside of the range is at its end.</summary>
    public double GetFraction(double value)
    {
        if (IsLinear)
        {
            return RangeMath.GetFraction(value, Minimum, Maximum);
        }

        if (!(value > Minimum) || !double.IsFinite(Maximum - Minimum))
        {
            return 0;
        }

        return value >= Maximum ? 1 : Scale.GetFraction(value, Minimum, Maximum) is > 0 and var fraction ? Math.Min(1, fraction) : 0;
    }

    /// <summary>Gets the value at a place, from 0 to 1.</summary>
    public double GetValue(double fraction)
        => IsLinear || !(fraction > 0) || fraction >= 1 || !double.IsFinite(Maximum - Minimum)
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
        if (!(way > 0) || next == Minimum || next == Maximum)
        {
            return next;
        }

        // The rest is less than half of the way, so it never stays where it is. Below 1 the digits are rounded, because 3 times 0.1 is not 0.3.
        const int MostDigits = 15;
        var digits = -(int)Math.Floor(Math.Log10(way));
        var unit = Math.Pow(10, -digits);
        next = digits > MostDigits ? next : digits > 0 ? Math.Round(next, digits) : Math.Round(next / unit) * unit;
        return RangeMath.Clamp(next, Minimum, Maximum);
    }
}
