// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI;

/// <summary>A part of a text with another look, such as a word in bold or a name in code. What it does not say stays as in the rest of the text.</summary>
/// <param name="Start">The number of characters of .NET before it.</param>
/// <param name="Length">The number of characters of .NET in it.</param>
public readonly record struct TextSpan(int Start, int Length)
{
    /// <summary>Gets the color of the letters and of the <see cref="Decorations"/>.</summary>
    public ThemeColor Color { get; init; }

    /// <summary>Gets the weight, from 300 to 800, or 0 for the one of the text.</summary>
    public int Weight { get; init; }

    /// <summary>Gets whether all characters have the same width, as in code.</summary>
    public bool IsMono { get; init; }

    /// <summary>Gets the lines below and through the letters.</summary>
    public TextDecorations Decorations { get; init; }
}
