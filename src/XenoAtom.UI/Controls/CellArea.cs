// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The parts of a <see cref="CellGrid"/>.</summary>
public enum CellArea
{
    /// <summary>None of them.</summary>
    None,

    /// <summary>The cells of the <see cref="CellGrid.Source"/>.</summary>
    Cells,

    /// <summary>The titles of the columns, above the cells.</summary>
    ColumnTitles,

    /// <summary>The titles of the rows, before the cells.</summary>
    RowTitles,

    /// <summary>The place above the titles of the rows.</summary>
    Corner,

    /// <summary>The groups of the rows, before their titles. See <see cref="CellAxis.Outlines"/>.</summary>
    RowOutlines,

    /// <summary>The groups of the columns, above their titles.</summary>
    ColumnOutlines,
}
