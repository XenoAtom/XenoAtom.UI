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
}
