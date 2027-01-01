// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Something that a step has changed, which goes back and forth.</summary>
internal interface IBookChange
{
    /// <summary>Does it again.</summary>
    void Redo(BookEdit edit);

    /// <summary>Takes it back.</summary>
    void Undo(BookEdit edit);
}

/// <summary>
/// One step of somebody. Each method changes the document at once, and <see cref="Commit"/> calculates what depends on it and gives the step to the history. Who does not commit takes everything back.
/// </summary>
public sealed partial class BookEdit : IDisposable
{
    private readonly Workbook _book;
    private readonly List<IBookChange> _changes = [];
    private readonly HashSet<SheetPlace> _touched = [];
    private bool _needsRebuild;
    private bool _isDone;

    internal BookEdit(Workbook book, string name) => (_book, Name) = (book, name);

    /// <summary>Gets what it does.</summary>
    public string Name { get; }

    /// <summary>Gets or sets where it happens: the sheet and the cells that are shown when it is taken back.</summary>
    public (Sheet Sheet, CellRange Range)? Place { get; set; }

    internal IReadOnlyList<IBookChange> Changes => _changes;

    /// <summary>Gives a cell another content.</summary>
    public void Set(Sheet sheet, CellPosition cell, CellContent content)
    {
        var before = sheet.GetContent(cell);
        if (before != content)
        {
            Do(new ContentChange(sheet, cell, before, content));
        }
    }

    /// <summary>Gives a cell another value or formula. Its look stays.</summary>
    public void Set(Sheet sheet, CellPosition cell, CellValue value, Formula? formula = null)
        => Set(sheet, cell, new CellContent(formula is null ? value : default, formula, sheet.Cells.Find(cell)?.Look));

    /// <summary>Gives a cell a look of its own.</summary>
    public void SetLook(Sheet sheet, CellPosition cell, CellLook? look) => Set(sheet, cell, sheet.GetContent(cell) with { Look = look });

    /// <summary>Changes how cells look. A whole column or row costs as much as one cell, and what is written there later looks the same.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="range">The cells.</param>
    /// <param name="change">Gets the new look from the old one.</param>
    public void ChangeLook(Sheet sheet, CellRange range, Func<CellPosition, CellLook, CellLook> change)
    {
        // Equal looks are one object.
        var shared = new Dictionary<CellLook, CellLook>();
        if (range.IsWholeColumns)
        {
            var columns = range.Clamp(sheet.Rows, sheet.Columns);
            for (var column = columns.Column; column < columns.ColumnEnd; column++)
            {
                var old = sheet.ColumnLooks.GetValueOrDefault(column);
                Do(new LineLookChange(sheet, false, column, old, Share(change(new CellPosition(0, column), old ?? CellLook.Default))));

                // Where a row has a look, it goes before the one of the column.
                foreach (var (row, look) in sheet.RowLooks.ToArray())
                {
                    var cell = new CellPosition(row, column);
                    if (sheet.Cells.Find(cell)?.Look is null)
                    {
                        SetLook(sheet, cell, Share(change(cell, look)));
                    }
                }
            }
        }
        else if (range.IsWholeRows)
        {
            var rows = range.Clamp(sheet.Rows, sheet.Columns);
            for (var row = rows.Row; row < rows.RowEnd; row++)
            {
                var old = sheet.RowLooks.GetValueOrDefault(row);
                if (old is null)
                {
                    foreach (var (column, look) in sheet.ColumnLooks.ToArray())
                    {
                        var cell = new CellPosition(row, column);
                        if (sheet.Cells.Find(cell)?.Look is null)
                        {
                            SetLook(sheet, cell, Share(look));
                        }
                    }
                }

                Do(new LineLookChange(sheet, true, row, old, Share(change(new CellPosition(row, 0), old ?? CellLook.Default))));
            }
        }
        else
        {
            for (var row = range.Row; row < range.RowEnd; row++)
            {
                for (var column = range.Column; column < range.ColumnEnd; column++)
                {
                    var cell = new CellPosition(row, column);
                    SetLook(sheet, cell, Share(change(cell, sheet.GetLook(cell))));
                }
            }

            return;
        }

        foreach (var (cell, content) in sheet.Cells.GetCells(range).ToArray())
        {
            if (content.Look is { } own)
            {
                SetLook(sheet, cell, Share(change(cell, own)));
            }
        }

        CellLook Share(CellLook look)
        {
            if (!shared.TryGetValue(look, out var known))
            {
                shared.Add(look, known = look);
            }

            return known;
        }
    }

    /// <summary>Gives rows or columns another size.</summary>
    public void SetSize(CellAxis axis, int first, int count, double size) => Do(new SizeChange(axis, first, [.. Enumerable.Range(first, count).Select(axis.GetSize)], size));

    /// <summary>Adds a sheet.</summary>
    public Sheet AddSheet(string name, SheetColor color, int index)
    {
        var sheet = new Sheet(_book, name, color);
        AddSheet(sheet, index);
        return sheet;
    }

    /// <summary>Adds a sheet that has its cells already. They need no step of their own.</summary>
    internal void AddSheet(Sheet sheet, int index) => Do(new SheetListChange(sheet, index, isAdded: true));

    /// <summary>Gives the tab of a sheet another color.</summary>
    public void SetColor(Sheet sheet, SheetColor color)
    {
        if (sheet.Color != color)
        {
            Do(new ColorChange(sheet, sheet.Color, color));
        }
    }

    /// <summary>Takes a sheet away. Formulas that read it have an error then.</summary>
    public void RemoveSheet(Sheet sheet) => Do(new SheetListChange(sheet, _book.SheetList.IndexOf(sheet), isAdded: false));

    /// <summary>Gives a sheet another name. All formulas follow.</summary>
    public void Rename(Sheet sheet, string name)
    {
        var old = sheet.ToString();
        foreach (var other in _book.Sheets)
        {
            foreach (var (cell, content) in other.Cells.GetCells(CellRange.All).Where(static pair => pair.Content.Formula is not null).ToArray())
            {
                var formula = content.Formula!.Rewrite(reference => string.Equals(reference.Sheet, old, StringComparison.OrdinalIgnoreCase) ? (reference with { Sheet = name }).ToString() : reference.ToString());
                if (!ReferenceEquals(formula, content.Formula))
                {
                    Set(other, cell, default, formula);
                }
            }
        }

        Do(new NameChange(sheet, old, name));
    }

    /// <summary>Merges cells to one, or makes single ones of them again.</summary>
    public void SetMerged(Sheet sheet, CellRange range, bool isMerged) => Do(new MergeChange(sheet, range, isMerged));

    /// <summary>Puts a chart on a sheet.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="data">The cells with its numbers.</param>
    /// <param name="place">The cells below it.</param>
    public SheetChart AddChart(Sheet sheet, CellRange data, CellRange place)
    {
        var chart = new SheetChart(data, place);
        Do(new ChartListChange(sheet, chart, sheet.ChartList.Count, isAdded: true));
        return chart;
    }

    /// <summary>Takes a chart away.</summary>
    public void RemoveChart(Sheet sheet, SheetChart chart) => Do(new ChartListChange(sheet, chart, sheet.ChartList.IndexOf(chart), isAdded: false));

    /// <summary>Puts a chart above other cells.</summary>
    public void MoveChart(SheetChart chart, CellRange place) => SetChart(chart, chart.Data, place);

    /// <summary>Lets rows and columns stay while the others scroll.</summary>
    public void Freeze(Sheet sheet, CellPanes frozen) => Do(new FrozenChange(sheet, sheet.Frozen, frozen));

    /// <summary>Calculates, and gives the step to the history when something has changed.</summary>
    /// <returns>Whether something has.</returns>
    public bool Commit()
    {
        _isDone = true;
        if (_changes.Count == 0)
        {
            return false;
        }

        Calculate();
        _book.History.Push(this);
        return true;
    }

    /// <summary>Takes everything back when it was not committed.</summary>
    public void Dispose()
    {
        if (!_isDone)
        {
            _isDone = true;
            GoBack();
        }
    }

    internal void GoBack()
    {
        for (var i = _changes.Count - 1; i >= 0; i--)
        {
            _changes[i].Undo(this);
        }

        Calculate();
    }

    internal void GoForth()
    {
        foreach (var change in _changes)
        {
            change.Redo(this);
        }

        Calculate();
    }

    /// <summary>Writes a content, and tells the calculation of it.</summary>
    internal void Write(Sheet sheet, CellPosition cell, in CellContent content)
    {
        var place = new SheetPlace(sheet, cell);
        if (!_needsRebuild && sheet.Cells.Find(cell)?.Formula is { } old)
        {
            _book.Calculator.Remove(place, old);
        }

        sheet.Cells.Set(cell, content);
        if (!_needsRebuild && content.Formula is { } formula)
        {
            _book.Calculator.Add(place, formula);
        }

        _touched.Add(place);
    }

    /// <summary>Looks at all formulas again at the end, because a sheet has come, gone, or has another name.</summary>
    internal void Rebuild() => _needsRebuild = true;

    private void SetChart(SheetChart chart, CellRange data, CellRange place)
    {
        if (chart.Ranges != (data, place))
        {
            Do(new ChartChange(chart, chart.Ranges, (data, place)));
        }
    }

    private void Do(IBookChange change)
    {
        change.Redo(this);
        _changes.Add(change);
    }

    private void Calculate()
    {
        foreach (var (sheet, cell) in _touched)
        {
            sheet.Tell(new CellRange(cell));
        }

        if (_needsRebuild)
        {
            _book.Calculator.Rebuild();
        }
        else
        {
            _book.Calculator.Run(_touched);
        }

        _touched.Clear();
        _needsRebuild = false;
    }

    private sealed class ContentChange(Sheet sheet, CellPosition cell, CellContent before, CellContent after) : IBookChange
    {
        public void Redo(BookEdit edit) => edit.Write(sheet, cell, after);

        public void Undo(BookEdit edit) => edit.Write(sheet, cell, before);
    }

    private sealed class LineLookChange(Sheet sheet, bool isRow, int line, CellLook? before, CellLook after) : IBookChange
    {
        public void Redo(BookEdit edit) => Set(after);

        public void Undo(BookEdit edit) => Set(before);

        private void Set(CellLook? look)
        {
            var looks = isRow ? sheet.RowLooks : sheet.ColumnLooks;
            if (look is null || look == CellLook.Default)
            {
                looks.Remove(line);
            }
            else
            {
                looks[line] = look;
            }

            sheet.Tell(isRow ? CellRange.Rows(line, 1) : CellRange.Columns(line, 1));
        }
    }

    private sealed class SizeChange(CellAxis axis, int first, double[] before, double size) : IBookChange
    {
        private readonly bool[] _hadOwn = [.. Enumerable.Range(first, before.Length).Select(axis.HasOwnSize)];

        public void Redo(BookEdit edit) => axis.SetSize(first, before.Length, size);

        public void Undo(BookEdit edit)
        {
            for (var i = 0; i < before.Length; i++)
            {
                if (_hadOwn[i])
                {
                    axis.SetSize(first + i, 1, before[i]);
                }
                else
                {
                    axis.ResetSize(first + i, 1);
                }
            }
        }
    }

    private sealed class SheetListChange(Sheet sheet, int index, bool isAdded) : IBookChange
    {
        public void Redo(BookEdit edit) => Set(edit, isAdded);

        public void Undo(BookEdit edit) => Set(edit, !isAdded);

        private void Set(BookEdit edit, bool isThere)
        {
            if (isThere)
            {
                edit._book.SheetList.Insert(index, sheet);
            }
            else
            {
                edit._book.SheetList.RemoveAt(index);
            }

            edit.Rebuild();
        }
    }

    private sealed class NameChange(Sheet sheet, string before, string after) : IBookChange
    {
        public void Redo(BookEdit edit) => Set(edit, after);

        public void Undo(BookEdit edit) => Set(edit, before);

        private void Set(BookEdit edit, string name)
        {
            sheet.SetName(name);
            edit.Rebuild();
        }
    }

    private sealed class ChartListChange(Sheet sheet, SheetChart chart, int index, bool isAdded) : IBookChange
    {
        public void Redo(BookEdit edit) => Set(isAdded);

        public void Undo(BookEdit edit) => Set(!isAdded);

        private void Set(bool isThere)
        {
            if (isThere)
            {
                sheet.ChartList.Insert(index, chart);
            }
            else
            {
                sheet.ChartList.RemoveAt(index);
            }
        }
    }

    private sealed class ChartChange(SheetChart chart, (CellRange, CellRange) before, (CellRange, CellRange) after) : IBookChange
    {
        public void Redo(BookEdit edit) => chart.Ranges = after;

        public void Undo(BookEdit edit) => chart.Ranges = before;
    }

    private sealed class ColorChange(Sheet sheet, SheetColor before, SheetColor after) : IBookChange
    {
        public void Redo(BookEdit edit) => sheet.SetColor(after);

        public void Undo(BookEdit edit) => sheet.SetColor(before);
    }

    private sealed class MergeChange(Sheet sheet, CellRange range, bool isMerged) : IBookChange
    {
        public void Redo(BookEdit edit) => Set(isMerged);

        public void Undo(BookEdit edit) => Set(!isMerged);

        private void Set(bool isThere)
        {
            if (isThere)
            {
                sheet.Merges.Add(range);
            }
            else
            {
                sheet.Merges.Remove(range);
            }

            sheet.Tell(range);
        }
    }

    private sealed class FrozenChange(Sheet sheet, CellPanes before, CellPanes after) : IBookChange
    {
        public void Redo(BookEdit edit) => sheet.SetFrozen(after);

        public void Undo(BookEdit edit) => sheet.SetFrozen(before);
    }
}
