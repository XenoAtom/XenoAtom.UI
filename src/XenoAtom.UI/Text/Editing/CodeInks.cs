// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>The colors of code in the design system Timbre, for an editor and for a page.</summary>
internal static class CodeInks
{
    /// <summary>Gets the color for a kind.</summary>
    /// <remarks>Each color says one thing in all languages. The text itself is most of the code and has none, and comments are quieter than all else.</remarks>
    public static ThemeColor Get(TextColorKind kind) => kind switch
    {
        TextColorKind.Keyword => ThemeColor.AccentInk,
        TextColorKind.String => ThemeColor.OkInk,
        TextColorKind.Number => ThemeColor.CautionInk,
        TextColorKind.Comment => ThemeColor.InkFaint,
        TextColorKind.Type or TextColorKind.Directive => ThemeColor.CodeType,
        TextColorKind.Name or TextColorKind.CommentTag => ThemeColor.CodeName,
        TextColorKind.Error => ThemeColor.FaultInk,
        _ => ThemeColor.Inherited,
    };

    /// <summary>Gets the color for a part whose colorizer can have a palette of its own. A fixed one can be dark on a dark ground or light on a light one.</summary>
    /// <param name="wanted">The color of the colorizer, or <see cref="ThemeColor.Inherited"/>.</param>
    /// <param name="usual">The color for its kind. In high contrast it replaces a color without a theme role.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="ground">What is behind the text.</param>
    public static ThemeColor Get(ThemeColor wanted, ThemeColor usual, Theme theme, ThemeColor ground)
        => wanted.Role switch
        {
            ColorRole.Inherited => usual,
            ColorRole.None => theme.Mode == ThemeMode.HighContrast ? usual : ThemeColors.GetReadable(theme[wanted], theme[ground]),
            _ => wanted,
        };
}
