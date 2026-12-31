// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>Numbers in a range with steps. Nothing here fails, whatever the numbers are.</summary>
internal static class RangeMath
{
    /// <summary>Brings a number into a range. What is no number becomes the smallest one.</summary>
    public static double Clamp(double value, double minimum, double maximum)
        => !(value > minimum) ? minimum : value < maximum ? value : Math.Max(minimum, maximum);

    /// <summary>Brings a number into a range whose end is its start, such as 370 degrees to 10. What is no number becomes the smallest one.</summary>
    public static double Wrap(double value, double minimum, double maximum)
    {
        if (value >= minimum && value < maximum)
        {
            return value;
        }

        var range = maximum - minimum;
        var rest = (value - minimum) % range;
        rest = rest < 0 ? rest + range : rest;

        // Next to the largest number that is less than the range, the sum can be the end itself.
        return range > 0 && double.IsFinite(rest) && minimum + rest < maximum ? minimum + rest : minimum;
    }

    /// <summary>Gets where a number is in a range: 0 at its start, and 1 at its end.</summary>
    public static double GetFraction(double value, double minimum, double maximum)
    {
        // Half of each, because the whole range can be larger than the largest number.
        var range = (maximum / 2) - (minimum / 2);
        return range > 0 && double.IsFinite(range) ? ((Clamp(value, minimum, maximum) / 2) - (minimum / 2)) / range : 0;
    }

    /// <summary>Gets the number at a place in a range, on the nearest step.</summary>
    /// <param name="fraction">The place: 0 at its start, and 1 at its end.</param>
    /// <param name="minimum">The smallest number, where the steps begin.</param>
    /// <param name="maximum">The largest one. It can be reached, also when the last step is shorter.</param>
    /// <param name="step">The step, or 0.</param>
    public static double GetValue(double fraction, double minimum, double maximum, double step)
    {
        if (!(fraction > 0))
        {
            return minimum;
        }

        if (fraction >= 1)
        {
            return Math.Max(minimum, maximum);
        }

        var value = (minimum * (1 - fraction)) + (maximum * fraction);
        return step > 0 && GetIndex(value, minimum, step) is < MaxIndex and var index ? AtStep(Math.Round(index), minimum, maximum, step) : Clamp(value, minimum, maximum);
    }

    /// <summary>Goes some steps from a number. From between two steps, the first one goes to the next.</summary>
    public static double StepBy(double value, int steps, double minimum, double maximum, double step)
    {
        value = Clamp(value, minimum, maximum);
        if (!(step > 0))
        {
            return value;
        }

        // A number that was calculated is not always exactly on its step.
        const double near = 1e-6;
        var at = GetIndex(value, minimum, step);
        if (!(at < MaxIndex))
        {
            return Clamp(value + (steps * step), minimum, maximum);
        }

        return AtStep((steps > 0 ? Math.Floor(at + near) : Math.Ceiling(at - near)) + steps, minimum, maximum, step);
    }

    /// <summary>Goes some steps from a number in a range whose end is its start. After the last step comes the first one, also when the way between them is shorter.</summary>
    public static double StepAround(double value, int steps, double minimum, double maximum, double step)
    {
        value = Wrap(value, minimum, maximum);
        if (!(step > 0) || !(maximum > minimum))
        {
            return value;
        }

        const double near = 1e-6;
        var (at, end) = (GetIndex(value, minimum, step), GetIndex(maximum, minimum, step));
        if (!(end < MaxIndex))
        {
            return Wrap(value + (steps * step), minimum, maximum);
        }

        var count = Math.Max(1, Math.Ceiling(end - near));
        var index = (steps > 0 ? Math.Floor(at + near) : Math.Ceiling(at - near)) + steps;
        return AtStep(index - (Math.Floor(index / count) * count), minimum, maximum, step);
    }

    /// <summary>Gets how many steps a number is from the smallest one. Half of each, because the way can be longer than the largest number.</summary>
    private static double GetIndex(double value, double minimum, double step) => ((value / 2) - (minimum / 2)) / step * 2;

    private static double AtStep(double index, double minimum, double maximum, double step)
    {
        var value = ((minimum / 2) + (index * (step / 2))) * 2;

        // 3 steps of 0.1 are 0.3, and not 0.30000000000000004.
        var digits = Math.Max(GetDigits(step), GetDigits(minimum));
        return Clamp(digits <= MaxDigits && Math.Abs(value) < 1e6 ? Math.Round(value, digits) : value, minimum, maximum);
    }

    private const int MaxDigits = 9;

    // With more steps than this, a double does not have each of their numbers.
    private const double MaxIndex = 1L << 53;

    /// <summary>Gets how many decimals a number has, or more than <see cref="MaxDigits"/>.</summary>
    private static int GetDigits(double value)
    {
        var digits = 0;
        for (var scale = 1d; digits <= MaxDigits && Math.Abs((value * scale) - Math.Round(value * scale)) > 1e-9 * Math.Abs(value * scale); scale *= 10)
        {
            digits++;
        }

        return digits;
    }
}
