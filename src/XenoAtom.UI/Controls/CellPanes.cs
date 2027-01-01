// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The rows and columns of a <see cref="CellGrid"/> that stay while the others are scrolled.</summary>
/// <param name="Rows">The number of rows at the top. Hidden ones count.</param>
/// <param name="Columns">The number of columns at the start.</param>
/// <param name="RowsAtEnd">The number of rows at the bottom, such as one with totals.</param>
/// <param name="ColumnsAtEnd">The number of columns at the end.</param>
public readonly record struct CellPanes(int Rows = 0, int Columns = 0, int RowsAtEnd = 0, int ColumnsAtEnd = 0);
