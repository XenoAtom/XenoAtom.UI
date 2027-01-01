// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>A grid that tells what is in its cells, also in those that nobody sees and that have no visual.</summary>
internal interface ICellTexts
{
    /// <summary>Gets the number of rows and columns.</summary>
    (int Rows, int Columns) CountCells();

    string GetRowTitle(int row);

    string GetColumnTitle(int column);

    /// <summary>Gets what is in a cell, or <see langword="null"/> when nobody has loaded it yet.</summary>
    string? GetCellText(int row, int column);
}
