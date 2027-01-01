// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What is at a place of a <see cref="CellGrid"/>, see <see cref="CellGrid.HitTest"/>.</summary>
/// <param name="Area">The part of the grid.</param>
/// <param name="Cell">
/// The cell, and for merged cells the first of them. For a title it is counted in the titles: the row of a title of a column is a line of the <see cref="CellGrid.ColumnTitles"/>, and its column
/// the one of the sheet.
/// </param>
public readonly record struct CellHit(CellArea Area, CellPosition Cell)
{
    /// <summary>Gets the rows or the columns when the place is at the end of a title, where the hand makes one larger or smaller. Otherwise it is <see langword="null"/>.</summary>
    public CellAxis? SeamAxis { get; init; }

    /// <summary>Gets the row or the column that ends there.</summary>
    public int SeamLine { get; init; }
}
