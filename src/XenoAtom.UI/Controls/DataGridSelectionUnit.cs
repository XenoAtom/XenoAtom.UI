// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What somebody selects in a <see cref="DataGrid{T, TKey}"/>.</summary>
public enum DataGridSelectionUnit
{
    /// <summary>Whole rows, as in a list. See <see cref="ItemsView.SelectionMode"/>.</summary>
    Rows,

    /// <summary>A range of cells, as in a spreadsheet, to copy a part of the table and to paste into it.</summary>
    Cells,
}
