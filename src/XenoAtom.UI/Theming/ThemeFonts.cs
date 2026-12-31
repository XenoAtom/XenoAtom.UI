// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;

namespace XenoAtom.UI;

/// <summary>The fonts of a theme: families for its two voices, and fonts that the application brings.</summary>
/// <remarks>
/// <code>
/// using XenoAtom.Drawing.Text;
/// using XenoAtom.UI;
/// using XenoAtom.UI.Rendering;
///
/// var fonts = new ThemeFonts { Text = "Inter", Collection = FontCollection.FromFolder("fonts") };
/// app.Use(Theme.Nocturne with { Fonts = fonts });
/// </code>
/// Numbers have digits of the same width with each font that offers them, so a value that changes does not move.
/// </remarks>
public sealed record ThemeFonts
{
    /// <summary>Gets the fonts without a change: Recursive for all, and the fonts of the system for characters that it does not have.</summary>
    public static ThemeFonts Default { get; } = new();

    /// <summary>
    /// Gets the family of most texts, or <see langword="null"/> for Recursive, which comes with the framework. A family that is not there counts as
    /// <see langword="null"/>, because each computer has other fonts.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>Gets the family for the voice of the machine, whose characters all have the same width: numbers, code, engraved labels. See <see cref="Text"/>.</summary>
    public string? Mono { get; init; }

    /// <summary>
    /// Gets the fonts that the application brings, or <see langword="null"/>. Families and missing characters are searched here first, and then in the fonts of the
    /// system.
    /// </summary>
    public FontCollection? Collection { get; init; }
}
