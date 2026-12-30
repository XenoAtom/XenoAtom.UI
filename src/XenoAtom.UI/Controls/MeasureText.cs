// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>Writes a measured value for a screen reader, with the words of the visual and the numbers of the app.</summary>
internal static class MeasureText
{
    /// <summary>The digits that a value has when the app does not say it.</summary>
    public const string Format = "#,0.#";

    /// <summary>Gets a text such as "12.4 of 32 GiB, rising".</summary>
    /// <param name="visual">The control.</param>
    /// <param name="value">The value. What is no number is no signal.</param>
    /// <param name="minimum">The smallest value. The largest one is said only when this is 0: "3 of 12 dB" from -60 on would be wrong.</param>
    /// <param name="maximum">The largest value.</param>
    /// <param name="unit">The unit, or <see langword="null"/> for a part of the range in percent. Without a range it is only the number.</param>
    /// <param name="format">How the number is written.</param>
    /// <param name="trend">To which side it goes.</param>
    public static string Get(Visual visual, double value, double minimum, double maximum, string? unit, string? format, ValueTrend trend)
    {
        var words = UIStrings.Of(visual);
        if (!double.IsFinite(value))
        {
            return words.NoSignal;
        }

        var culture = CultureInfo.CurrentCulture;
        var hasRange = double.IsFinite(minimum) && double.IsFinite(maximum) && maximum > minimum;
        var text = string.IsNullOrEmpty(unit)
            ? !hasRange ? value.ToString(format, culture) : RangeMath.GetFraction(value, minimum, maximum).ToString("P0", culture)
            : words.GetMeasure(value.ToString(format, culture), hasRange && minimum == 0 && unit != "%" ? maximum.ToString(format, culture) : null, unit);
        return words.GetMeasureTrend(text, trend);
    }

    /// <summary>Gets how much the mean of a value can change while it still counts as steady: a fiftieth of its range, or <see cref="double.NaN"/> without one.</summary>
    public static double GetTolerance(double minimum, double maximum) => (maximum / 50) - (minimum / 50) is >= 0 and < double.PositiveInfinity and var tolerance ? tolerance : double.NaN;
}
