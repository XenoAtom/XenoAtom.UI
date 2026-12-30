// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Numerics;

namespace XenoAtom.UI;

/// <summary>Steps for numbers of all types. Nothing here fails, whatever the numbers are.</summary>
internal static class NumberMath
{
    // Below it, a decimal can add any number of steps.
    private const decimal MaxExact = 1e20m;

    /// <summary>Brings a number into a range. What is no number becomes the smallest one.</summary>
    public static T Clamp<T>(T value, T minimum, T maximum) where T : struct, INumber<T>
        => !(value > minimum) ? minimum : value < maximum ? value : maximum > minimum ? maximum : minimum;

    /// <summary>Goes some steps from a number, and stops at the end of the range.</summary>
    public static T StepBy<T>(T value, int steps, T minimum, T maximum, T step) where T : struct, INumber<T>
    {
        value = Clamp(T.IsNaN(value) ? T.Zero : value, minimum, maximum);
        if (steps == 0 || !(step > T.Zero))
        {
            return value;
        }

        try
        {
            // 0.1 and 0.2 are 0.3 for a decimal, and not 0.30000000000000004.
            if (TryGetExact(value, out var exact) && TryGetExact(step, out var exactStep))
            {
                return Clamp(T.CreateSaturating(exact + (exactStep * steps)), minimum, maximum);
            }

            var way = step * T.CreateSaturating(Math.Abs((long)steps));
            var next = steps > 0 ? value + way : value - way;

            // An integer begins again at its other end.
            if (steps > 0 ? next >= value : next <= value)
            {
                return Clamp(next, minimum, maximum);
            }
        }
        catch (OverflowException)
        {
            // A decimal says that it is at its end.
        }

        return steps > 0 ? Clamp(maximum, minimum, maximum) : minimum;
    }

    /// <summary>Gets the decimal that a person sees for a number: 0.1, and not the 0.1000000000000000055 that a double has for it.</summary>
    private static bool TryGetExact<T>(T value, out decimal exact) where T : struct, INumber<T>
    {
        Span<char> text = stackalloc char[64];
        exact = 0;
        return value.TryFormat(text, out var length, default, CultureInfo.InvariantCulture)
            && decimal.TryParse(text[..length], NumberStyles.Float, CultureInfo.InvariantCulture, out exact)
            && Math.Abs(exact) < MaxExact
            && T.CreateSaturating(exact) == value;
    }
}
