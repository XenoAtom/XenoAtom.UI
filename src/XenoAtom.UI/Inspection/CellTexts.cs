// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Inspection;

/// <summary>What is in some cells of a grid, also of those that nobody sees, see <see cref="AppInspector.GetCells"/>.</summary>
public sealed record CellTexts
{
    /// <summary>Gets the number of rows of the grid. In a data grid these are the items that can be seen by scrolling.</summary>
    public required int RowCount { get; init; }

    /// <summary>Gets the number of columns of the grid. In a data grid these are the visible ones.</summary>
    public required int ColumnCount { get; init; }

    /// <summary>Gets which cells are in <see cref="Rows"/>: those that were asked for, as far as they are there and not too many.</summary>
    public required CellRange Range { get; init; }

    /// <summary>Gets the titles of the columns of the <see cref="Range"/>.</summary>
    public required ImmutableArray<string> ColumnTitles { get; init; }

    /// <summary>Gets the rows of the <see cref="Range"/>.</summary>
    public required ImmutableArray<CellRowTexts> Rows { get; init; }
}

/// <summary>A row of <see cref="CellTexts"/>.</summary>
/// <param name="Title">The title of the row. It is empty when there is none.</param>
/// <param name="Texts">A text for each column. It is <see langword="null"/> while the app has not loaded it.</param>
public sealed record CellRowTexts(string Title, ImmutableArray<string?> Texts);
