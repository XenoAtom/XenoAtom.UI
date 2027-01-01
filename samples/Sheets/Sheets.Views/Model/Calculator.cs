// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Knows which formula reads which cells, and calculates those that a change reaches, each once and in the right order.</summary>
internal sealed class Calculator(Workbook book)
{
    // Formulas that read one cell. Most do, so they are found at once.
    private readonly Dictionary<SheetPlace, List<SheetPlace>> _readers = [];
    private readonly Dictionary<Sheet, RangeReaders> _rangeReaders = [];
    private readonly HashSet<SheetPlace> _volatile = [];
    private readonly Stack<SheetPlace> _stack = [];

    /// <summary>Gets how many formulas the last run has calculated.</summary>
    public int LastCount { get; private set; }

    public void Add(SheetPlace place, Formula formula)
    {
        if (formula.IsVolatile)
        {
            _volatile.Add(place);
        }

        foreach (var reference in formula.Reads)
        {
            if (book.FindSheet(reference.Sheet, place.Sheet) is not { } sheet)
            {
                continue;
            }

            if (reference.Range.IsOneCell)
            {
                var read = new SheetPlace(sheet, reference.Range.Start);
                if (!_readers.TryGetValue(read, out var readers))
                {
                    _readers.Add(read, readers = new List<SheetPlace>(1));
                }

                readers.Add(place);
            }
            else
            {
                if (!_rangeReaders.TryGetValue(sheet, out var readers))
                {
                    _rangeReaders.Add(sheet, readers = new RangeReaders());
                }

                readers.Add(reference.Range, place);
            }
        }
    }

    public void Remove(SheetPlace place, Formula formula)
    {
        _volatile.Remove(place);
        foreach (var reference in formula.Reads)
        {
            if (book.FindSheet(reference.Sheet, place.Sheet) is not { } sheet)
            {
                continue;
            }

            if (!reference.Range.IsOneCell)
            {
                _rangeReaders.GetValueOrDefault(sheet)?.Remove(reference.Range, place);
                continue;
            }

            var read = new SheetPlace(sheet, reference.Range.Start);
            if (_readers.TryGetValue(read, out var readers) && readers.Remove(place) && readers.Count == 0)
            {
                _readers.Remove(read);
            }
        }
    }

    /// <summary>Forgets everything and looks at all formulas again, such as after another name of a sheet. All of them are calculated.</summary>
    public void Rebuild()
    {
        _readers.Clear();
        _rangeReaders.Clear();
        _volatile.Clear();
        var all = new List<SheetPlace>();
        foreach (var sheet in book.Sheets)
        {
            foreach (var (cell, content) in sheet.Cells.GetCells(CellRange.All))
            {
                if (content.Formula is { } formula)
                {
                    Add(new SheetPlace(sheet, cell), formula);
                    all.Add(new SheetPlace(sheet, cell));
                }
            }
        }

        Run(all);
    }

    /// <summary>Calculates the formulas that have another result every day.</summary>
    public void RunVolatile() => Run([.. _volatile]);

    /// <summary>Calculates what depends on some cells, and themselves.</summary>
    /// <param name="changed">The cells that are others now.</param>
    public void Run(IReadOnlyCollection<SheetPlace> changed)
    {
        LastCount = 0;
        var waiting = Mark(changed);
        foreach (var place in waiting)
        {
            Calculate(place);
        }
    }

    /// <summary>Marks all formulas that read one of the cells, directly or through others.</summary>
    private List<SheetPlace> Mark(IReadOnlyCollection<SheetPlace> changed)
    {
        var waiting = new List<SheetPlace>();
        var open = new Stack<SheetPlace>();
        foreach (var place in changed)
        {
            MarkOne(place);
            open.Push(place);
        }

        var readers = new List<SheetPlace>();
        while (open.TryPop(out var place))
        {
            readers.Clear();
            if (_readers.TryGetValue(place, out var direct))
            {
                readers.AddRange(direct);
            }

            _rangeReaders.GetValueOrDefault(place.Sheet)?.Find(place.Cell, readers);
            foreach (var reader in readers)
            {
                if (MarkOne(reader))
                {
                    open.Push(reader);
                }
            }
        }

        return waiting;

        bool MarkOne(SheetPlace place)
        {
            if (place.Sheet.Cells.Find(place.Cell) is not { Formula: not null, Work: CellWork.Done } cell)
            {
                return false;
            }

            cell.Work = CellWork.Waits;
            waiting.Add(place);
            return true;
        }
    }

    /// <summary>Calculates a formula after those that it reads. A long chain, such as a balance over thousands of rows, needs no deep stack.</summary>
    private void Calculate(SheetPlace first)
    {
        _stack.Push(first);
        while (_stack.TryPeek(out var place))
        {
            var cell = place.Sheet.Cells.Find(place.Cell)!;
            if (cell.Work == CellWork.Waits)
            {
                cell.Work = CellWork.Runs;
                if (PushRead(place, cell.Formula!))
                {
                    continue;
                }
            }

            _stack.Pop();
            if (cell.Work == CellWork.Runs)
            {
                LastCount++;
                SetValue(place, cell, cell.Formula!.Evaluate(new Reader(book, place.Sheet)));
            }
        }
    }

    /// <summary>Puts the cells on the stack that have to be calculated before a formula.</summary>
    /// <returns>Whether there are some.</returns>
    private bool PushRead(SheetPlace place, Formula formula)
    {
        var count = _stack.Count;
        foreach (var reference in formula.Reads)
        {
            if (book.FindSheet(reference.Sheet, place.Sheet) is not { } sheet)
            {
                continue;
            }

            if (reference.Range.IsOneCell)
            {
                if (sheet.Cells.Find(reference.Range.Start) is { } cell && !Push(new SheetPlace(sheet, reference.Range.Start), cell))
                {
                    return true;
                }

                continue;
            }

            foreach (var (at, cell) in sheet.Cells.GetCells(reference.Range))
            {
                if (!Push(new SheetPlace(sheet, at), cell))
                {
                    return true;
                }
            }
        }

        return _stack.Count > count;

        // Gets false when the way around is closed. Then all cells of it have their value, which is the error.
        bool Push(SheetPlace read, SheetCell cell)
        {
            if (cell.Work == CellWork.Waits)
            {
                _stack.Push(read);
            }
            else if (cell.Work == CellWork.Runs)
            {
                CloseCircle(read, place);
                return false;
            }

            return true;
        }
    }

    private void CloseCircle(SheetPlace first, SheetPlace last)
    {
        // Those that run are the way from the first one to this one. The others on the stack only wait.
        var circle = new List<SheetPlace>();
        foreach (var place in _stack)
        {
            if (place.Sheet.Cells.Find(place.Cell)!.Work == CellWork.Runs && !circle.Contains(place))
            {
                circle.Add(place);
                if (place == first)
                {
                    break;
                }
            }
        }

        circle.Reverse();
        var names = circle.Append(first).Select(place => place.Sheet == last.Sheet ? CellName.Of(place.Cell) : $"{CellName.OfSheet(place.Sheet.ToString())}!{CellName.Of(place.Cell)}").ToList();
        var path = names.Count <= 8 ? string.Join(" \u2192 ", names) : $"{string.Join(" \u2192 ", names.Take(6))} \u2192 \u2026 \u2192 {names[^1]}";
        var error = CellError.Circle(path);
        foreach (var place in circle)
        {
            SetValue(place, place.Sheet.Cells.Find(place.Cell)!, error);
        }
    }

    private static void SetValue(SheetPlace place, SheetCell cell, CellValue value)
    {
        cell.Work = CellWork.Done;
        if (cell.Value != value)
        {
            cell.Value = value;
            place.Sheet.Tell(new CellRange(place.Cell));
        }
    }

    /// <summary>What a formula of one sheet reads.</summary>
    private sealed class Reader(Workbook book, Sheet own) : IFormulaCells
    {
        public DateOnly Today => book.Today;

        public CellValue GetValue(string? sheet, CellPosition cell)
            => book.FindSheet(sheet, own) is not { } found ? CellError.NoSheet(sheet!) : cell.Row >= Sheet.RowCount || cell.Column >= Sheet.ColumnCount ? CellError.Reference : found.GetValue(cell);

        public IEnumerable<(CellPosition Cell, CellValue Value)> GetValues(string? sheet, CellRange range)
            => book.FindSheet(sheet, own) is { } found ? found.Cells.GetCells(range).Where(static pair => pair.Content.IsFilled).Select(static pair => (pair.Cell, pair.Content.Value)) : [];

        public CellError? FindError(string? sheet, CellRange range)
            => book.FindSheet(sheet, own) is null ? CellError.NoSheet(sheet!)
                : (range.RowCount != CellRange.ToEnd && range.RowEnd > Sheet.RowCount) || (range.ColumnCount != CellRange.ToEnd && range.ColumnEnd > Sheet.ColumnCount) ? CellError.Reference
                : null;
    }

    /// <summary>The formulas that read ranges of one sheet. Ranges that are not too large are found by where they are, and only the others are asked one by one.</summary>
    private sealed class RangeReaders
    {
        private const int PartRows = 64;
        private const int MostParts = 64;

        private readonly Dictionary<(int RowPart, int Column), List<(CellRange Range, SheetPlace Reader)>> _small = [];
        private readonly List<(CellRange Range, SheetPlace Reader)> _large = [];

        public void Add(CellRange range, SheetPlace reader)
        {
            foreach (var list in GetLists(range))
            {
                list.Add((range, reader));
            }
        }

        public void Remove(CellRange range, SheetPlace reader)
        {
            foreach (var list in GetLists(range))
            {
                list.Remove((range, reader));
            }
        }

        public void Find(CellPosition cell, List<SheetPlace> readers)
        {
            if (_small.TryGetValue((cell.Row / PartRows, cell.Column), out var small))
            {
                Find(small);
            }

            Find(_large);

            void Find(List<(CellRange Range, SheetPlace Reader)> list)
            {
                foreach (var (range, reader) in list)
                {
                    if (range.Contains(cell))
                    {
                        readers.Add(reader);
                    }
                }
            }
        }

        private IEnumerable<List<(CellRange Range, SheetPlace Reader)>> GetLists(CellRange range)
        {
            var (first, last) = (range.Row / PartRows, (range.RowEnd - 1) / PartRows);
            if ((long)(last - first + 1) * range.ColumnCount > MostParts)
            {
                return [_large];
            }

            var lists = new List<List<(CellRange, SheetPlace)>>();
            for (var part = first; part <= last; part++)
            {
                for (var column = range.Column; column < range.ColumnEnd; column++)
                {
                    if (!_small.TryGetValue((part, column), out var list))
                    {
                        _small.Add((part, column), list = []);
                    }

                    lists.Add(list);
                }
            }

            return lists;
        }
    }
}
