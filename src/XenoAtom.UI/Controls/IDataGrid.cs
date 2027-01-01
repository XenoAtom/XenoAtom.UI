// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What the parts of a grid ask it, whatever its items are.</summary>
internal interface IDataGrid
{
    /// <summary>Gets what the grid knows of its columns.</summary>
    GridColumns Columns { get; }

    /// <summary>Gets how many of the first columns stay.</summary>
    int FrozenColumns { get; }

    /// <summary>Gets how many of the last columns stay.</summary>
    int FrozenColumnsAtEnd { get; }

    /// <summary>Gets whether there are fields for the filters.</summary>
    bool ShowsFilters { get; }

    /// <summary>Gets or sets the column to which the keys have gone.</summary>
    DataGridColumn? CurrentColumn { get; set; }

    /// <summary>Gets whether the items can have others in them.</summary>
    bool IsTree { get; }

    /// <summary>Gets the column that the app wants for the arrows, or <see langword="null"/>.</summary>
    DataGridColumn? TreeColumn { get; }

    /// <summary>Gets the title and the text of the cell to which the keys have gone, or <see langword="null"/>.</summary>
    string? GetCurrentCellText(DataGridRow row);

    /// <summary>Gets the ground of a row, or <see langword="null"/>.</summary>
    ThemeColor? GetRowFill(DataGridRow row);

    /// <summary>The keyboard has left something in these cells.</summary>
    /// <param name="cells">The cells.</param>
    /// <param name="next">What has the keyboard now.</param>
    void OnFocusLeft(DataGridCells cells, Visual? next);
}
