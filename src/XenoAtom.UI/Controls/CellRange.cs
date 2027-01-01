// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>A rectangle of cells. It can go up to the last row or column, whatever this one is.</summary>
/// <remarks>To go through its cells, take the one that <see cref="Clamp"/> gives: a whole column has more rows than there are.</remarks>
public readonly record struct CellRange
{
    /// <summary>As a number of rows or columns: up to the last one, also when more are added later.</summary>
    public const int ToEnd = int.MaxValue;

    /// <summary>Creates a range.</summary>
    /// <param name="row">The first row.</param>
    /// <param name="column">The first column.</param>
    /// <param name="rowCount">The number of rows, or <see cref="ToEnd"/>.</param>
    /// <param name="columnCount">The number of columns, or <see cref="ToEnd"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative.</exception>
    public CellRange(int row, int column, int rowCount, int columnCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
        ArgumentOutOfRangeException.ThrowIfNegative(columnCount);
        (Row, Column, RowCount, ColumnCount) = (row, column, rowCount, columnCount);
    }

    /// <summary>Creates a range with one cell.</summary>
    /// <param name="cell">The cell.</param>
    /// <exception cref="ArgumentOutOfRangeException">The cell has a negative row or column.</exception>
    public CellRange(CellPosition cell) : this(cell.Row, cell.Column, 1, 1)
    {
    }

    /// <summary>Gets all cells of a grid, also those that are added later.</summary>
    public static CellRange All => new(0, 0, ToEnd, ToEnd);

    /// <summary>Gets the first row.</summary>
    public int Row { get; }

    /// <summary>Gets the first column.</summary>
    public int Column { get; }

    /// <summary>Gets the number of rows, or <see cref="ToEnd"/>.</summary>
    public int RowCount { get; }

    /// <summary>Gets the number of columns, or <see cref="ToEnd"/>.</summary>
    public int ColumnCount { get; }

    /// <summary>Gets the first cell.</summary>
    public CellPosition Start => new(Row, Column);

    /// <summary>Gets whether there is no cell in it.</summary>
    public bool IsEmpty => RowCount == 0 || ColumnCount == 0;

    /// <summary>Gets whether it is one cell.</summary>
    public bool IsOneCell => RowCount == 1 && ColumnCount == 1;

    /// <summary>Gets whether it has all cells of its rows.</summary>
    public bool IsWholeRows => Column == 0 && ColumnCount == ToEnd;

    /// <summary>Gets whether it has all cells of its columns.</summary>
    public bool IsWholeColumns => Row == 0 && RowCount == ToEnd;

    /// <summary>Gets the row after the last one. When it goes to the end, this is the largest number, so <see cref="Clamp"/> comes before a loop.</summary>
    public int RowEnd => GetEnd(Row, RowCount);

    /// <summary>Gets the column after the last one. When it goes to the end, this is the largest number, so <see cref="Clamp"/> comes before a loop.</summary>
    public int ColumnEnd => GetEnd(Column, ColumnCount);

    /// <summary>Gets whole rows.</summary>
    /// <param name="first">The first row.</param>
    /// <param name="count">The number of rows.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative.</exception>
    public static CellRange Rows(int first, int count) => new(first, 0, count, ToEnd);

    /// <summary>Gets whole columns.</summary>
    /// <param name="first">The first column.</param>
    /// <param name="count">The number of columns.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative.</exception>
    public static CellRange Columns(int first, int count) => new(0, first, ToEnd, count);

    /// <summary>Gets the smallest range with two cells in it.</summary>
    /// <param name="a">A corner.</param>
    /// <param name="b">The other corner.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A cell has a negative row or column.</exception>
    public static CellRange Between(CellPosition a, CellPosition b)
    {
        var (row, column) = (Math.Min(a.Row, b.Row), Math.Min(a.Column, b.Column));
        return new CellRange(row, column, Math.Max(a.Row, b.Row) - row + 1, Math.Max(a.Column, b.Column) - column + 1);
    }

    /// <summary>Gets whether a cell is in it.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>Whether it is.</returns>
    public bool Contains(CellPosition cell) => cell.Row >= Row && cell.Row < RowEnd && cell.Column >= Column && cell.Column < ColumnEnd;

    /// <summary>Gets whether all cells of another range are in it.</summary>
    /// <param name="other">The other range.</param>
    /// <returns>Whether they are.</returns>
    public bool Contains(CellRange other)
        => other.IsEmpty || (other.Row >= Row && other.RowEnd <= RowEnd && other.Column >= Column && other.ColumnEnd <= ColumnEnd);

    /// <summary>Gets the cells that are in both ranges.</summary>
    /// <param name="other">The other range.</param>
    /// <returns>The cells, or <see langword="null"/> when there are none.</returns>
    public CellRange? Intersect(CellRange other)
    {
        var (row, column) = (Math.Max(Row, other.Row), Math.Max(Column, other.Column));
        var (rowEnd, columnEnd) = (Math.Min(RowEnd, other.RowEnd), Math.Min(ColumnEnd, other.ColumnEnd));
        return row < rowEnd && column < columnEnd ? FromEnds(row, column, rowEnd, columnEnd) : null;
    }

    /// <summary>Gets the part of it that is there in a grid.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="columns">The columns.</param>
    /// <returns>The range. It is empty when nothing of it is there.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public CellRange Clamp(CellAxis rows, CellAxis columns)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        return Intersect(new CellRange(0, 0, rows.Count, columns.Count)) ?? default;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"rows {Describe(Row, RowCount)}, columns {Describe(Column, ColumnCount)}");

        static string Describe(int first, int count)
            => count == ToEnd ? string.Create(CultureInfo.InvariantCulture, $"{first}..") : string.Create(CultureInfo.InvariantCulture, $"{first}..{first + count - 1}");
    }

    /// <summary>Gets a range from its first cell and the row and the column after the last one. Those can be the largest number.</summary>
    internal static CellRange FromEnds(int row, int column, int rowEnd, int columnEnd)
        => new(row, column, rowEnd == int.MaxValue ? ToEnd : rowEnd - row, columnEnd == int.MaxValue ? ToEnd : columnEnd - column);

    private static int GetEnd(int first, int count) => count > int.MaxValue - first ? int.MaxValue : first + count;
}
