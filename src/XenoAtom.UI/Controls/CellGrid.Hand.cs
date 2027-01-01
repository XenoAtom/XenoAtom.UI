// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

// What the hand does beside selecting: the handle that fills, the frame that moves, and a formula that takes cells.
public partial class CellGrid
{
    // How near to the frame or the handle the hand takes it.
    private const double FrameReach = 3;
    private const double HandleReach = 6;

    private BindableList<CellMark>? _marks;
    private BindableList<CellPin>? _pins;
    private CellPosition _taken;

    /// <summary>Gets colored frames above the cells, such as those that a formula names.</summary>
    /// <example>
    /// <code>
    /// grid.Marks.Add(new CellMark(grid.Source, new CellRange(1, 1, 12, 1), ThemeColor.Ok) { HasGround = true });
    /// </code>
    /// </example>
    public BindableList<CellMark> Marks
    {
        get
        {
            if (_marks is null)
            {
                _marks = [];
                HasMarks = true;
            }

            return _marks;
        }
    }

    /// <summary>Gets the visuals that lie on the cells, such as a chart. The last one is above the others.</summary>
    /// <example>
    /// <code>
    /// var rain = new LineChart { Name = "Rain" };
    /// grid.Pins.Add(new CellPin(grid.Source, new CellRange(2, 5, 12, 6), rain));
    /// </code>
    /// </example>
    public BindableList<CellPin> Pins
    {
        get
        {
            if (_pins is null)
            {
                _pins = [];
                HasPins = true;
            }

            return _pins;
        }
    }

    /// <summary>Gets what was cut.</summary>
    [Bindable]
    internal partial CellMark? CutMark { get; private set; }

    /// <summary>Gets the cells where the hand would leave what it holds.</summary>
    [Bindable]
    internal partial CellRange? HandTarget { get; private set; }

    /// <summary>Gets the rows or columns before which the hand would leave the ones that it holds.</summary>
    [Bindable]
    internal partial (bool IsRow, int Line)? HandLine { get; private set; }

    [Bindable]
    private partial bool HasMarks { get; set; }

    [Bindable]
    private partial bool HasPins { get; set; }

    /// <summary>Gets the pins for a loop, or <see langword="null"/>.</summary>
    private BindableList<CellPin>? ShownPins => HasPins ? _pins : null;

    /// <summary>Gets the marks for a loop, or <see langword="null"/>.</summary>
    internal BindableList<CellMark>? ShownMarks => HasMarks ? _marks : null;

    /// <summary>Gets the range with the handle at its corner, or an empty one. Only one range can go on, and only where somebody can write.</summary>
    internal CellRange HandleRange => !IsEditing && Selection.Ranges is [var range] && CanEditActive() ? range : default;

    /// <summary>Finds what the hand would take at a place of the surface.</summary>
    private CellHand FindHand(PointF64 point)
    {
        using var untracked = Run.Untracked();
        if (GetHeldLines() is var (axis, first, count) && HitTestSurface(point) is { SeamAxis: null, Area: var area, Cell: var (row, column) } && area == (ReferenceEquals(axis, Source.Rows) ? CellArea.RowTitles : CellArea.ColumnTitles)
            && (area == CellArea.RowTitles ? row : column) is var line && line >= first && line < first + count)
        {
            return CellHand.MovesLines;
        }

        if (HandleRange is not { IsEmpty: false } range || _surface.Rows.Axis is null)
        {
            return CellHand.Selects;
        }

        var (offset, view) = (ScrollPart.Bind.Offset.Peek(), ScrollPart.Bind.Viewport.Peek());
        var x = Bind.IsRightToLeft.Peek() ? view.Width - point.X : point.X;
        if (GetPlace(_surface.Rows, range.Row, range.RowEnd, offset.Y) is not var (top, bottom) || GetPlace(_surface.Columns, range.Column, range.ColumnEnd, offset.X) is not var (start, end)
            || HitTestSurface(point).Area is not CellArea.Cells)
        {
            return CellHand.Selects;
        }

        if (Math.Abs(x - end) <= HandleReach && Math.Abs(point.Y - bottom) <= HandleReach)
        {
            return CellHand.Fills;
        }

        var isInside = x >= start - FrameReach && x <= end + FrameReach && point.Y >= top - FrameReach && point.Y <= bottom + FrameReach;
        var isNear = Math.Min(Math.Min(Math.Abs(x - start), Math.Abs(x - end)), Math.Min(Math.Abs(point.Y - top), Math.Abs(point.Y - bottom))) <= FrameReach;
        return isInside && isNear ? CellHand.Moves : CellHand.Selects;
    }

    /// <summary>Gets the selected rows or columns when the hand can move them by their titles.</summary>
    private (CellAxis Axis, int First, int Count)? GetHeldLines()
    {
        if (IsEditing || Selection.Ranges is not [var range] || range.IsWholeRows == range.IsWholeColumns)
        {
            return null;
        }

        var (axis, first, end) = range.IsWholeRows ? (Source.Rows, range.Row, range.RowEnd) : (Source.Columns, range.Column, range.ColumnEnd);
        end = Math.Min(end, axis.Count);
        return first < end && end - first < axis.Count && Source.CanMoveLines(axis) ? (axis, first, end - first) : null;
    }

    /// <summary>Finds between which lines the hand would leave the ones that it holds: where the next edge is.</summary>
    private (bool IsRow, int Line)? FindDropLine(in PressedCells pressed, PointF64 point)
    {
        if (GetHeldLines() is not var (axis, first, count))
        {
            return null;
        }

        var isRow = pressed.Area == CellArea.RowTitles;
        var (line, end) = isRow ? (pressed.Range.Row, pressed.Range.RowEnd) : (pressed.Range.Column, pressed.Range.ColumnEnd);
        var offset = ScrollPart.Bind.Offset.Peek();
        var place = isRow ? point.Y : Bind.IsRightToLeft.Peek() ? ScrollPart.Bind.Viewport.Peek().Width - point.X : point.X;
        line = GetPlace(isRow ? _surface.Rows : _surface.Columns, line, end, isRow ? offset.Y : offset.X) is var (start, stop) && place > (start + stop) / 2 ? Math.Min(end, axis.Count) : line;
        return (line >= first && line <= first + count) || Source.Merges?.IsTornBy(axis, first, count, line > first ? line - count : line) == true ? null : (isRow, line);
    }

    /// <summary>Lets the source do something with a press.</summary>
    private bool PressCell(CellPosition cell, in PointerEvent e)
    {
        if (!Source.IsLoaded(cell))
        {
            _surface.Loader.Retry(Source, cell);
            return false;
        }

        var range = Source.Merges?.Find(cell) ?? new CellRange(cell);
        if (GetBounds(range) is not { } bounds)
        {
            return false;
        }

        var point = e.GetPosition(this);
        return Source.Press(cell, new CellPress(new PointF64(point.X - bounds.Left, point.Y - bounds.Top), bounds.Size, e.ClickCount, e.Modifiers));
    }

    /// <summary>Somebody presses another cell while one is open.</summary>
    /// <returns>Whether the edit has ended, so that the press does what it always does.</returns>
    private bool LeaveCell(in PressedCells pressed, ref PointerEvent e)
    {
        var edit = Edit!;
        if (e.Button == PointerButton.Left && edit.Editor.TakesCells && pressed.Area != CellArea.Corner)
        {
            e.IsHandled = true;
            var known = FindPoint(edit);
            var extends = (e.Modifiers & KeyModifiers.Shift) != 0 && known is not null;
            _hand = CellHand.Points;
            _taken = extends ? known!.Value.From : pressed.Cell;
            _pointed = extends ? new CellRange(_taken) : pressed.Range;
            (_pressed, _pointer, _canPull) = ((pressed.Area, pressed.IsRowScrolled, pressed.IsColumnScrolled), e.PositionInWindow, default);
            PointTo(extends ? CellRange.Between(_taken, pressed.Cell) : pressed.Range, _taken, pressed.Cell, isNew: !extends, edit);
            return false;
        }

        if (EndEdit(keeps: true))
        {
            return true;
        }

        // The value is wrong, so the keys go back to it.
        e.IsHandled = true;
        _ = edit.Editor.Visual.FocusFirst();
        return false;
    }

    // What was pressed first when somebody points: a cell, or whole rows and columns.
    private CellRange _pointed;

    private void DragTo(in PressedCells pressed, PointF64 point)
    {
        switch (_hand)
        {
            case CellHand.Points when Edit is { } edit:
                var from = _pointed;
                var range = CellRange.FromEnds(
                    Math.Min(from.Row, pressed.Range.Row), Math.Min(from.Column, pressed.Range.Column), Math.Max(from.RowEnd, pressed.Range.RowEnd), Math.Max(from.ColumnEnd, pressed.Range.ColumnEnd));
                if (_point is { } known && known.To != pressed.Cell)
                {
                    PointTo(range, _taken, pressed.Cell, isNew: false, edit);
                }

                break;
            case CellHand.Moves:
                HandTarget = FindMoved(pressed.Cell);
                break;
            case CellHand.MovesLines:
                HandLine = FindDropLine(pressed, point);
                break;
            case CellHand.Fills:
                HandTarget = FindFilled(pressed.Cell, point);
                break;
        }
    }

    /// <summary>Gets where the selected range goes when the hand has carried the cell where it was taken to another one.</summary>
    private CellRange? FindMoved(CellPosition cell)
    {
        var (source, origin) = (Source, Selection.Last);
        var there = origin.Clamp(source.Rows, source.Columns);
        var taken = new CellPosition(Math.Clamp(_taken.Row, there.Row, there.RowEnd - 1), Math.Clamp(_taken.Column, there.Column, there.ColumnEnd - 1));
        var row = origin.IsWholeColumns ? 0 : Math.Clamp(there.Row + cell.Row - taken.Row, 0, source.Rows.Count - there.RowCount);
        var column = origin.IsWholeRows ? 0 : Math.Clamp(there.Column + cell.Column - taken.Column, 0, source.Columns.Count - there.ColumnCount);
        return new CellPosition(row, column) == origin.Start ? null : new CellRange(row, column, origin.RowCount, origin.ColumnCount);
    }

    /// <summary>Gets the range over which the selected one goes on up to a cell. It goes where the hand is farther away.</summary>
    private CellRange? FindFilled(CellPosition cell, PointF64 point)
    {
        var source = Source;
        var seed = Selection.Last.Clamp(source.Rows, source.Columns);
        var offset = ScrollPart.Bind.Offset.Peek();
        var x = Bind.IsRightToLeft.Peek() ? ScrollPart.Bind.Viewport.Peek().Width - point.X : point.X;
        var (down, across) = (0d, 0d);
        if (cell.Row < seed.Row || cell.Row >= seed.RowEnd)
        {
            down = GetPlace(_surface.Rows, seed.Row, seed.RowEnd, offset.Y) is var (top, bottom) ? Math.Max(1, Math.Max(top - point.Y, point.Y - bottom)) : double.MaxValue;
        }

        if (cell.Column < seed.Column || cell.Column >= seed.ColumnEnd)
        {
            across = GetPlace(_surface.Columns, seed.Column, seed.ColumnEnd, offset.X) is var (start, end) ? Math.Max(1, Math.Max(start - x, x - end)) : double.MaxValue;
        }

        return down == 0 && across == 0 ? null : down >= across
            ? CellRange.FromEnds(Math.Min(cell.Row, seed.Row), seed.Column, Math.Max(cell.Row + 1, seed.RowEnd), seed.ColumnEnd)
            : CellRange.FromEnds(seed.Row, Math.Min(cell.Column, seed.Column), seed.RowEnd, Math.Max(cell.Column + 1, seed.ColumnEnd));
    }

    /// <summary>The hand has let go of what it held.</summary>
    private void Drop(in PointerEvent e)
    {
        var (hand, target, line, isDragged) = (_hand, Bind.HandTarget.Peek(), Bind.HandLine.Peek(), e.IsDragging);
        (HandTarget, HandLine) = (null, null);
        if (hand == CellHand.Points)
        {
            return;
        }

        if (!isDragged)
        {
            // It was a click after all.
            if (hand is CellHand.Moves or CellHand.MovesLines && FindPressed(e.GetPosition(_surface), null) is { } pressed)
            {
                _ = Select(pressed, e.Modifiers);
            }

            return;
        }

        if (hand == CellHand.MovesLines)
        {
            if (line is var (_, before) && GetHeldLines() is var (axis, first, count))
            {
                _ = MoveLines(axis, first, count, before > first ? before - count : before);
            }

            return;
        }

        if (target is not { } range)
        {
            return;
        }

        var copies = (e.Modifiers & (ItemsView.GetPrimaryKey(this) == KeyModifiers.System ? KeyModifiers.Alt : KeyModifiers.Control)) != 0;
        _ = hand == CellHand.Moves ? Move(Source, Selection.Last, range.Start, copies) : Fill(Selection.Last.Clamp(Source.Rows, Source.Columns), range, turnsSeries: copies);
    }

    /// <summary>Goes on with the selected range as far down as the cells beside it go.</summary>
    private void FillBesideNeighbor()
    {
        var source = Source;
        var seed = Selection.Last.Clamp(source.Rows, source.Columns);
        foreach (var column in (ReadOnlySpan<int>)[seed.Column - 1, seed.ColumnEnd])
        {
            var beside = new CellPosition(seed.RowEnd, column);
            if (column < 0 || column >= source.Columns.Count || beside.Row >= source.Rows.Count || !source.IsLoaded(beside) || source.IsEmpty(beside))
            {
                continue;
            }

            var end = source.FindEdge(beside, CellDirection.Down, toFilled: false)?.Row ?? source.Rows.Count;
            _ = Fill(seed, CellRange.FromEnds(seed.Row, seed.Column, end, seed.ColumnEnd), turnsSeries: false);
            return;
        }
    }
}
