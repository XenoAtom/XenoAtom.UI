// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace XenoAtom.UI;

public readonly partial struct ThemeColor : IFormattable, IParsable<ThemeColor>
{
    /// <summary>Reads a color.</summary>
    /// <param name="s">The name of a role such as <c>Accent</c>, <c>Inherited</c>, or a text that <see cref="Color.Parse(string)"/> reads, such as <c>#336699</c>.</param>
    /// <returns>The color.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="s"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException">The text has another form.</exception>
    public static ThemeColor Parse(string s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return TryParse(s, out var result) ? result : throw new FormatException($"'{s}' is no color. Expected the name of a role such as Accent, or a color such as #336699.");
    }

    /// <summary>Reads a color.</summary>
    /// <param name="s">The text, in one of the forms that <see cref="Parse(string)"/> reads.</param>
    /// <param name="result">The color, or <see cref="Inherited"/> when the text has another form.</param>
    /// <returns><see langword="false"/> when the text has another form.</returns>
    public static bool TryParse([NotNullWhen(true)] string? s, out ThemeColor result)
    {
        // Enum.TryParse also takes numbers and lists of names, which are no roles.
        if (Enum.TryParse(s, ignoreCase: true, out ColorRole role) && role != ColorRole.None && string.Equals(role.ToString(), s.Trim(), StringComparison.OrdinalIgnoreCase)
            && Enum.IsDefined(role))
        {
            result = new ThemeColor(role);
            return true;
        }

        var isColor = Color.TryParse(s, out var color);
        result = isColor ? new ThemeColor(color) : default;
        return isColor;
    }

    /// <summary>Returns the text of this color: the name of its role, or the color. It is the same in every culture.</summary>
    /// <param name="format">A format for the numbers of a color without a role, see <see cref="Color.ToString(string, IFormatProvider)"/>.</param>
    /// <param name="formatProvider">Ignored.</param>
    /// <returns>The text.</returns>
    public string ToString(string? format, IFormatProvider? formatProvider) => Role == ColorRole.None ? _color.ToString(format, formatProvider) : Role.ToString();

    static ThemeColor IParsable<ThemeColor>.Parse(string s, IFormatProvider? provider) => Parse(s);

    static bool IParsable<ThemeColor>.TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out ThemeColor result) => TryParse(s, out result);
}
