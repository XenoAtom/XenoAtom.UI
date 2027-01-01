// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections;
using System.Diagnostics;

namespace XenoAtom.UI.Controls;

/// <summary>Cells that are one. The first cell of each range has the value and the editor, and the others count as empty.</summary>
/// <remarks>
/// <para>They follow their rows and columns: one that is inserted in a range makes it longer, and a range whose rows are all removed is gone. Undo brings it back with <see cref="Add"/>, so ask <see cref="FindIn"/> before you remove something.</para>
/// <para>Lines that are moved out of a range, or into it from outside, would tear it. The grid refuses such a move. When the app does it, the range is no longer merged.</para>
/// </remarks>
public sealed class CellMerges : IEnumerable<CellRange>, ICellAxisFollower
{
    private const int None = -1;

    private readonly CellAxis _rows;
    private readonly CellAxis _columns;
    private readonly State<long> _version = new(0);

    // A balanced tree in the order of the first cells. Each node knows the last row below it, so a question leaves out what ends before it.
    private Node[] _nodes = [];
    private int _count;
    private int _root = None;
    private long _rowChanges;
    private long _columnChanges;

    /// <summary>Creates merged cells for a sheet.</summary>
    /// <param name="rows">Its rows.</param>
    /// <param name="columns">Its columns.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public CellMerges(CellAxis rows, CellAxis columns)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);
        (_rows, _columns) = (rows, columns);
        using (Run.Untracked())
        {
            (_rowChanges, _columnChanges) = (-1, -1);
            rows.TryGetChanges(ref _rowChanges, out _);
            columns.TryGetChanges(ref _columnChanges, out _);
        }

        rows.AddFollower(this);
        columns.AddFollower(this);
    }

    /// <summary>Gets the number of ranges.</summary>
    public int Count
    {
        get
        {
            Watch();
            return _count;
        }
    }

    /// <summary>Makes one cell of several.</summary>
    /// <param name="range">The cells.</param>
    /// <exception cref="ArgumentException">The range has less than two cells, goes on without an end, is not in the sheet, or touches another merged one. Use <see cref="Touches"/> before.</exception>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public void Add(CellRange range)
    {
        _version.VerifyAccess();
        Follow();
        if (range.IsEmpty || range.IsOneCell || range.Clamp(_rows, _columns) != range)
        {
            throw new ArgumentException($"{range} cannot be one cell. It needs several cells that are all there.", nameof(range));
        }

        if (FindFirst(_root, range) != None)
        {
            throw new ArgumentException($"{range} touches cells that are merged already.", nameof(range));
        }

        Insert(range);
        Changed();
    }

    /// <summary>Makes the cells of a range single ones again.</summary>
    /// <param name="range">The range, exactly as it was merged.</param>
    /// <returns>Whether there was one.</returns>
    /// <exception cref="InvalidOperationException">A grid on another thread shows it.</exception>
    public bool Remove(CellRange range)
    {
        _version.VerifyAccess();
        Follow();
        var index = FindFirst(_root, range);
        if (index == None || _nodes[index].Range != range)
        {
            return false;
        }

        _root = Without(_root, range);
        Drop(index);
        Changed();
        return true;
    }

    /// <summary>Gets whether a cell of a range is merged with others.</summary>
    /// <param name="range">The range.</param>
    /// <returns>Whether there is one.</returns>
    public bool Touches(CellRange range)
    {
        Watch();
        return FindFirst(_root, range) != None;
    }

    /// <summary>Finds the merged range in which a cell is.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>The range, or <see langword="null"/> for a single cell.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cell has a negative row or column.</exception>
    public CellRange? Find(CellPosition cell)
    {
        Watch();
        return _root != None && FindFirst(_root, new CellRange(cell)) is not None and var index ? _nodes[index].Range : null;
    }

    /// <summary>Finds all merged ranges that touch a range, also those that begin outside.</summary>
    /// <param name="range">The range.</param>
    /// <param name="results">The list that gets them, in the order of their first cells. What is in it stays.</param>
    /// <exception cref="ArgumentNullException"><paramref name="results"/> is <see langword="null"/>.</exception>
    public void FindIn(CellRange range, ICollection<CellRange> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        Watch();
        Collect(_root, range, results);
    }

    /// <summary>Gets the smallest range around another one that cuts no merged cells.</summary>
    internal CellRange Close(CellRange range)
    {
        Watch();
        for (var index = FindCut(_root, range); index != None; index = FindCut(_root, range))
        {
            var other = _nodes[index].Range;
            range = CellRange.FromEnds(Math.Min(range.Row, other.Row), Math.Min(range.Column, other.Column), Math.Max(range.RowEnd, other.RowEnd), Math.Max(range.ColumnEnd, other.ColumnEnd));
        }

        return range;
    }

    /// <summary>Gets a number that is another one after cells were merged or separated.</summary>
    internal long Version => _version.Value;

    /// <summary>Gets whether a range cuts merged cells: some of them are in it and others are not.</summary>
    internal bool IsCutBy(CellRange range)
    {
        Watch();
        return FindCut(_root, range) != None;
    }

    /// <summary>Gets whether a move of lines would tear merged cells.</summary>
    internal bool IsTornBy(CellAxis axis, int first, int count, int newIndex)
    {
        Watch();
        var change = new CellAxisChange(CellAxisChangeKind.Move, first, count, newIndex);
        for (var i = 0; i < _count; i++)
        {
            if (Map(_nodes[i].Range, change, ReferenceEquals(axis, _rows)) is null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets all ranges, in the order of their first cells.</summary>
    /// <returns>What goes through them.</returns>
    public IEnumerator<CellRange> GetEnumerator()
    {
        var all = new List<CellRange>(Count);
        FindIn(CellRange.All, all);
        return all.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    void ICellAxisFollower.Follow() => Follow();

    private static bool IsTouching(CellRange a, CellRange b) => a.Row < b.RowEnd && b.Row < a.RowEnd && a.Column < b.ColumnEnd && b.Column < a.ColumnEnd;

    private static bool IsBefore(CellRange a, CellRange b) => a.Row < b.Row || (a.Row == b.Row && a.Column < b.Column);

    /// <summary>Gets where a range is after a change, or <see langword="null"/> when it is no longer one.</summary>
    private static CellRange? Map(CellRange range, CellAxisChange change, bool isRows)
    {
        Span<(int First, int End)> parts = stackalloc (int, int)[4];
        var count = isRows ? change.Map(range.Row, range.RowEnd, parts) : change.Map(range.Column, range.ColumnEnd, parts);
        if (count != 1 || (change.Kind == CellAxisChangeKind.Move && parts[0].End - parts[0].First != (isRows ? range.RowCount : range.ColumnCount)))
        {
            return null;
        }

        // The first line has the content. When it is not the first one any more, nobody would see it.
        if (change.Kind == CellAxisChangeKind.Move && change.Map(isRows ? range.Row : range.Column) != parts[0].First)
        {
            return null;
        }

        var next = isRows
            ? CellRange.FromEnds(parts[0].First, range.Column, parts[0].End, range.ColumnEnd)
            : CellRange.FromEnds(range.Row, parts[0].First, range.RowEnd, parts[0].End);
        return next.IsOneCell ? null : next;
    }

    private void Watch()
    {
        _ = _version.Value;
        Follow();
    }

    private void Changed()
    {
        _version.Value = _version.Peek() + 1;

        // The selection of each grid takes merged cells along now, so that it does not depend on when somebody asks it.
        _rows.TellFollowers();
    }

    /// <summary>Gets the first cell of a merged range that can be seen, or the first one when none can. The content of the range is shown there.</summary>
    internal CellPosition FindShown(CellRange merged)
    {
        var (row, column) = (_rows.GetVisible(_rows.CountVisibleBefore(merged.Row)), _columns.GetVisible(_columns.CountVisibleBefore(merged.Column)));
        return row >= merged.Row && row < merged.RowEnd && column >= merged.Column && column < merged.ColumnEnd ? new CellPosition(row, column) : merged.Start;
    }

    /// <summary>Gets the cell whose content a visible cell shows, or <see langword="null"/> when it is covered by merged ones.</summary>
    internal CellPosition? FindContent(CellPosition cell)
        => Find(cell) is not { } merged ? cell : FindShown(merged) == cell ? merged.Start : null;

    /// <summary>Takes over what has happened to the rows and the columns. Nobody has to hear of it: who reads the ranges reads the axes here too.</summary>
    private void Follow()
    {
        Follow(_rows, ref _rowChanges, isRows: true);
        Follow(_columns, ref _columnChanges, isRows: false);
    }

    private void Follow(CellAxis axis, ref long position, bool isRows)
    {
        var isKnown = axis.TryGetChanges(ref position, out var changes);
        Debug.Assert(isKnown, "The axis asks its followers before it forgets a change.");
        var moves = false;
        foreach (ref readonly var change in changes)
        {
            moves |= change.Kind != CellAxisChangeKind.Size;
        }

        if (_count == 0 || !moves)
        {
            return;
        }

        var (old, count) = (_nodes, _count);
        (_nodes, _count, _root) = (new Node[old.Length], 0, None);
        for (var i = 0; i < count; i++)
        {
            CellRange? range = old[i].Range;
            foreach (ref readonly var change in changes)
            {
                range = range is { } last ? Map(last, change, isRows) : null;
            }

            if (range is { } next)
            {
                Insert(next);
            }
        }
    }

    private void Insert(CellRange range)
    {
        if (_count == _nodes.Length)
        {
            Array.Resize(ref _nodes, Math.Max(4, _count * 2));
        }

        var index = _count++;

        // By chance, but the same in each run of a test.
        _nodes[index] = new Node { Range = range, Left = None, Right = None, RowEnd = range.RowEnd, Order = unchecked((uint)HashCode(range)) };
        var (before, after) = Split(_root, range);
        _root = Merge(Merge(before, index), after);

        static int HashCode(CellRange range)
        {
            var x = unchecked(((uint)range.Row * 0x9E3779B1) ^ ((uint)range.Column * 0x85EBCA77));
            x = unchecked((x ^ (x >> 15)) * 0x2C1B3C6D);
            x = unchecked((x ^ (x >> 12)) * 0x297A2D39);
            return unchecked((int)(x ^ (x >> 15)));
        }
    }

    /// <summary>Fills the place of a node that is no longer in the tree with the last one.</summary>
    private void Drop(int index)
    {
        var last = --_count;
        if (index != last)
        {
            _root = Without(_root, _nodes[last].Range);
            var range = _nodes[last].Range;
            _nodes[index] = _nodes[last] with { Left = None, Right = None, RowEnd = range.RowEnd };
            var (before, after) = Split(_root, range);
            _root = Merge(Merge(before, index), after);
        }
    }

    private void Sum(int node)
    {
        ref var at = ref _nodes[node];
        at.RowEnd = Math.Max(at.Range.RowEnd, Math.Max(at.Left == None ? 0 : _nodes[at.Left].RowEnd, at.Right == None ? 0 : _nodes[at.Right].RowEnd));
    }

    private (int Before, int After) Split(int node, CellRange range)
    {
        if (node == None)
        {
            return (None, None);
        }

        if (IsBefore(_nodes[node].Range, range))
        {
            var (first, second) = Split(_nodes[node].Right, range);
            _nodes[node].Right = first;
            Sum(node);
            return (node, second);
        }

        var (left, right) = Split(_nodes[node].Left, range);
        _nodes[node].Left = right;
        Sum(node);
        return (left, node);
    }

    private int Merge(int first, int second)
    {
        if (first == None || second == None)
        {
            return first == None ? second : first;
        }

        if (_nodes[first].Order >= _nodes[second].Order)
        {
            _nodes[first].Right = Merge(_nodes[first].Right, second);
            Sum(first);
            return first;
        }

        _nodes[second].Left = Merge(first, _nodes[second].Left);
        Sum(second);
        return second;
    }

    private int Without(int node, CellRange range)
    {
        if (_nodes[node].Range == range)
        {
            return Merge(_nodes[node].Left, _nodes[node].Right);
        }

        if (IsBefore(range, _nodes[node].Range))
        {
            _nodes[node].Left = Without(_nodes[node].Left, range);
        }
        else
        {
            _nodes[node].Right = Without(_nodes[node].Right, range);
        }

        Sum(node);
        return node;
    }

    private int FindFirst(int node, CellRange range)
    {
        while (node != None && _nodes[node].RowEnd > range.Row)
        {
            ref readonly var at = ref _nodes[node];
            if (FindFirst(at.Left, range) is not None and var found)
            {
                return found;
            }

            if (IsTouching(at.Range, range))
            {
                return node;
            }

            node = at.Range.Row < range.RowEnd ? at.Right : None;
        }

        return None;
    }

    private int FindCut(int node, CellRange range)
    {
        while (node != None && _nodes[node].RowEnd > range.Row)
        {
            ref readonly var at = ref _nodes[node];
            if (FindCut(at.Left, range) is not None and var found)
            {
                return found;
            }

            if (IsTouching(at.Range, range) && !range.Contains(at.Range))
            {
                return node;
            }

            node = at.Range.Row < range.RowEnd ? at.Right : None;
        }

        return None;
    }

    private void Collect(int node, CellRange range, ICollection<CellRange> results)
    {
        while (node != None && _nodes[node].RowEnd > range.Row)
        {
            Collect(_nodes[node].Left, range, results);
            if (IsTouching(_nodes[node].Range, range))
            {
                results.Add(_nodes[node].Range);
            }

            node = _nodes[node].Range.Row < range.RowEnd ? _nodes[node].Right : None;
        }
    }

    private struct Node
    {
        public CellRange Range;
        public int Left;
        public int Right;
        public int RowEnd;
        public uint Order;
    }
}
