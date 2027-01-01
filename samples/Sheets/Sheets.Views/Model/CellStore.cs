// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>
/// The cells of a sheet that are not empty. They are in blocks of 32 rows and 16 columns, and a block keeps only its cells. So a sheet with a million rows costs as much as what is in it, and the next
/// filled cell is found from the blocks that there are.
/// </summary>
internal sealed class CellStore
{
    private const int BlockRows = 32;
    private const int BlockColumns = 16;
    private const int Words = BlockRows * BlockColumns / 64;

    private readonly Dictionary<(int Row, int Column), Block> _blocks = [];

    // The numbers of the blocks that there are, in order: those of each column of blocks, and those of each row of them.
    private readonly Dictionary<int, List<int>> _down = [];
    private readonly Dictionary<int, List<int>> _across = [];
    private CellRange? _used;
    private bool _isUsedKnown = true;

    /// <summary>Gets how many cells there are, also those that have only a look.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the range from the first cell to the last ones with something in them, or <see langword="null"/> when there is nothing.</summary>
    public CellRange? UsedRange
    {
        get
        {
            if (!_isUsedKnown)
            {
                var (row, column) = (-1, -1);
                foreach (var (place, block) in _blocks)
                {
                    block.FindLast(out var lastRow, out var lastColumn);
                    if (lastRow >= 0)
                    {
                        row = Math.Max(row, (place.Row * BlockRows) + lastRow);
                        column = Math.Max(column, (place.Column * BlockColumns) + lastColumn);
                    }
                }

                _used = row < 0 ? null : new CellRange(0, 0, row + 1, column + 1);
                _isUsedKnown = true;
            }

            return _used;
        }
    }

    /// <summary>Gets a cell, or <see langword="null"/> when nothing is there.</summary>
    public SheetCell? Find(CellPosition cell) => _blocks.TryGetValue((cell.Row / BlockRows, cell.Column / BlockColumns), out var block) ? block.Find(GetBit(cell)) : null;

    /// <summary>Gets whether something is in a cell.</summary>
    public bool IsFilled(CellPosition cell) => _blocks.TryGetValue((cell.Row / BlockRows, cell.Column / BlockColumns), out var block) && block.IsFilled(GetBit(cell));

    /// <summary>Gives a cell another content.</summary>
    /// <returns>The cell, or <see langword="null"/> when nothing is there any more.</returns>
    public SheetCell? Set(CellPosition cell, in CellContent content)
    {
        var place = (Row: cell.Row / BlockRows, Column: cell.Column / BlockColumns);
        var bit = GetBit(cell);
        _isUsedKnown = false;
        if (content.IsEmpty && content.Look is null)
        {
            if (_blocks.TryGetValue(place, out var old) && old.Remove(bit))
            {
                Count--;
                if (old.Count == 0)
                {
                    _blocks.Remove(place);
                    RemoveLine(_down, place.Column, place.Row);
                    RemoveLine(_across, place.Row, place.Column);
                }
            }

            return null;
        }

        if (!_blocks.TryGetValue(place, out var block))
        {
            _blocks.Add(place, block = new Block());
            AddLine(_down, place.Column, place.Row);
            AddLine(_across, place.Row, place.Column);
        }

        var before = block.Count;
        var found = block.GetOrAdd(bit, !content.IsEmpty);
        Count += block.Count - before;
        (found.Value, found.Formula, found.Look, found.Work) = (content.Value, content.Formula, content.Look, CellWork.Done);
        return found;
    }

    /// <summary>Gets the cells of a range, also those that have only a look. They are in order within a block, and not between them.</summary>
    public IEnumerable<(CellPosition Cell, SheetCell Content)> GetCells(CellRange range)
    {
        var (firstRow, lastRow) = (range.Row / BlockRows, (range.RowEnd - 1) / BlockRows);
        var (firstColumn, lastColumn) = (range.Column / BlockColumns, (range.ColumnEnd - 1) / BlockColumns);
        foreach (var column in lastColumn - firstColumn < _down.Count ? GetLines(firstColumn, lastColumn) : _down.Keys.Where(column => column >= firstColumn && column <= lastColumn))
        {
            if (!_down.TryGetValue(column, out var rows))
            {
                continue;
            }

            var at = rows.BinarySearch(firstRow);
            for (at = at < 0 ? ~at : at; at < rows.Count && rows[at] <= lastRow; at++)
            {
                var block = _blocks[(rows[at], column)];
                var start = new CellPosition(rows[at] * BlockRows, column * BlockColumns);
                var number = 0;
                for (var word = 0; word < Words; word++)
                {
                    for (var bits = block.GetThere(word); bits != 0; bits &= bits - 1)
                    {
                        var bit = (word * 64) + BitOperations.TrailingZeroCount(bits);
                        var cell = new CellPosition(start.Row + (bit / BlockColumns), start.Column + (bit % BlockColumns));
                        var content = block.GetAt(number++);
                        if (range.Contains(cell))
                        {
                            yield return (cell, content);
                        }
                    }
                }
            }
        }

        static IEnumerable<int> GetLines(int first, int last)
        {
            for (var line = first; line <= last; line++)
            {
                yield return line;
            }
        }
    }

    /// <summary>Finds the next cell with something in it, or the next empty one.</summary>
    /// <param name="start">Where to begin. This cell does not count.</param>
    /// <param name="direction">The way.</param>
    /// <param name="toFilled">Which one.</param>
    /// <param name="end">The number of rows or columns.</param>
    public CellPosition? FindEdge(CellPosition start, CellDirection direction, bool toFilled, int end)
    {
        var isVertical = direction is CellDirection.Up or CellDirection.Down;
        var step = direction is CellDirection.Down or CellDirection.End ? 1 : -1;
        var size = isVertical ? BlockRows : BlockColumns;
        var line = (isVertical ? start.Row : start.Column) + step;
        var lines = (isVertical ? _down : _across).GetValueOrDefault(isVertical ? start.Column / BlockColumns : start.Row / BlockRows);
        while (line >= 0 && line < end)
        {
            var number = line / size;
            var at = lines?.BinarySearch(number) ?? -1;
            if (at < 0)
            {
                // There is no block, so nothing is in any of its cells.
                if (!toFilled)
                {
                    return Get(line);
                }

                at = ~at - (step < 0 ? 1 : 0);
                if (lines is null || at < 0 || at >= lines.Count)
                {
                    return null;
                }

                line = (lines[at] * size) + (step < 0 ? size - 1 : 0);
                continue;
            }

            for (; line >= 0 && line < end && line / size == number; line += step)
            {
                if (IsFilled(Get(line)) == toFilled)
                {
                    return Get(line);
                }
            }
        }

        return null;

        CellPosition Get(int at) => isVertical ? start with { Row = at } : start with { Column = at };
    }

    private static int GetBit(CellPosition cell) => (cell.Row % BlockRows * BlockColumns) + (cell.Column % BlockColumns);

    private static void AddLine(Dictionary<int, List<int>> lines, int key, int number)
    {
        if (!lines.TryGetValue(key, out var list))
        {
            lines.Add(key, list = []);
        }

        list.Insert(~list.BinarySearch(number), number);
    }

    private static void RemoveLine(Dictionary<int, List<int>> lines, int key, int number)
    {
        var list = lines[key];
        list.RemoveAt(list.BinarySearch(number));
        if (list.Count == 0)
        {
            lines.Remove(key);
        }
    }

    private sealed class Block
    {
        // A bit for each cell that is there, and one for each that has more than a look.
        private readonly ulong[] _there = new ulong[Words];
        private readonly ulong[] _filled = new ulong[Words];
        private SheetCell[] _cells = new SheetCell[1];

        public int Count { get; private set; }

        public ulong GetThere(int word) => _there[word];

        public SheetCell GetAt(int number) => _cells[number];

        public bool IsFilled(int bit) => (_filled[bit / 64] & (1UL << (bit % 64))) != 0;

        public SheetCell? Find(int bit) => (_there[bit / 64] & (1UL << (bit % 64))) != 0 ? _cells[GetNumber(bit)] : null;

        public SheetCell GetOrAdd(int bit, bool isFilled)
        {
            var (word, mask, number) = (bit / 64, 1UL << (bit % 64), GetNumber(bit));
            _filled[word] = isFilled ? _filled[word] | mask : _filled[word] & ~mask;
            if ((_there[word] & mask) == 0)
            {
                _there[word] |= mask;
                if (Count == _cells.Length)
                {
                    Array.Resize(ref _cells, Math.Min(Count < 8 ? Count * 2 : Count + (Count / 2), BlockRows * BlockColumns));
                }

                Array.Copy(_cells, number, _cells, number + 1, Count - number);
                _cells[number] = new SheetCell();
                Count++;
            }

            return _cells[number];
        }

        public bool Remove(int bit)
        {
            var (word, mask, number) = (bit / 64, 1UL << (bit % 64), GetNumber(bit));
            if ((_there[word] & mask) == 0)
            {
                return false;
            }

            _there[word] &= ~mask;
            _filled[word] &= ~mask;
            Count--;
            Array.Copy(_cells, number + 1, _cells, number, Count - number);
            _cells[Count] = null!;
            return true;
        }

        public void FindLast(out int row, out int column)
        {
            (row, column) = (-1, -1);
            for (var word = 0; word < Words; word++)
            {
                for (var bits = _filled[word]; bits != 0; bits &= bits - 1)
                {
                    var bit = (word * 64) + BitOperations.TrailingZeroCount(bits);
                    (row, column) = (bit / BlockColumns, Math.Max(column, bit % BlockColumns));
                }
            }
        }

        /// <summary>Gets how many cells are before a bit.</summary>
        private int GetNumber(int bit)
        {
            var number = BitOperations.PopCount(_there[bit / 64] & ((1UL << (bit % 64)) - 1));
            for (var word = 0; word < bit / 64; word++)
            {
                number += BitOperations.PopCount(_there[word]);
            }

            return number;
        }
    }
}
