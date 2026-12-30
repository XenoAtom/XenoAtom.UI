// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Text;

/// <summary>Reads and writes colors as CSS has them, and as people copy them.</summary>
internal static class ColorText
{
    /// <summary>The length of the longest hex text.</summary>
    public const int HexLength = 9;

    /// <summary>The length of the longest text that <see cref="Write"/> makes.</summary>
    public const int MaxLength = 64;

    // How many digits more than the usual ones a text can need. With them it says each color that somebody writes with as many.
    private const int MostDigits = 7;

    // What 100 % of the chroma is in CSS.
    private const double WholeChroma = .4;

    // What stands around a color in a style sheet, in code or in JSON.
    private const string Around = " \t\r\n\f\u00A0\"'`;,";

    /// <summary>
    /// Reads <c>#4BB6FF</c>, also without its first sign or with <c>0x</c>, <c>#RGB</c>, <c>#RGBA</c>, <c>#RRGGBBAA</c>, <c>rgb(…)</c>, <c>hsl(…)</c>, <c>hsv(…)</c>, <c>oklch(…)</c>, and
    /// the names of CSS. Spaces, quotes and a semicolon around it do not matter, and neither does the name of a property before it, as in <c>color: #4BB6FF;</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="point">The color. One of <c>oklch(…)</c> can be one that no screen shows.</param>
    /// <returns>Whether the text is a color.</returns>
    public static bool TryRead(scoped ReadOnlySpan<char> text, out ColorPoint point)
    {
        point = default;
        text = SkipProperty(text.Trim(Around));
        if (text.EndsWith(")"))
        {
            return TryReadFunction(text, out point);
        }

        Span<char> withSign = stackalloc char[HexLength];
        var digits = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && text.Length == 8 ? text[2..] : text;
        if (digits.Length is 6 or 8 && !digits.ContainsAnyExcept("0123456789abcdefABCDEF"))
        {
            withSign[0] = '#';
            digits.CopyTo(withSign[1..]);
            text = withSign[..(digits.Length + 1)];
        }

        if (!Color.TryParse(text, out var color))
        {
            return false;
        }

        point = ColorPoint.Of(color, ColorModel.Rgb, default);
        return true;
    }

    /// <summary>Writes a color as <c>#RRGGBB</c>, or as <c>#RRGGBBAA</c> when something can be seen through it.</summary>
    /// <param name="color">The color.</param>
    /// <param name="destination">Where to write, with room for <see cref="HexLength"/>.</param>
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

    /// <summary>Writes a color in the form of its model, with as few digits as say the same color with 8 bits for each part.</summary>
    /// <param name="point">The color.</param>
    /// <param name="destination">Where to write, with room for <see cref="MaxLength"/>.</param>
    /// <returns>The length.</returns>
    public static int WriteModel(in ColorPoint point, Span<char> destination)
    {
        var rgba = point.Rgba;
        for (var more = 0; ; more++)
        {
            int length;
            _ = point.Model switch
            {
                ColorModel.Rgb => destination.TryWrite(CultureInfo.InvariantCulture, $"rgb({rgba.R} {rgba.G} {rgba.B}", out length),
                ColorModel.Hsl => destination.TryWrite(CultureInfo.InvariantCulture, $"hsl({Cut(point.First, more)} {Cut(point.Second, more)}% {Cut(point.Third, more)}%", out length),
                ColorModel.Hsv => destination.TryWrite(CultureInfo.InvariantCulture, $"hsv({Cut(point.First, more)} {Cut(point.Second, more)}% {Cut(point.Third, more)}%", out length),
                _ => destination.TryWrite(CultureInfo.InvariantCulture, $"oklch({Cut(point.First, 3 + more)} {Cut(point.Second, 3 + more)} {Cut(point.Third, more)}", out length),
            };
            if (rgba.A != byte.MaxValue)
            {
                destination[length..].TryWrite(CultureInfo.InvariantCulture, $" / {CutAlpha(rgba.A)}", out var added);
                length += added;
            }

            destination[length++] = ')';
            if (more == MostDigits || point.Model == ColorModel.Rgb || (TryRead(destination[..length], out var read) && read.Rgba == rgba))
            {
                return length;
            }
        }

        static double Cut(double value, int digits) => Math.Round(value, digits, MidpointRounding.AwayFromZero);
    }

    // The shortest number that is the same one of the 256.
    private static double CutAlpha(byte alpha)
    {
        var value = alpha / (double)byte.MaxValue;
        for (var digits = 1; digits < 3; digits++)
        {
            var cut = Math.Round(value, digits, MidpointRounding.AwayFromZero);
            if (ColorPoint.At(ColorModel.Rgb, 0, 0, 0, cut * 100).Rgba.A == alpha)
            {
                return cut;
            }
        }

        return Math.Round(value, 3, MidpointRounding.AwayFromZero);
    }

    // A name of letters, digits and signs before a colon, such as "background-color:", "--accent:" or "\"accent\":".
    private static ReadOnlySpan<char> SkipProperty(ReadOnlySpan<char> text)
    {
        var colon = text.IndexOf(':');
        if (colon <= 0)
        {
            return text;
        }

        foreach (var letter in text[..colon].Trim(Around))
        {
            if (!char.IsLetterOrDigit(letter) && letter is not ('-' or '_' or '$' or '@' or '.'))
            {
                return text;
            }
        }

        return text[(colon + 1)..].Trim(Around);
    }

    private static bool TryReadFunction(ReadOnlySpan<char> text, out ColorPoint point)
    {
        point = default;
        var open = text.IndexOf('(');
        if (open < 0 || GetModel(text[..open].TrimEnd()) is not { } model)
        {
            return false;
        }

        // What 100 % is, or NaN for an angle.
        ReadOnlySpan<double> whole = model switch
        {
            ColorModel.Rgb => [byte.MaxValue, byte.MaxValue, byte.MaxValue],
            ColorModel.Oklch => [1, WholeChroma, double.NaN],
            _ => [double.NaN, 100, 100],
        };
        var parts = text[(open + 1)..^1];
        Span<double> values = [0, 0, 0, 1];
        for (var i = 0; i < 3; i++)
        {
            if (!TryReadNumber(ref parts, whole[i], out values[i]) || (i < 2 && !SkipSpace(ref parts, ',')))
            {
                return false;
            }

            // An angle can be any one: 400 is 40, and -20 is 340.
            values[i] = !double.IsNaN(whole[i]) ? Math.Clamp(values[i], 0, model == ColorModel.Oklch ? 1 : whole[i])
                : values[i] is >= 0 and <= 360 ? values[i]
                : ((values[i] % 360) + 360) % 360;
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

        point = ColorPoint.At(model, values[0], values[1], values[2], Math.Clamp(values[3], 0, 1) * 100);
        return true;

        static ColorModel? GetModel(ReadOnlySpan<char> name)
            => Is(name, "rgb") || Is(name, "rgba") ? ColorModel.Rgb
                : Is(name, "hsl") || Is(name, "hsla") ? ColorModel.Hsl
                : Is(name, "hsv") || Is(name, "hsva") || Is(name, "hsb") ? ColorModel.Hsv
                : Is(name, "oklch") ? ColorModel.Oklch
                : null;

        static bool Is(ReadOnlySpan<char> name, string other) => name.Equals(other, StringComparison.OrdinalIgnoreCase);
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
