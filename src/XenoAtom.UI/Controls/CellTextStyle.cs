// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How a text looks in a cell, see <see cref="CellWriter.Text(ReadOnlySpan{char}, in CellTextStyle)"/>. Without a word it is the usual text, at the start of the cell.</summary>
public readonly record struct CellTextStyle
{
    /// <summary>Gets the color. <see cref="ThemeColor.Inherited"/>, the default, is the usual one.</summary>
    public ThemeColor Color { get; init; }

    /// <summary>Gets the kind of text. <see cref="TextKind.Numeric"/> has digits of one width.</summary>
    public TextKind Kind { get; init; }

    /// <summary>Gets the weight, such as 700 for a bold text, or 0 for the one of the <see cref="Kind"/>.</summary>
    public int Weight { get; init; }

    /// <summary>Gets where the text is in the cell, or <see langword="null"/> for the side of the column. In a <see cref="CellGrid"/> that is the start.</summary>
    public TextAlign? Align { get; init; }

    /// <summary>Gets whether the text is at the top, in the middle or at the bottom of a cell that is higher. The default is the middle, and a <see cref="DataGrid{T, TKey}"/> has no other.</summary>
    public CellTextPlace Place { get; init; }

    /// <summary>Gets what a text does that has no room. In a <see cref="DataGrid{T, TKey}"/> it always ends with an ellipsis.</summary>
    public LongText Long { get; init; }
}
