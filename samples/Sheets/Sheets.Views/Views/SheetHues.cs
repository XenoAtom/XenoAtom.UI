// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;

namespace Sheets.Views;

/// <summary>The colors of cells, tabs and references. All of them come from the theme, so they are right on a dark and on a light ground.</summary>
internal static class SheetHues
{
    private static readonly ThemeColor[] s_references = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart6, ThemeColor.Chart5, ThemeColor.Chart3, ThemeColor.Chart4];

    /// <summary>Gets the full color, for a tab, a chip or a line.</summary>
    public static ThemeColor Get(SheetColor color) => color switch
    {
        SheetColor.Blue => ThemeColor.Chart1,
        SheetColor.Green => ThemeColor.Chart6,
        SheetColor.Yellow => ThemeColor.Chart4,
        SheetColor.Orange => ThemeColor.Chart2,
        SheetColor.Red => ThemeColor.Chart3,
        SheetColor.Violet => ThemeColor.Chart5,
        _ => ThemeColor.InkFaint,
    };

    /// <summary>Gets the color of a text.</summary>
    public static ThemeColor GetInk(SheetColor color) => color switch
    {
        SheetColor.None => ThemeColor.Ink,
        SheetColor.Grey => ThemeColor.InkSoft,
        SheetColor.Blue => ThemeColor.AccentInk,
        SheetColor.Green => ThemeColor.OkInk,
        SheetColor.Yellow => ThemeColor.CautionInk,
        SheetColor.Orange => ThemeColor.SignalInk,
        SheetColor.Red => ThemeColor.FaultInk,
        _ => ThemeColor.Chart5,
    };

    /// <summary>Gets the color of a reference in a formula and of the frame around its cells.</summary>
    /// <param name="number">The number of the reference among the different ones of its formula.</param>
    public static ThemeColor GetReference(int number) => s_references[number % s_references.Length];
}
