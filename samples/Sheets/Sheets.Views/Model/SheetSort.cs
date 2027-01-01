// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Puts the rows of a range in order. The grid knows nothing of it: in a sheet, the order is a part of the document.</summary>
internal static class SheetSort
{
    /// <summary>Finds what belongs together around a cell: as far as rows and columns with something in them go.</summary>
    public static CellRange FindRegion(Sheet sheet, CellPosition cell)
    {
        var (top, left, bottom, right) = (cell.Row, cell.Column, cell.Row + 1, cell.Column + 1);
        for (var grows = true; grows;)
        {
            grows = false;
            while (bottom < Sheet.RowCount && HasContent(new CellRange(bottom, left, 1, right - left)))
            {
                (bottom, grows) = (bottom + 1, true);
            }

            while (right < Sheet.ColumnCount && HasContent(new CellRange(top, right, bottom - top, 1)))
            {
                (right, grows) = (right + 1, true);
            }

            while (top > 0 && HasContent(new CellRange(top - 1, left, 1, right - left)))
            {
                (top, grows) = (top - 1, true);
            }

            while (left > 0 && HasContent(new CellRange(top, left - 1, bottom - top, 1)))
            {
                (left, grows) = (left - 1, true);
            }
        }

        return new CellRange(top, left, bottom - top, right - left);

        bool HasContent(CellRange range) => sheet.Cells.GetCells(range).Any(static pair => pair.Content.IsFilled);
    }

    /// <summary>Gets the rows of a range without those at the top that are titles: rows of texts, with one above a column of numbers or days.</summary>
    public static CellRange WithoutTitles(Sheet sheet, CellRange range)
    {
        var numbers = sheet.Cells.GetCells(range).Where(static pair => pair.Content.Value.Kind == CellValueKind.Number).Select(static pair => pair.Cell.Column).ToHashSet();
        var titles = 0;
        while (titles < range.RowCount && IsTitle(range.Row + titles))
        {
            titles++;
        }

        return new CellRange(range.Row + titles, range.Column, range.RowCount - titles, range.ColumnCount);

        bool IsTitle(int row)
        {
            var cells = sheet.Cells.GetCells(new CellRange(row, range.Column, 1, range.ColumnCount)).Where(static pair => pair.Content.IsFilled).ToArray();
            return cells.All(static pair => pair.Content.Value.Kind == CellValueKind.Text) && cells.Any(pair => numbers.Contains(pair.Cell.Column));
        }
    }

    /// <summary>Puts the rows of a range in the order of one of its columns. Equal ones stay as they are, and empty ones go to the end.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="range">The cells, without titles.</param>
    /// <param name="column">The column that says the order.</param>
    /// <param name="isDescending">Whether the largest comes first.</param>
    /// <returns><see langword="null"/>, or why this is not possible.</returns>
    public static string? Sort(Sheet sheet, CellRange range, int column, bool isDescending)
    {
        if (sheet.Merges.Touches(range))
        {
            return "Some of these cells are merged, and their rows cannot get another order. Split them first.";
        }

        var compare = CultureInfo.CurrentCulture.CompareInfo;
        var order = Enumerable.Range(range.Row, range.RowCount).Select(row => (Row: row, Value: sheet.GetValue(new CellPosition(row, column)))).ToArray();
        var sorted = order.OrderBy(static one => one.Value.IsEmpty).ThenBy(static one => one.Value, Comparer<CellValue>.Create((a, b) => (isDescending ? -1 : 1) * Compare(a, b))).ToArray();
        using var edit = sheet.Book.Edit("Sort");
        edit.Place = (sheet, range);
        var rows = sorted.Select(one => Enumerable.Range(range.Column, range.ColumnCount).Select(at => sheet.GetContent(new CellPosition(one.Row, at))).ToArray()).ToArray();
        for (var i = 0; i < rows.Length; i++)
        {
            for (var j = 0; j < range.ColumnCount; j++)
            {
                var (cell, content) = (new CellPosition(range.Row + i, range.Column + j), rows[i][j]);

                // Lines belong to the place, all else goes along. A formula reads its own row in the new place too.
                var place = sheet.GetLook(cell);
                var look = content.Look ?? (place.Edges == CellEdges.None ? null : CellLook.Default);
                edit.Set(sheet, cell, new CellContent(content.Value, content.Formula?.Shift(cell.Row - sorted[i].Row, 0), look is null ? null : look with { Edges = place.Edges, Line = place.Line }));
            }
        }

        edit.Commit();
        return null;

        int Compare(CellValue a, CellValue b)
        {
            var kinds = GetRank(a.Kind).CompareTo(GetRank(b.Kind));
            return kinds != 0 ? kinds : a.Kind switch
            {
                CellValueKind.Text => compare.Compare(a.Text, b.Text, CompareOptions.IgnoreCase),
                CellValueKind.Error => 0,
                _ => a.Number.CompareTo(b.Number),
            };
        }

        static int GetRank(CellValueKind kind) => kind switch { CellValueKind.Number => 0, CellValueKind.Text => 1, CellValueKind.Truth => 2, _ => 3 };
    }
}
