// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Text;

/// <summary>Reads and writes colors as CSS has them.</summary>
internal static class ColorText
{
    /// <summary>The length of the longest text that <see cref="Write"/> makes.</summary>
    public const int MaxLength = 9;

    // What 100 % of the chroma is in CSS.
    private const double WholeChroma = .4;

    /// <summary>Reads <c>#4BB6FF</c>, also without its first sign, <c>#RGB</c>, <c>#RRGGBBAA</c>, <c>rgb(…)</c>, <c>oklch(…)</c>, and the names of CSS.</summary>
    /// <param name="text">The text.</param>
    /// <param name="hue">The hue for a gray.</param>
    /// <param name="point">The color. One of <c>oklch(…)</c> can be one that no screen shows.</param>
    /// <returns>Whether the text is a color.</returns>
    public static bool TryRead(scoped ReadOnlySpan<char> text, double hue, out ColorPoint point)
    {
        text = text.Trim();
        point = default;
        if (text.EndsWith(")"))
        {
            return TryReadFunction(text, hue, out point);
        }

        Span<char> withSign = stackalloc char[MaxLength];
        if (text.Length is 6 or 8 && !text.ContainsAnyExcept("0123456789abcdefABCDEF"))
        {
            withSign[0] = '#';
            text.CopyTo(withSign[1..]);
            text = withSign[..(text.Length + 1)];
        }

        if (!Color.TryParse(text, out var color))
        {
            return false;
        }

        point = ColorPoint.Of(color, hue);
        return true;
    }

    /// <summary>Writes a color as <c>#RRGGBB</c>, or as <c>#RRGGBBAA</c> when something can be seen through it.</summary>
    /// <param name="color">The color.</param>
    /// <param name="destination">Where to write, with room for <see cref="MaxLength"/>.</param>
    /// <returns>The length.</returns>
    public static int Write(ColorRgba8 color, Span<char> destination)
    {
        destination[0] = '#';
        ReadOnlySpan<byte> parts = [color.R, color.G, color.B, color.A];
        var length = 1;
        foreach (var part in color.A == byte.MaxValue ? parts[..3] : parts)
        {
            (destination[length], destination[length + 1]) = (GetDigit(part >> 4), GetDigit(part & 15));
            length += 2;
        }

        return length;

        static char GetDigit(int value) => (char)(value < 10 ? '0' + value : 'A' + value - 10);
    }

    private static bool TryReadFunction(ReadOnlySpan<char> text, double hue, out ColorPoint point)
    {
        point = default;
        var open = text.IndexOf('(');
        if (open < 0)
        {
            return false;
        }

        var name = text[..open].TrimEnd();
        var isOklch = name.Equals("oklch", StringComparison.OrdinalIgnoreCase);
        if (!isOklch && !name.Equals("rgb", StringComparison.OrdinalIgnoreCase) && !name.Equals("rgba", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var parts = text[(open + 1)..^1];
        Span<double> values = [0, 0, 0, 1];
        for (var i = 0; i < 3; i++)
        {
            var whole = !isOklch ? byte.MaxValue : i switch { 0 => 1, 1 => WholeChroma, _ => double.NaN };
            if (!TryReadNumber(ref parts, whole, out values[i]) || (i < 2 && !SkipSpace(ref parts, ',')))
            {
                return false;
            }
        }

        // The alpha comes after a slash, or after a comma as it was before.
        parts = parts.Trim();
        if (!parts.IsEmpty)
        {
            if (parts[0] is not ('/' or ','))
            {
                return false;
            }

            parts = parts[1..];
            if (!TryReadNumber(ref parts, 1, out values[3]) || !parts.Trim().IsEmpty)
            {
                return false;
            }
        }

        var alpha = Math.Clamp(values[3], 0, 1);
        if (isOklch)
        {
            // An angle can be any one: 400 is 40, and -20 is 340.
            var angle = values[2] % 360;
            point = ColorPoint.At(Math.Clamp(values[0], 0, 1), Math.Clamp(values[1], 0, 1), angle < 0 ? angle + 360 : angle, alpha);
            return true;
        }

        Span<byte> bytes = stackalloc byte[4];
        for (var i = 0; i < 3; i++)
        {
            bytes[i] = (byte)Math.Round(Math.Clamp(values[i], 0, byte.MaxValue), MidpointRounding.AwayFromZero);
        }

        point = ColorPoint.Of(Color.FromSrgb(bytes[0], bytes[1], bytes[2], (byte)Math.Round(alpha * byte.MaxValue, MidpointRounding.AwayFromZero)), hue);
        return true;
    }

    /// <summary>Skips the space between two numbers, with at most one sign in it.</summary>
    /// <returns>Whether there was something between them.</returns>
    private static bool SkipSpace(ref ReadOnlySpan<char> text, char sign)
    {
        var length = text.Length;
        text = text.TrimStart();
        if (text.StartsWith([sign]))
        {
            text = text[1..];
        }

        return text.Length < length;
    }

    /// <summary>Reads a number at the start of a text, with a <c>%</c> of a whole, or with <c>deg</c> for an angle.</summary>
    /// <param name="text">The text. The number goes from it.</param>
    /// <param name="whole">What 100 % is, or NaN for an angle.</param>
    /// <param name="value">The number.</param>
    private static bool TryReadNumber(ref ReadOnlySpan<char> text, double whole, out double value)
    {
        text = text.TrimStart();
        var length = text.IndexOfAnyExcept("0123456789.+-eE");
        length = length < 0 ? text.Length : length;

        // The numbers of CSS are the same in each culture. The e of 1e-3 is not the one of "deg".
        if (!double.TryParse(text[..length], NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value))
        {
            return false;
        }

        text = text[length..];
        if (double.IsNaN(whole))
        {
            text = text.StartsWith("deg", StringComparison.OrdinalIgnoreCase) ? text[3..] : text.StartsWith("°") ? text[1..] : text;
        }
        else if (text.StartsWith("%"))
        {
            text = text[1..];
            value = value * whole / 100;
        }

        return true;
    }
}
