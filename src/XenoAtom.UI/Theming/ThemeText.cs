// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI;

/// <summary>
/// How a text looks, without its color. <see cref="ThemeSizes.GetText"/> gives it for each <see cref="TextKind"/>, so a renderer names what a text is for and no size.
/// </summary>
/// <param name="Size">The size of the font.</param>
/// <param name="LineHeight">The height of a line.</param>
/// <param name="Weight">The weight, from 300 to 800.</param>
/// <param name="IsMono">Whether all characters have the same width. It is the voice of the machine: numbers, code, engraved labels.</param>
public readonly record struct ThemeText(double Size, double LineHeight, int Weight, bool IsMono)
{
    /// <summary>Gets the space that is added after each character.</summary>
    public double LetterSpacing { get; init; }

    /// <summary>Gets whether the text is written in capitals.</summary>
    public bool IsCapitals { get; init; }

    /// <summary>Gets the language of the words, which decides about their capitals. Without <see cref="IsCapitals"/> it is <see langword="null"/>.</summary>
    internal CultureInfo? Language { get; init; }

    /// <summary>Gets the fonts, or <see langword="null"/> for those of <see cref="ThemeFonts.Default"/>.</summary>
    public ThemeFonts? Fonts { get; init; }
}
