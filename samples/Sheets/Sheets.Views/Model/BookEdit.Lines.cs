// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Rows and columns that come and go. Sizes, looks, merged cells and all formulas of the document follow.</summary>
public sealed partial class BookEdit
{
    /// <summary>Gives a sheet empty rows or columns. They look like the line before them.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="isRow">Whether they are rows.</param>
    /// <param name="first">The number of the first new one.</param>
    /// <param name="count">How many.</param>
    /// <returns><see langword="null"/>, or why there is no room for them. Then nothing has changed.</returns>
    public string? InsertLines(Sheet sheet, bool isRow, int first, int count)
    {
        // A sheet always has the same number of lines, so the last ones go.
        var all = isRow ? Sheet.RowCount : Sheet.ColumnCount;
        var last = GetLines(isRow, all - count, count);
        if (count >= all || sheet.Cells.GetCells(last).Any(static pair => pair.Content.IsFilled) || sheet.Merges.Touches(last))
        {
            return isRow ? "The last rows of the sheet have something in them, so there is no room for more." : "The last columns of the sheet have something in them, so there is no room for more.";
        }

        Do(new LinesChange(sheet, isRow, first, count, isInsert: true));
        var frozen = isRow ? sheet.Frozen.Rows : sheet.Frozen.Columns;
        if (first < frozen)
        {
            Freeze(sheet, isRow ? sheet.Frozen with { Rows = frozen + count } : sheet.Frozen with { Columns = frozen + count });
        }

        if (first > 0)
        {
            TakeLooks(sheet, isRow, first, count);
        }

        Follow(sheet, isRow, (start, end) => (start >= first ? start + count : start, end > first ? end + count : end));
        return null;
    }

    /// <summary>Takes rows or columns away. A formula that reads only cells of them has an error then, and one that reads more reads the others.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="isRow">Whether they are rows.</param>
    /// <param name="first">The number of the first one.</param>
    /// <param name="count">How many.</param>
    public void RemoveLines(Sheet sheet, bool isRow, int first, int count)
    {
        var lines = GetLines(isRow, first, count);
        var merges = new List<CellRange>();
        sheet.Merges.FindIn(lines, merges);
        foreach (var merged in merges)
        {
            SetMerged(sheet, merged, isMerged: false);
        }

        var frozen = isRow ? sheet.Frozen.Rows : sheet.Frozen.Columns;
        if (first < frozen)
        {
            var left = frozen - Math.Min(count, frozen - first);
            Freeze(sheet, isRow ? sheet.Frozen with { Rows = left } : sheet.Frozen with { Columns = left });
        }

        Do(new LinesChange(sheet, isRow, first, count, isInsert: false));
        foreach (var merged in merges)
        {
            var (start, end) = isRow ? Shrink(merged.Row, merged.RowEnd) : Shrink(merged.Column, merged.ColumnEnd);
            if (end > start && (isRow ? new CellRange(start, merged.Column, end - start, merged.ColumnCount) : new CellRange(merged.Row, start, merged.RowCount, end - start)) is { IsOneCell: false } rest)
            {
                SetMerged(sheet, rest, isMerged: true);
            }
        }

        Follow(sheet, isRow, Shrink);

        (int Start, int End) Shrink(int start, int end) => (start < first ? start : Math.Max(first, start - count), end <= first ? end : Math.Max(first, end - count));
    }

    /// <summary>Brings rows or columns to another place. A formula goes on reading the same cells. A range in which they stay is the same one, and otherwise it reads what is between its ends then.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="isRow">Whether they are rows.</param>
    /// <param name="first">The number of the first one.</param>
    /// <param name="count">How many.</param>
    /// <param name="newIndex">The number of the first one after that.</param>
    public void MoveLines(Sheet sheet, bool isRow, int first, int count, int newIndex)
    {
        Do(new LinesMove(sheet, isRow, first, count, newIndex));
        Follow(sheet, isRow, (start, end) =>
        {
            if (start >= first && end <= first + count)
            {
                return (start + newIndex - first, end + newIndex - first);
            }

            if (start <= Math.Min(first, newIndex) && end >= Math.Max(first, newIndex) + count)
            {
                // They only change places in it.
                return (start, end);
            }

            // As if they went, and came back at another place.
            (start, end) = (start < first ? start : Math.Max(first, start - count), end <= first ? end : Math.Max(first, end - count));
            return (start >= newIndex ? start + count : start, end > newIndex ? end + count : end);
        });
    }

    private static CellRange GetLines(bool isRow, int first, int count) => isRow ? CellRange.Rows(first, count) : CellRange.Columns(first, count);

    /// <summary>Gives new lines the look of the one before them, without its borders.</summary>
    private void TakeLooks(Sheet sheet, bool isRow, int first, int count)
    {
        var looks = isRow ? sheet.RowLooks : sheet.ColumnLooks;
        var ofLine = looks.GetValueOrDefault(first - 1);
        var ofCells = sheet.Cells.GetCells(GetLines(isRow, first - 1, 1)).Where(static pair => pair.Content.Look is not null).Select(static pair => (pair.Cell, Look: pair.Content.Look! with { Edges = CellEdges.None })).ToArray();
        for (var i = 0; i < count; i++)
        {
            if (ofLine is not null)
            {
                Do(new LineLookChange(sheet, isRow, first + i, null, ofLine with { Edges = CellEdges.None }));
            }

            foreach (var (cell, look) in ofCells)
            {
                SetLook(sheet, isRow ? cell with { Row = first + i } : cell with { Column = first + i }, look);
            }
        }
    }

    /// <summary>Lets all formulas and charts read the same cells as before.</summary>
    /// <param name="sheet">The sheet whose lines have another number.</param>
    /// <param name="isRow">Whether these are its rows.</param>
    /// <param name="map">Gets where a range of lines is now. It is empty when nothing is left of it.</param>
    private void Follow(Sheet sheet, bool isRow, Func<int, int, (int Start, int End)> map)
    {
        foreach (var other in _book.Sheets)
        {
            foreach (var (cell, content) in other.Cells.GetCells(CellRange.All).Where(static pair => pair.Content.Formula is not null).ToArray())
            {
                var formula = content.Formula!.Rewrite(reference => FollowOne(reference, other));
                if (!ReferenceEquals(formula, content.Formula))
                {
                    Set(other, cell, default, formula);
                }
            }
        }

        foreach (var chart in sheet.ChartList.ToArray())
        {
            if (FollowRange(chart.Data) is { } data && FollowRange(chart.Place) is { } place)
            {
                SetChart(chart, data, place);
            }
            else
            {
                // Its numbers have gone, or all cells below it.
                RemoveChart(sheet, chart);
            }
        }

        CellRange? FollowRange(CellRange range)
        {
            if (isRow ? range.IsWholeColumns : range.IsWholeRows)
            {
                return range;
            }

            var (start, end) = isRow ? map(range.Row, range.RowEnd) : map(range.Column, range.ColumnEnd);
            end = Math.Min(end, isRow ? Sheet.RowCount : Sheet.ColumnCount);
            return end <= start ? null : isRow ? new CellRange(start, range.Column, end - start, range.ColumnCount) : new CellRange(range.Row, start, range.RowCount, end - start);
        }

        string? FollowOne(FormulaReference reference, Sheet own)
        {
            return !ReferenceEquals(_book.FindSheet(reference.Sheet, own), sheet) ? reference.ToString()
                : FollowRange(reference.Range) is not { } range ? null
                : range == reference.Range ? reference.ToString()
                : reference.WithRange(range).ToString();
        }
    }

    /// <summary>Lines at another place, with what is in them.</summary>
    private sealed class LinesMove(Sheet sheet, bool isRow, int first, int count, int newIndex) : IBookChange
    {
        public void Redo(BookEdit edit) => Move(edit, first, newIndex);

        public void Undo(BookEdit edit) => Move(edit, newIndex, first);

        private void Move(BookEdit edit, int from, int to)
        {
            (isRow ? sheet.Rows : sheet.Columns).Move(from, count, to);
            var (low, end) = (Math.Min(from, to), Math.Max(from, to) + count);
            var moved = sheet.Cells.GetCells(GetLines(isRow, low, end - low)).Select(static pair => (pair.Cell, Content: new CellContent(pair.Content.Value, pair.Content.Formula, pair.Content.Look))).ToArray();
            foreach (var (cell, _) in moved)
            {
                sheet.Cells.Set(cell, default);
            }

            foreach (var (cell, content) in moved)
            {
                sheet.Cells.Set(isRow ? cell with { Row = GetNew(cell.Row) } : cell with { Column = GetNew(cell.Column) }, content);
            }

            var looks = isRow ? sheet.RowLooks : sheet.ColumnLooks;
            var ofLines = looks.Where(pair => pair.Key >= low && pair.Key < end).ToArray();
            foreach (var (line, _) in ofLines)
            {
                looks.Remove(line);
            }

            foreach (var (line, look) in ofLines)
            {
                looks[GetNew(line)] = look;
            }

            edit.Rebuild();
            sheet.Tell(CellRange.All);

            int GetNew(int line) => line >= from && line < from + count ? line + to - from : to > from ? line - count : line + count;
        }
    }

    /// <summary>Lines that come or go, with what is in them.</summary>
    private sealed class LinesChange(Sheet sheet, bool isRow, int first, int count, bool isInsert) : IBookChange
    {
        // What has gone, for the way back: the lines that were deleted, or the last ones of the sheet. Those are empty, and can have a look.
        private CellAxisPart? _gone;
        private (CellPosition Cell, CellContent Content)[] _cells = [];
        private (int Line, CellLook Look)[] _looks = [];

        private CellAxis Axis => isRow ? sheet.Rows : sheet.Columns;

        public void Redo(BookEdit edit) => Do(edit, isInsert);

        public void Undo(BookEdit edit) => Do(edit, !isInsert);

        private void Do(BookEdit edit, bool comes)
        {
            var axis = Axis;
            var (gone, known) = (axis.Remove(comes ? axis.Count - count : first, count), _gone);
            _gone = gone;
            var to = comes ? first : axis.Count;
            if (known is null)
            {
                axis.Insert(to, count);
            }
            else
            {
                axis.Insert(to, known);
            }

            MoveCells(comes);
            MoveLooks(comes);
            edit.Rebuild();
            sheet.Tell(CellRange.All);
        }

        private void MoveCells(bool comes)
        {
            var back = _cells;
            var moved = sheet.Cells.GetCells(GetLines(isRow, first, Axis.Count - first)).Select(static pair => (pair.Cell, Content: new CellContent(pair.Content.Value, pair.Content.Formula, pair.Content.Look))).ToArray();
            foreach (var (cell, _) in moved)
            {
                sheet.Cells.Set(cell, default);
            }

            _cells = [.. moved.Where(pair => Goes(GetLine(pair.Cell), comes))];
            foreach (var (cell, content) in moved)
            {
                if (!Goes(GetLine(cell), comes))
                {
                    var by = comes ? count : -count;
                    sheet.Cells.Set(isRow ? cell with { Row = cell.Row + by } : cell with { Column = cell.Column + by }, content);
                }
            }

            foreach (var (cell, content) in back)
            {
                sheet.Cells.Set(cell, content);
            }
        }

        private void MoveLooks(bool comes)
        {
            var looks = isRow ? sheet.RowLooks : sheet.ColumnLooks;
            var back = _looks;
            var moved = looks.Where(pair => pair.Key >= first).Select(static pair => (Line: pair.Key, Look: pair.Value)).ToArray();
            foreach (var (line, _) in moved)
            {
                looks.Remove(line);
            }

            _looks = [.. moved.Where(pair => Goes(pair.Line, comes))];
            foreach (var (line, look) in moved)
            {
                if (!Goes(line, comes))
                {
                    looks[line + (comes ? count : -count)] = look;
                }
            }

            foreach (var (line, look) in back)
            {
                looks[line] = look;
            }
        }

        private bool Goes(int line, bool comes) => comes ? line >= Axis.Count - count : line < first + count;

        private int GetLine(CellPosition cell) => isRow ? cell.Row : cell.Column;
    }
}
