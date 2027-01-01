// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;

namespace XenoAtom.UI.Controls;

/// <summary>Which cells of a <see cref="CellGrid"/> are selected, and the one to which the keys have gone.</summary>
/// <remarks>
/// <para>A function that reads it runs again after a change. The app can change it at any time, as the user can. What is not possible with the <see cref="CellGrid.SelectionMode"/> becomes something that is:
/// a single cell, one range, or whole rows.</para>
/// <para>It follows the rows and columns: when some are inserted or removed, the same cells stay selected. Another <see cref="CellGrid.Source"/> begins without a selection.</para>
/// <para>It has at most 1,000 ranges.</para>
/// </remarks>
/// <example>
/// <code>
/// grid.Selection.Set(CellRange.Columns(2, 1));
/// var status = new TextBlock(() => $"{grid.Selection.CountCells():N0} cells");
/// </code>
/// </example>
public sealed class CellSelection : ICellAxisFollower
{
    private const int MostRanges = 1000;

    private readonly CellGrid _grid;
    private readonly State<int> _version = new(0);

    // What is selected beside the last range, which the hand or Shift makes larger and smaller. When cells are taken out, the last range is what goes.
    private readonly List<CellRange> _others = [];
    private CellRange _last;
    private bool _isTaking;

    // What both give together. No cell is in two of them.
    private readonly List<CellRange> _ranges = [];
    private readonly ReadOnlyCollection<CellRange> _shownRanges;
    private CellPosition? _active;

    // The last range goes from here to the end: from a cell, or from whole rows or columns.
    private CellRange _from;
    private CellPosition _end;

    // Where the keys are in merged cells: an arrow comes out of them where it went in.
    private CellPosition _lane;

    private CellSource? _source;
    private long _rowChanges;
    private long _columnChanges;
    private (CellMerges? Merges, long Version) _merges;
    private (CellRange[] Others, CellRange Last, CellPosition? Active, CellRange From, CellPosition End, CellPosition Lane)? _before;

    internal CellSelection(CellGrid grid)
    {
        _grid = grid;
        _shownRanges = new ReadOnlyCollection<CellRange>(_ranges);
    }

    /// <summary>Gets the cell to which the keys have gone, or <see langword="null"/> when nothing is selected. It is always a selected one, and for merged cells the first of them.</summary>
    /// <remarks>With Shift, the last range goes from here to another cell.</remarks>
    public CellPosition? Active
    {
        get
        {
            Watch();
            return _active;
        }
    }

    /// <summary>Gets the selected ranges. None has a cell of another one: a row without one of its cells is two ranges.</summary>
    /// <remarks>It follows each change. Copy it before a loop that changes the selection.</remarks>
    public IReadOnlyList<CellRange> Ranges
    {
        get
        {
            Watch();
            return _shownRanges;
        }
    }

    /// <summary>Gets whether nothing is selected.</summary>
    public bool IsEmpty
    {
        get
        {
            Watch();
            return _ranges.Count == 0;
        }
    }

    /// <summary>Gets the ranges for a loop that allocates nothing.</summary>
    internal ReadOnlySpan<CellRange> Span
    {
        get
        {
            Watch();
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_ranges);
        }
    }

    /// <summary>Gets the corner that moves with Shift.</summary>
    internal CellPosition End
    {
        get
        {
            Start();
            return _end;
        }
    }

    /// <summary>Gets the range that was selected last.</summary>
    internal CellRange Last
    {
        get
        {
            Start();
            return _last;
        }
    }

    /// <summary>Gets where the keys are. In merged cells it can be another one than the active cell.</summary>
    internal CellPosition Lane
    {
        get
        {
            Start();
            return _active is { } active && FindFirst(_lane) != active ? active : _lane;
        }
    }

    /// <summary>Gets whether a press that takes cells out cannot go on, because rows or columns have come or gone.</summary>
    internal bool IsPressLost { get; private set; }

    /// <summary>Selects a cell, and nothing else.</summary>
    /// <param name="cell">The cell.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such cell.</exception>
    /// <exception cref="InvalidOperationException">It is the wrong thread.</exception>
    public void Set(CellPosition cell)
    {
        ThrowIfNotThere(cell, nameof(cell));
        Replace(new CellRange(cell), cell);
    }

    /// <summary>Selects a range, and nothing else. Its first cell becomes the active one.</summary>
    /// <param name="range">The range. What is not there is left out. Merged cells that are partly in it come along.</param>
    /// <exception cref="InvalidOperationException">It is the wrong thread.</exception>
    public void Set(CellRange range) => Replace(range, null);

    /// <summary>Selects a range, and nothing else.</summary>
    /// <param name="range">The range. What is not there is left out. Merged cells that are partly in it come along.</param>
    /// <param name="active">The cell in it to which the keys go.</param>
    /// <exception cref="ArgumentException">The active cell is not in the range.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such cell.</exception>
    /// <exception cref="InvalidOperationException">It is the wrong thread.</exception>
    public void Set(CellRange range, CellPosition active)
    {
        ThrowIfNotThere(active, nameof(active));
        if (!range.Contains(active))
        {
            throw new ArgumentException($"{active} is not in {range}.", nameof(active));
        }

        Replace(range, active);
    }

    /// <summary>Selects a range beside what is selected. Its first cell becomes the active one.</summary>
    /// <param name="range">The range.</param>
    /// <exception cref="InvalidOperationException">There are 1,000 ranges already, or it is the wrong thread.</exception>
    public void Add(CellRange range) => ThrowIfFull(TryAdd(range, null));

    /// <summary>Takes a range out of the selection. Where only one range can be selected, the first one of the rest stays.</summary>
    /// <param name="range">The range. Merged cells that are partly in it go with it.</param>
    /// <exception cref="InvalidOperationException">The rest would be more than 1,000 ranges, or it is the wrong thread.</exception>
    public void Remove(CellRange range)
    {
        ThrowIfFull(TryTake(range));
        EndPress();
        if (_ranges.Count > 1 && !AllowsSeveral)
        {
            Replace(_ranges[0], null);
        }
    }

    /// <summary>Makes the last range larger or smaller, so that it goes from the active cell to another one. Shift and a click do this. Whole rows and columns stay whole.</summary>
    /// <param name="cell">The other cell.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such cell.</exception>
    /// <exception cref="InvalidOperationException">It is the wrong thread.</exception>
    public void ExtendTo(CellPosition cell)
    {
        ThrowIfNotThere(cell, nameof(cell));
        _ = ExtendTo(new CellRange(cell), cell);
    }

    /// <summary>Selects nothing.</summary>
    /// <exception cref="InvalidOperationException">It is the wrong thread.</exception>
    public void Clear()
    {
        Start();
        if (_ranges.Count > 0)
        {
            _others.Clear();
            (_last, _isTaking) = (default, false);
            Changed();
        }
    }

    /// <summary>Gets whether a cell is selected.</summary>
    /// <param name="cell">The cell.</param>
    /// <returns>Whether it is.</returns>
    public bool Contains(CellPosition cell)
    {
        Watch();
        return IsIn(cell);
    }

    /// <summary>Counts the selected cells, without those of hidden rows and columns. Each one of merged cells counts.</summary>
    /// <returns>The number.</returns>
    public long CountCells()
    {
        Watch();
        var count = 0L;
        foreach (var range in _ranges)
        {
            count += CountVisible(range, _source!.Rows, _source.Columns);
        }

        return count;
    }

    void ICellAxisFollower.Follow()
    {
        Follow();
        if (_source is not null)
        {
            FollowMerges();
        }
    }

    /// <summary>Counts the cells of a range that are not hidden.</summary>
    internal static long CountVisible(CellRange range, CellAxis rows, CellAxis columns)
    {
        range = range.Clamp(rows, columns);
        return (long)(rows.CountVisibleBefore(range.RowEnd) - rows.CountVisibleBefore(range.Row)) * (columns.CountVisibleBefore(range.ColumnEnd) - columns.CountVisibleBefore(range.Column));
    }

    /// <summary>Selects what the mode allows after it has become another one.</summary>
    internal void Reshape()
    {
        Start();
        if (_active is { } active)
        {
            var range = new CellRange(active);
            foreach (var selected in _ranges)
            {
                range = selected.Contains(active) ? selected : range;
            }

            if (!AllowsSeveral || _grid.Bind.SelectionMode.Peek() == CellSelectionMode.Rows)
            {
                Replace(range, active);
            }
        }
    }

    /// <summary>Takes what is selected in the grid that was here before hot reload.</summary>
    internal void CopyFrom(CellSelection old)
    {
        Start();
        old.Start();
        _others.Clear();
        (_last, _isTaking, _active, _end, _lane) = (default, false, old._active, old._end, old._lane);
        foreach (var range in old._ranges)
        {
            if (Shape(range) is { IsEmpty: false } shaped)
            {
                _others.Add(shaped);
            }
        }

        _ranges.Clear();
        _from = old._from;
        Settle();
        Changed();
    }

    /// <summary>Selects what was selected before, as far as it is there.</summary>
    internal void Restore(IReadOnlyList<CellRange> ranges, CellPosition? active)
    {
        Clear();
        active = active is { } cell && cell.Row < _source!.Rows.Count && cell.Column < _source.Columns.Count ? active : null;

        // The one with the active cell comes last, because Shift goes on with this one.
        foreach (var isLast in (ReadOnlySpan<bool>)[false, true])
        {
            foreach (var range in ranges)
            {
                var hasActive = active is { } place && range.Contains(place);
                if (hasActive == isLast)
                {
                    _ = TryAdd(range, hasActive ? active : null);
                }
            }
        }
    }

    /// <summary>Selects the cell where the keys have gone.</summary>
    internal void GoTo(CellPosition lane) => Replace(new CellRange(lane), lane);

    /// <summary>Goes to the next cell in what is selected, and from the last one to the first one. The ranges stay.</summary>
    /// <param name="isAcross">Whether it goes along the rows, as Tab does. Otherwise along the columns, as Enter does.</param>
    /// <param name="isBack">Whether it goes the other way.</param>
    /// <returns>Whether there is another cell. In a single one there is none.</returns>
    internal bool GoInRange(bool isAcross, bool isBack)
    {
        Start();
        using var untracked = Run.Untracked();
        var (rows, columns) = (_source!.Rows, _source.Columns);
        if (_active is not { } cell)
        {
            return false;
        }

        var at = 0;
        while (!_ranges[at].Contains(cell))
        {
            at++;
        }

        // Of merged cells only the first one that can be seen counts, and there can be many of them without another cell.
        var most = 0L;
        foreach (var range in _ranges)
        {
            most += CountVisible(range, rows, columns);
        }

        for (var i = 0L; i < Math.Min(most, 100_000); i++)
        {
            var range = _ranges[at].Clamp(rows, columns);
            var (row, column) = (rows.CountVisibleBefore(cell.Row), columns.CountVisibleBefore(cell.Column));
            var (firstRow, lastRow) = (rows.CountVisibleBefore(range.Row), rows.CountVisibleBefore(range.RowEnd) - 1);
            var (firstColumn, lastColumn) = (columns.CountVisibleBefore(range.Column), columns.CountVisibleBefore(range.ColumnEnd) - 1);
            var (along, across) = isAcross ? (column, row) : (row, column);
            var (first, last, top, bottom) = isAcross ? (firstColumn, lastColumn, firstRow, lastRow) : (firstRow, lastRow, firstColumn, lastColumn);
            along += isBack ? -1 : 1;
            if (along < first || along > last)
            {
                (along, across) = (isBack ? last : first, across + (isBack ? -1 : 1));
            }

            if (across < top || across > bottom || first > last)
            {
                // The next range with a cell that somebody sees.
                do
                {
                    at = (at + (isBack ? _ranges.Count - 1 : 1)) % _ranges.Count;
                }
                while (CountVisible(_ranges[at], rows, columns) == 0);

                range = _ranges[at].Clamp(rows, columns);
                (row, column) = isBack ? (rows.CountVisibleBefore(range.RowEnd) - 1, columns.CountVisibleBefore(range.ColumnEnd) - 1) : (rows.CountVisibleBefore(range.Row), columns.CountVisibleBefore(range.Column));
            }
            else
            {
                (row, column) = isAcross ? (across, along) : (along, across);
            }

            cell = new CellPosition(rows.GetVisible(row), columns.GetVisible(column));
            if ((_source.Merges is { } merges ? merges.FindContent(cell) : cell) is { } content)
            {
                if (content == _active)
                {
                    return false;
                }

                (_active, _lane, _from, _end) = (content, cell, new CellRange(cell), cell);
                _version.Value = _version.Peek() + 1;
                return true;
            }
        }

        return false;
    }

    /// <summary>Makes the last range go from where it has begun to some cells.</summary>
    /// <param name="range">The cells, which are whole rows or columns when the hand is at their titles.</param>
    /// <param name="end">The corner that the keys move from here on.</param>
    /// <returns>Whether other cells are selected now.</returns>
    internal bool ExtendTo(CellRange range, CellPosition end)
    {
        Start();
        if (_active is null || _grid.Bind.SelectionMode.Peek() == CellSelectionMode.One)
        {
            var old = _last;
            Replace(range, end);
            return _last != old;
        }

        var (row, column) = (Math.Min(_from.Row, range.Row), Math.Min(_from.Column, range.Column));
        range = Shape(CellRange.FromEnds(row, column, Math.Max(_from.RowEnd, range.RowEnd), Math.Max(_from.ColumnEnd, range.ColumnEnd)));
        _end = end;
        if (range == _last)
        {
            return false;
        }

        var last = _last;
        _last = range;
        if (!TryCombine())
        {
            _last = last;
        }

        Changed();
        return _last != last;
    }

    /// <summary>Adds a range, which can become larger.</summary>
    /// <returns>Whether there was room for it.</returns>
    internal bool TryAdd(CellRange range, CellPosition? active)
    {
        Start();
        if (!AllowsSeveral)
        {
            Replace(range, active);
            return true;
        }

        var from = range;
        range = Shape(range);
        if (range.IsEmpty)
        {
            return true;
        }

        Fold();
        _last = range;
        if (!TryCombine())
        {
            _last = default;
            Changed();
            return false;
        }

        SetEnds(from, active);
        Changed();
        return true;
    }

    /// <summary>Takes a range out, which can become larger until <see cref="EndPress"/>.</summary>
    /// <returns>Whether there was room for the rest.</returns>
    internal bool TryTake(CellRange range)
    {
        Start();
        var from = range;
        range = Shape(range);
        if (range.IsEmpty)
        {
            return true;
        }

        Fold();
        (_last, _isTaking) = (range, true);
        if (!TryCombine())
        {
            (_last, _isTaking) = (default, false);
            Changed();
            return false;
        }

        (_from, _end) = (from, from.Start);
        Changed();
        return true;
    }

    /// <summary>Remembers all before a press changes it.</summary>
    internal void StartPress()
    {
        Start();
        (_before, IsPressLost) = (([.. _others], _last, _active, _from, _end, _lane), false);
    }

    /// <summary>The button has gone up. What was taken out is gone.</summary>
    internal void EndPress()
    {
        _before = null;
        if (_isTaking)
        {
            Fold();
            Settle();
            Changed();
        }
    }

    /// <summary>Selects what was selected before the press.</summary>
    internal void CancelPress()
    {
        if (_before is var (others, last, active, from, end, lane))
        {
            _before = null;
            _others.Clear();
            _others.AddRange(others);
            (_last, _isTaking, _active, _from, _end, _lane) = (last, false, active, from, end, lane);
            Changed();
        }
    }

    /// <summary>Gets the first one of merged cells, or the cell itself.</summary>
    internal CellPosition FindFirst(CellPosition cell)
    {
        using var untracked = Run.Untracked();
        return _source?.Merges?.Find(cell)?.Start ?? cell;
    }

    private bool AllowsSeveral => _grid.Bind.SelectionMode.Peek() is CellSelectionMode.Ranges or CellSelectionMode.Rows;

    private static void ThrowIfFull(bool hadRoom)
    {
        if (!hadRoom)
        {
            throw new InvalidOperationException($"A selection has at most {MostRanges} ranges.");
        }
    }

    private void ThrowIfNotThere(CellPosition cell, string name)
    {
        using var untracked = Run.Untracked();
        var source = _grid.Source;
        if (cell.Row < 0 || cell.Column < 0 || cell.Row >= source.Rows.Count || cell.Column >= source.Columns.Count)
        {
            throw new ArgumentOutOfRangeException(name, cell, $"The grid has {source.Rows.Count} rows and {source.Columns.Count} columns.");
        }
    }

    /// <summary>Brings all up to date before a change. Who changes the selection does not watch it.</summary>
    private void Start()
    {
        _version.VerifyAccess();
        using var untracked = Run.Untracked();
        Watch();
    }

    /// <summary>Selects a range, and nothing else.</summary>
    internal void Replace(CellRange range, CellPosition? active)
    {
        Start();
        var mode = _grid.Bind.SelectionMode.Peek();
        range = mode == CellSelectionMode.One && !range.IsEmpty ? new CellRange(active ?? range.Start) : range;
        var from = range;
        range = Shape(range);
        if (range.IsEmpty || mode == CellSelectionMode.None)
        {
            Clear();
            return;
        }

        _others.Clear();
        (_last, _isTaking) = (range, false);
        SetEnds(from, active);
        Changed();
    }

    /// <summary>Takes the active cell, and puts the corner that moves with Shift at the other side of the range.</summary>
    private void SetEnds(CellRange range, CellPosition? active)
    {
        using var untracked = Run.Untracked();
        var (rows, columns) = (_source!.Rows, _source.Columns);
        var there = range.Clamp(rows, columns);

        // The keys go to a cell that can be seen.
        var cell = active ?? new CellPosition(GetFirstVisible(rows, there.Row, there.RowEnd), GetFirstVisible(columns, there.Column, there.ColumnEnd));
        var isAtEnd = active is null;
        _end = new CellPosition(isAtEnd || cell.Row == there.Row ? there.RowEnd - 1 : there.Row, isAtEnd || cell.Column == there.Column ? there.ColumnEnd - 1 : there.Column);
        (_lane, _active) = (cell, FindFirst(cell));

        // Whole rows and columns stay whole with Shift.
        _from = range.IsWholeRows && range.IsWholeColumns ? range : range.IsWholeRows ? CellRange.Rows(cell.Row, 1) : range.IsWholeColumns ? CellRange.Columns(cell.Column, 1) : new CellRange(cell);

        static int GetFirstVisible(CellAxis axis, int first, int end)
            => axis.GetVisible(axis.CountVisibleBefore(first)) is >= 0 and var line && line < end ? line : first;
    }

    /// <summary>Takes the title over several rows or columns from which a range goes on.</summary>
    internal void SetFrom(CellRange range) => _from = range;

    /// <summary>Gets a range as it can be selected: only cells that are there, no cut through merged cells, and whole rows where only those are selected.</summary>
    private CellRange Shape(CellRange range)
    {
        using var untracked = Run.Untracked();
        var source = _source!;
        var there = range.Clamp(source.Rows, source.Columns);
        if (there.IsEmpty)
        {
            return default;
        }

        // What goes to the end goes there also when more are added.
        range = CellRange.FromEnds(range.Row, range.Column, range.RowCount == CellRange.ToEnd ? int.MaxValue : there.RowEnd, range.ColumnCount == CellRange.ToEnd ? int.MaxValue : there.ColumnEnd);
        range = _grid.Bind.SelectionMode.Peek() == CellSelectionMode.Rows ? CellRange.Rows(range.Row, range.RowCount) : range;
        return source.Merges?.Close(range) ?? range;
    }

    private void Watch()
    {
        _ = _version.Value;
        var source = _grid.Source;
        if (!ReferenceEquals(source, _source))
        {
            Attach(source);
        }

        Follow();
        FollowMerges();
    }

    /// <summary>Takes cells along that were merged with selected ones since the last time.</summary>
    private void FollowMerges()
    {
        var merges = _source!.Merges;
        var version = merges?.Version ?? 0;
        if (_merges == (merges, version))
        {
            return;
        }

        _merges = (merges, version);
        if (merges is null || _active is not { } active)
        {
            return;
        }

        using var untracked = Run.Untracked();
        if (_ranges.Exists(merges.IsCutBy))
        {
            // A range can become so large that it covers others.
            (_before, IsPressLost) = (null, _isTaking);
            var ranges = _ranges.ToArray();
            (_last, _isTaking) = (default, false);
            _others.Clear();
            _ranges.Clear();
            foreach (var range in ranges)
            {
                _last = merges.Close(range);
                _ = TryCombine();
                Fold();
            }

            _active = merges.Find(active)?.Start ?? active;
            Settle();
        }
        else
        {
            _active = merges.Find(active)?.Start ?? active;
        }
    }

    /// <summary>Takes the cells of another source, and forgets what was selected. Who reads the selection reads the source too, so it hears of it.</summary>
    private void Attach(CellSource source)
    {
        using var untracked = Run.Untracked();
        (_source, _rowChanges, _columnChanges, _merges, _before, IsPressLost) = (source, -1, -1, default, null, true);
        source.Rows.TryGetChanges(ref _rowChanges, out _);
        source.Columns.TryGetChanges(ref _columnChanges, out _);
        source.Rows.AddFollower(this);
        source.Columns.AddFollower(this);
        _others.Clear();
        _ranges.Clear();
        (_last, _isTaking, _active) = (default, false, null);
    }

    private void Changed()
    {
        _ = TryCombine();
        FindActive();
        _version.Value = _version.Peek() + 1;
    }

    /// <summary>The keys are always in a cell that is selected.</summary>
    private void FindActive()
    {
        if (_ranges.Count == 0)
        {
            _active = null;
        }
        else if (_active is not { } active || !IsIn(active))
        {
            var start = FindFirst(_ranges[0].Start);
            (_active, _lane) = (start, start);
            if (!_isTaking)
            {
                (_from, _end) = (new CellRange(start), start);
            }
        }
    }

    private bool IsIn(CellPosition cell)
    {
        foreach (var range in _ranges)
        {
            if (range.Contains(cell))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Makes the last range one of the others.</summary>
    private void Fold()
    {
        _others.Clear();
        _others.AddRange(_ranges);
        (_last, _isTaking) = (default, false);
    }

    /// <summary>Gets all ranges: the others without what is in the last one, and this one when it is not taken out.</summary>
    /// <returns>Whether there are not too many.</returns>
    private bool TryCombine()
    {
        _ranges.Clear();
        foreach (var range in _others)
        {
            if (range.Intersect(_last) is not { } cut)
            {
                AddRest(range.Row, range.Column, range.RowEnd, range.ColumnEnd);
                continue;
            }

            // Above it, before it, after it and below it.
            AddRest(range.Row, range.Column, cut.Row, range.ColumnEnd);
            AddRest(cut.Row, range.Column, cut.RowEnd, cut.Column);
            AddRest(cut.Row, cut.ColumnEnd, cut.RowEnd, range.ColumnEnd);
            AddRest(cut.RowEnd, range.Column, range.RowEnd, range.ColumnEnd);
        }

        if (!_isTaking && !_last.IsEmpty)
        {
            _ranges.Add(_last);
        }

        return _ranges.Count <= MostRanges;
    }

    private void AddRest(int row, int column, int rowEnd, int columnEnd)
    {
        // What goes up to the end can begin behind it after the last rows have gone. Then there is nothing of it.
        if (row < Math.Min(rowEnd, _source!.Rows.Count) && column < Math.Min(columnEnd, _source.Columns.Count))
        {
            _ranges.Add(CellRange.FromEnds(row, column, rowEnd, columnEnd));
        }
    }

    /// <summary>Takes over what has happened to the rows and the columns. They call this after each change of their lines, and who reads the selection reads them here too.</summary>
    private void Follow()
    {
        if (_source is { } source)
        {
            var hasMoved = false;
            Follow(source.Rows, ref _rowChanges, isRows: true, ref hasMoved);
            Follow(source.Columns, ref _columnChanges, isRows: false, ref hasMoved);
            if (hasMoved)
            {
                Settle();
            }
        }
    }

    private void Follow(CellAxis axis, ref long position, bool isRows, ref bool hasMoved)
    {
        var isKnown = axis.TryGetChanges(ref position, out var changes);
        Debug.Assert(isKnown, "The axis asks its followers before it forgets a change.");
        foreach (ref readonly var change in changes)
        {
            if (change.Kind == CellAxisChangeKind.Size || _active is not { } active)
            {
                continue;
            }

            if (!hasMoved)
            {
                // Nobody can go back to before the press any more, and what is being taken out stays so.
                hasMoved = true;
                (_before, IsPressLost) = (null, _isTaking);
                Fold();
            }

            Map(_others, change, isRows, out var isCut);
            _from = change.Map(_from, isRows);
            (_active, _end, _lane) = (Map(active, change, isRows), Map(_end, change, isRows), Map(_lane, change, isRows));
            if (change.Kind == CellAxisChangeKind.Move)
            {
                Join(_others, isCut!, change, isRows);
            }
            else if (change.Kind == CellAxisChangeKind.Remove)
            {
                Cut(axis.Count, isRows);
                KeepActive();
            }
        }
    }

    /// <summary>When the range with the active cell has gone, the keys go to the uppermost one of the others.</summary>
    private void KeepActive()
    {
        if (_active is { } active && !_others.Exists(range => range.Contains(active)))
        {
            var first = _others[0].Start;
            foreach (var range in _others)
            {
                first = range.Row < first.Row || (range.Row == first.Row && range.Column < first.Column) ? range.Start : first;
            }

            (_active, _lane, _from, _end) = (first, first, new CellRange(first), first);
        }
    }

    /// <summary>Leaves out what is behind the last line.</summary>
    private void Cut(int count, bool isRows)
    {
        if (count == 0)
        {
            _others.Clear();
            _active = null;
            return;
        }

        for (var i = _others.Count - 1; i >= 0; i--)
        {
            if ((isRows ? _others[i].Row : _others[i].Column) >= count)
            {
                _others.RemoveAt(i);
            }
        }

        (_active, _end, _lane) = (Clamp(_active!.Value), Clamp(_end), Clamp(_lane));
        if (_others.Count == 0)
        {
            // All that was selected has gone. The keys stay where they were.
            _others.Add(new CellRange(_active.Value));
        }

        CellPosition Clamp(CellPosition cell) => isRows ? cell with { Row = Math.Min(cell.Row, count - 1) } : cell with { Column = Math.Min(cell.Column, count - 1) };
    }

    /// <summary>Makes one range of those that have become one rectangle together, for example after a row was moved away and back. Two that were beside each other before the move stay two.</summary>
    /// <param name="ranges">The ranges after the move.</param>
    /// <param name="isCut">Whether each of them is a part of a range that was cut by the move.</param>
    /// <param name="change">The move.</param>
    /// <param name="isRows">Whether it is one of the rows.</param>
    private static void Join(List<CellRange> ranges, List<bool> isCut, in CellAxisChange change, bool isRows)
    {
        // Another length or width can make a range fit to one that has been its neighbor before.
        var (back, isWider) = (new CellAxisChange(CellAxisChangeKind.Move, change.NewIndex, change.Count, change.First), new bool[ranges.Count].ToList());
        for (var i = 0; i < ranges.Count; i++)
        {
            for (var j = ranges.Count - 1; j > i; j--)
            {
                var (a, b) = (ranges[i], ranges[j]);
                var isBelow = (a.Column, a.ColumnEnd) == (b.Column, b.ColumnEnd) && (a.RowEnd == b.Row || b.RowEnd == a.Row);
                var isBeside = (a.Row, a.RowEnd) == (b.Row, b.RowEnd) && (a.ColumnEnd == b.Column || b.ColumnEnd == a.Column);
                if (!isBelow && !isBeside)
                {
                    continue;
                }

                var isAlong = isBelow == isRows;
                var line = isRows ? Math.Max(a.Row, b.Row) : Math.Max(a.Column, b.Column);
                if (isAlong ? back.Map(line) != back.Map(line - 1) + 1 || isWider[i] || isWider[j] : isCut[i] || isCut[j])
                {
                    ranges[i] = CellRange.FromEnds(Math.Min(a.Row, b.Row), Math.Min(a.Column, b.Column), Math.Max(a.RowEnd, b.RowEnd), Math.Max(a.ColumnEnd, b.ColumnEnd));
                    (isCut[i], isWider[i]) = (isCut[i] || isCut[j] || isAlong, isWider[i] || isWider[j] || !isAlong);
                    ranges.RemoveAt(j);
                    isCut.RemoveAt(j);
                    isWider.RemoveAt(j);

                    // The larger one can fit to one that was no neighbor before.
                    j = ranges.Count;
                }
            }
        }
    }

    /// <summary>Finds the active cell and the last range after all ranges have become others.</summary>
    private void Settle()
    {
        TakeLast();
        _ = TryCombine();
        FindActive();
        if (_last.IsEmpty)
        {
            TakeLast();
            _ = TryCombine();
        }
    }

    /// <summary>Finds the last range again among the others: the one with the active cell.</summary>
    private void TakeLast()
    {
        if (_active is not { } active || _source is not { Rows.Count: > 0, Columns.Count: > 0 })
        {
            _others.Clear();
            return;
        }

        if (_others is [var only])
        {
            // It can be the cell that has come to the place of all others.
            _others[0] = Shape(only);
            _active = active = FindFirst(active);
        }

        for (var i = 0; i < _others.Count; i++)
        {
            if (_others[i].Contains(active))
            {
                _last = _others[i];
                _others.RemoveAt(i);
                break;
            }
        }

        _from = _from.IsEmpty || !_last.Contains(_from) ? new CellRange(active) : _from;
        if (_others.Count >= MostRanges)
        {
            // Lines that were moved can cut each range into several. The ones that were selected last go.
            _others.RemoveRange(MostRanges - 1, _others.Count - MostRanges + 1);
        }
    }

    /// <summary>Takes ranges along with a change.</summary>
    /// <param name="ranges">The ranges. One can become several, and one whose lines have all gone is left out.</param>
    /// <param name="change">The change.</param>
    /// <param name="isRows">Whether it is one of the rows.</param>
    /// <param name="isCut">For a move, whether each of the new ranges is a part of one that was cut. Otherwise <see langword="null"/>.</param>
    internal static void Map(List<CellRange> ranges, in CellAxisChange change, bool isRows, out List<bool>? isCut)
    {
        isCut = change.Kind == CellAxisChangeKind.Move ? [] : null;
        Span<(int First, int End)> parts = stackalloc (int, int)[4];
        var count = ranges.Count;
        for (var i = 0; i < count; i++)
        {
            var range = ranges[i];
            var found = isRows ? change.Map(range.Row, range.RowEnd, parts) : change.Map(range.Column, range.ColumnEnd, parts);
            foreach (var (first, end) in parts[..found])
            {
                ranges.Add(isRows ? CellRange.FromEnds(first, range.Column, end, range.ColumnEnd) : CellRange.FromEnds(range.Row, first, range.RowEnd, end));
                isCut?.Add(found > 1);
            }
        }

        ranges.RemoveRange(0, count);
    }

    /// <summary>Gets where a cell is after a change. When it has gone, it is the one that has come to its place.</summary>
    private static CellPosition Map(CellPosition cell, in CellAxisChange change, bool isRows)
    {
        var line = change.Map(isRows ? cell.Row : cell.Column) is >= 0 and var next ? next : change.First;
        return isRows ? cell with { Row = line } : cell with { Column = line };
    }
}
