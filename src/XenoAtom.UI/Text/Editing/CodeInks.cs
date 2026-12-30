// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>The colors of code in the design system Timbre, for an editor and for a page.</summary>
internal static class CodeInks
{
    /// <summary>Gets the color for a kind. Code has four colors, and all names have the one of the text. More of them would only be louder.</summary>
    public static ThemeColor Get(TextColorKind kind) => kind switch
    {
        TextColorKind.Keyword => ThemeColor.AccentInk,
        TextColorKind.String => ThemeColor.OkInk,
        TextColorKind.Number => ThemeColor.CautionInk,
        TextColorKind.Comment or TextColorKind.Directive => ThemeColor.InkFaint,
        TextColorKind.Error => ThemeColor.FaultInk,
        _ => ThemeColor.Inherited,
    };
}
