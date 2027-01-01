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
        var byValue = Comparer<CellValue>.Create((a, b) => (isDescending ? -1 : 1) * Compare(a, b));

        // Only cells that are there are looked at, so a sheet with little in it is sorted at once, however large it is.
        var keys = sheet.Cells.GetCells(new CellRange(range.Row, column, range.RowCount, 1)).Where(static pair => !pair.Content.Value.IsEmpty).OrderBy(static pair => pair.Cell.Row).Select(static pair => (pair.Cell.Row, pair.Content.Value)).ToArray();
        var hasKey = keys.Select(static key => key.Row).ToHashSet();
        int[] order = [.. keys.OrderBy(static key => key.Value, byValue).Select(static key => key.Row), .. Enumerable.Range(range.Row, range.RowCount).Where(row => !hasKey.Contains(row))];
        var rows = sheet.Cells.GetCells(range).GroupBy(static pair => pair.Cell.Row).ToDictionary(static row => row.Key, row => row.ToDictionary(static pair => pair.Cell.Column, pair => sheet.GetContent(pair.Cell)));
        using var edit = sheet.Book.Edit("Sort");
        edit.Place = (sheet, range);
        for (var i = 0; i < order.Length; i++)
        {
            var (from, to) = (order[i], range.Row + i);
            var (coming, going) = (rows.GetValueOrDefault(from), rows.GetValueOrDefault(to));

            // A row can have a look for all its cells, also for those with nothing in them.
            var hasOtherLook = sheet.RowLooks.GetValueOrDefault(from) != sheet.RowLooks.GetValueOrDefault(to);
            if (from == to || (!hasOtherLook && (coming ?? going) is null))
            {
                continue;
            }

            var columns = hasOtherLook ? Enumerable.Range(range.Column, range.ColumnCount) : (coming?.Keys.AsEnumerable() ?? []).Union(going?.Keys.AsEnumerable() ?? []);
            foreach (var at in columns)
            {
                var content = coming?.GetValueOrDefault(at) ?? default;
                var (cell, origin) = (new CellPosition(to, at), new CellPosition(from, at));

                // Lines belong to the place, all else goes along, also what the cell has from its row or its column. A formula reads its own row in the new place too.
                var place = sheet.GetLook(cell);
                var look = (content.Look ?? sheet.GetLook(origin, null)) with { Edges = place.Edges, Line = place.Line };
                edit.Set(sheet, cell, new CellContent(content.Value, content.Formula?.Shift(to - from, 0), look == sheet.GetLook(cell, null) ? null : look));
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
