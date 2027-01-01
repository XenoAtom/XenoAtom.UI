// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;
using System.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

public partial class CellGrid
{
    // Nobody waits for more, and no clipboard takes it.
    private const long MostCopied = 5_000_000;

    private CellSelectionMode _shownMode = CellSelectionMode.Ranges;

    // What the hand has pressed and makes larger: the cells, or the titles of rows or columns.
    private (CellArea Area, bool IsRowScrolled, bool IsColumnScrolled)? _pressed;
    private CellHand _hand;

    // Whether the last key was Esc.
    private bool _leavesWithTab;
    private PointF64 _pointer;
    private UITimer? _pull;

    // A press near an edge does not scroll before the pointer was away from it.
    private (bool Across, bool Down) _canPull;

    // A finger selects when it goes up, because until then it can scroll.
    private bool _isTouched;

    /// <summary>Gets which cells are selected.</summary>
    public CellSelection Selection { get; }

    /// <summary>Gets or sets what can be selected. By default several ranges.</summary>
    [Bindable, DefaultValue(CellSelectionMode.Ranges)]
    public partial CellSelectionMode SelectionMode { get; set; } = CellSelectionMode.Ranges;

    /// <summary>Somebody wants to use a cell: with a double click, or with Enter. While nobody listens, Enter belongs to what is around the grid, such as the main button of a dialog.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<CellPosition>>? Activated;

    /// <summary>Somebody copies the selected cells.</summary>
    [RoutedEvent]
    public partial event EventHandler<CellCopyingEventArgs>? Copying;

    /// <summary>Selects a cell and brings it into view.</summary>
    /// <param name="cell">The cell.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such cell.</exception>
    public void GoTo(CellPosition cell)
    {
        VerifyAccess();
        Selection.Set(cell);
        Reveal(cell);
    }

    /// <summary>Copies the selected cells as a text with a tab between two cells. Other spreadsheets understand it. Hidden rows and columns are left out.</summary>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>
    /// Whether they are in the clipboard. They are not when nothing is selected, when several ranges have neither the same rows nor the same columns, when it is more than 5,000,000 cells, when a
    /// handler of <see cref="Copying"/> has done it, or when there is no clipboard. They are not either when rows or columns come or go while it waits for cells, or when the source does not have them
    /// after <see cref="CellSource.LoadAsync"/>.
    /// </returns>
    /// <remarks>
    /// Of whole rows and columns it copies what is in the <see cref="CellSource.UsedRange"/>. Cells that are not loaded yet are asked from the source, some after the others, and the task fails with what
    /// <see cref="CellSource.LoadAsync"/> throws.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The task fails with it when the system refuses, for example because another program holds the clipboard.</exception>
    /// <exception cref="OperationCanceledException">The task ends with it when the wait has ended, or the application.</exception>
    public Task<bool> CopyAsync(CancellationToken cancellationToken = default) => CopyAsync(isByKey: false, cancellationToken);

    private async Task<bool> CopyAsync(bool isByKey, CancellationToken cancellationToken)
    {
        VerifyAccess();
        if (SystemWindow?.Application?.Clipboard is not { } clipboard || PlanCopy() is not { } plan)
        {
            return false;
        }

        while (plan.Read() is { } missing)
        {
            try
            {
                foreach (var range in missing)
                {
                    await plan.Source.LoadAsync(range, cancellationToken).ConfigureAwait(true);
                }
            }
            catch (Exception exception) when (isByKey && exception is not OperationCanceledException)
            {
                // When the grid has gone in the meantime, nobody waits for the cells.
                if (SystemWindow is not null)
                {
                    Refuse(new CellAddress(plan.Source, Selection.Active ?? default), UIStrings.Of(this).CellsNotLoaded);
                }

                return false;
            }

            if (SystemWindow is null || !plan.CanGoOn(missing))
            {
                return false;
            }
        }

        var copy = plan.ToEvent();
        Raise(CopyingEvent, copy);
        if (copy.IsHandled)
        {
            return false;
        }

        var cut = CutMark;
        await clipboard.SetAsync(copy.Data, cancellationToken).ConfigureAwait(true);
        if (ReferenceEquals(cut, CutMark))
        {
            // The clipboard has something else now, also when it is the same text.
            _ = EndCut();
        }

        return true;
    }

    /// <summary>A drag selects cells, also in something that somebody can carry.</summary>
    internal override bool UsesDrag => true;

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        using var untracked = Run.Untracked();
        if (SelectionMode == CellSelectionMode.None)
        {
            return;
        }

        // The keys always have a cell: the one where they were, or the first one in view. Who comes with the keyboard sees it.
        if (Selection.Active is not { } active)
        {
            GoToFirst();
        }
        else if (SystemWindow!.IsFocusVisible)
        {
            Reveal(active);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Key == Key.Escape && _pressed is not null)
        {
            e.IsHandled = true;
            _pull?.Stop();
            FieldHelper.Clear(ref _pressed);
            (HandTarget, HandLine) = (null, null);
            if (_hand == CellHand.Selects)
            {
                Selection.CancelPress();
            }

            return;
        }

        if (e.Key == Key.Escape && e.Modifiers == KeyModifiers.None && EndCut())
        {
            e.IsHandled = true;
            return;
        }

        // Esc and then Tab leaves the cells, as it leaves an editor. The arrows still work after Esc.
        var leaves = _leavesWithTab;
        _leavesWithTab = e.Key == Key.Escape || (leaves && e.Key == Key.None);
        if (HasCommand(e) || !IsFocused)
        {
            // The app has given this key to a command of the grid, or it was for the field in a cell.
            return;
        }

        using var untracked = Run.Untracked();
        if (SelectionMode == CellSelectionMode.None)
        {
            ScrollPart.ScrollWithKey(ref e);
            return;
        }

        var primary = ItemsView.GetPrimaryKey(this);
        var (modifiers, source) = (e.Modifiers, Source);
        if ((modifiers & ~(KeyModifiers.Shift | KeyModifiers.Control | primary | KeyModifiers.Alt)) != 0 || source.Rows.VisibleCount == 0 || source.Columns.VisibleCount == 0)
        {
            return;
        }

        var extends = (modifiers & KeyModifiers.Shift) != 0;
        var isFar = (modifiers & (KeyModifiers.Control | primary)) != 0;
        var isAlt = (modifiers & KeyModifiers.Alt) != 0;
        e.IsHandled = true;
        switch (e.Key)
        {
            case Key.Up or Key.Down when modifiers == (KeyModifiers.Alt | KeyModifiers.Shift) && OpenActive(e.Key == Key.Down):
                break;
            case Key.Up or Key.Down or Key.Left or Key.Right when !isAlt:
                var direction = e.Key switch
                {
                    Key.Up => CellDirection.Up,
                    Key.Down => CellDirection.Down,
                    _ => (e.Key == Key.Right) != IsRightToLeft ? CellDirection.End : CellDirection.Start,
                };
                Move(direction, isFar, extends);
                break;
            case Key.PageUp or Key.PageDown when !isFar:
                MovePage(e.Key == Key.PageDown, isAcross: isAlt, extends);
                break;
            case Key.Home or Key.End when !isAlt:
                MoveToEnd(e.Key == Key.End, isFar, extends);
                break;
            case Key.A when modifiers == primary:
                SelectAll();
                break;
            case Key.Space when modifiers == KeyModifiers.Control && Selection.Last is { IsEmpty: false } range:
                Selection.Replace(CellRange.Columns(range.Column, range.ColumnCount), Selection.Active);
                break;
            case Key.Space when modifiers == KeyModifiers.Shift && Selection.Last is { IsEmpty: false } range:
                Selection.Replace(CellRange.Rows(range.Row, range.RowCount), Selection.Active);
                break;
            case Key.C when modifiers == primary:
            case Key.Insert when modifiers == KeyModifiers.Control:
                if (!e.IsRepeat)
                {
                    CopyByKey();
                }

                break;
            case Key.X when modifiers == primary && CanWriteActive():
            case Key.Delete when modifiers == KeyModifiers.Shift && CanWriteActive():
                if (!e.IsRepeat && CreateCut() is { } cut)
                {
                    ClipboardWriter.Write(SystemWindow?.Application?.Clipboard, cut);
                }

                break;
            case Key.V when modifiers == primary && CanWriteActive():
            case Key.Insert when modifiers == KeyModifiers.Shift && CanWriteActive():
                PasteByKey();
                break;
            case Key.D when modifiers == primary && CanWriteActive():
                _ = FillSelected(isDown: true);
                break;
            case Key.R when modifiers == primary && CanWriteActive():
                _ = FillSelected(isDown: false);
                break;
            case Key.Z when modifiers == primary && History is { CanUndo: true }:
                Restore(isUndone: true);
                break;
            case Key.Z when modifiers == (primary | KeyModifiers.Shift) && History is { CanRedo: true }:
            case Key.Y when modifiers == KeyModifiers.Control && History is { CanRedo: true }:
                Restore(isUndone: false);
                break;
            case Key.F2 when modifiers == KeyModifiers.None && CanEditActive():
                _ = BeginEdit();
                break;
            case Key.Delete when modifiers == KeyModifiers.None && CanWriteActive():
                _ = Clear();
                break;
            case Key.Backspace when modifiers == KeyModifiers.None && CanEditActive():
                _ = BeginEdit(new CellEditStart(CellEditMode.Enter, ""));
                break;
            case Key.Enter when modifiers == KeyModifiers.None && Selection.Active is { } missing && !Source.IsLoaded(missing):
                _ = _surface.Loader.Retry(Source, missing);
                break;
            case Key.Enter when modifiers is KeyModifiers.None or KeyModifiers.Shift && CanWriteActive():
                _ = GoOn(isTab: false, extends);
                break;
            case Key.Tab when modifiers is KeyModifiers.None or KeyModifiers.Shift && !leaves && Bind.AcceptsTab.Peek() && CanWriteActive():
                // At the end of a row the keyboard leaves the grid, as from each control.
                e.IsHandled = GoOn(isTab: true, extends);
                break;
            case Key.Enter when modifiers == KeyModifiers.None && HasListener(ActivatedEvent) && Selection.Active is { } active:
                if (!e.IsRepeat)
                {
                    Raise(ActivatedEvent, new ChosenEventArgs<CellPosition>(active));
                }

                break;
            default:
                e.IsHandled = false;
                break;
        }
    }

    private void SelectAll()
    {
        if (SelectionMode == CellSelectionMode.One)
        {
            return;
        }

        // First what is in use, and with the same key again all.
        var active = Selection.Active;
        var used = Source.UsedRange is { IsEmpty: false } range && (active is not { } cell || range.Contains(cell)) ? range : CellRange.All;
        used = Selection.Last.Contains(used) ? CellRange.All : used;
        Selection.Replace(used, active);
    }

    private void GoToFirst()
    {
        var (rows, columns) = (_surface.Rows, _surface.Columns);
        if (Source.Rows.VisibleCount > 0 && Source.Columns.VisibleCount > 0)
        {
            var offset = ScrollPart.Offset;
            Go(new CellPosition(FindFirst(rows, Source.Rows, offset.Y), FindFirst(columns, Source.Columns, offset.X)), extends: false);
        }
    }

    /// <summary>Gets the first line that is completely in view.</summary>
    private static int FindFirst(CellLines lines, CellAxis axis, double offset)
    {
        var part = lines.Scrolled;
        if (!ReferenceEquals(lines.Axis, axis) || part.Count == 0 || offset <= 0)
        {
            return axis.GetVisible(0);
        }

        var line = Math.Max(0, part.Find(offset));
        return part.GetPlace(line) < offset ? GetNext(axis, line, 1) : line;
    }

    /// <summary>Gets a line some lines further, without those that are hidden. At the end it is the last one.</summary>
    private static int GetNext(CellAxis axis, int line, int count)
    {
        if (axis.VisibleCount == 0)
        {
            return line;
        }

        // A hidden one is between two others.
        var number = axis.CountVisibleBefore(line) + count - (count > 0 && axis.IsHidden(line) ? 1 : 0);
        return axis.GetVisible(Math.Clamp(number, 0, axis.VisibleCount - 1));
    }

    /// <summary>Goes to a cell, or makes the last range go up to it.</summary>
    /// <returns>Whether something else is selected now.</returns>
    private bool Go(CellPosition cell, bool extends)
    {
        FieldHelper.Clear(ref _tabbed);
        if (extends)
        {
            var isOther = Selection.ExtendTo(new CellRange(cell), cell);
            Reveal(cell);
            return isOther;
        }

        Selection.GoTo(cell);
        Reveal(cell);
        return true;
    }

    /// <summary>Scrolls to a cell. In a whole row nobody wants to go to another column.</summary>
    private void Reveal(CellPosition cell)
    {
        var range = Source.Merges?.Find(cell) ?? new CellRange(cell);
        range = Selection.Last is { IsEmpty: false } last && SelectionMode != CellSelectionMode.Rows
            ? last.IsWholeRows ? CellRange.Rows(range.Row, range.RowCount) : last.IsWholeColumns ? CellRange.Columns(range.Column, range.ColumnCount) : range
            : range;
        ScrollTo(range);
    }

    private void Move(CellDirection direction, bool isFar, bool extends)
    {
        if (Selection.Active is null)
        {
            GoToFirst();
            return;
        }

        var isVertical = direction is CellDirection.Up or CellDirection.Down;
        if (extends && (isVertical ? Selection.Last.IsWholeColumns : Selection.Last.IsWholeRows))
        {
            // It has all of them already.
            return;
        }

        var (axis, step) = (isVertical ? Source.Rows : Source.Columns, direction is CellDirection.Down or CellDirection.End ? 1 : -1);
        var begin = extends ? Selection.End : Selection.Lane;
        while (true)
        {
            // Merged cells are one: the next one is behind all of them.
            var line = isVertical ? begin.Row : begin.Column;
            if (Source.Merges?.Find(begin) is { } merged && (!extends || isFar))
            {
                line = (step > 0, isVertical) switch
                {
                    (true, true) => merged.RowEnd - 1,
                    (true, false) => merged.ColumnEnd - 1,
                    (false, true) => merged.Row,
                    (false, false) => merged.Column,
                };
            }

            var start = isVertical ? begin with { Row = line } : begin with { Column = line };
            line = GetNext(axis, line, step);
            var next = isVertical ? begin with { Row = line } : begin with { Column = line };
            next = isFar ? FindFar(start, next, direction, axis) : next;
            if (Go(next, extends) || next == begin)
            {
                return;
            }

            // The range is the same because it has merged cells at its end. So it goes on behind them.
            begin = next;
        }
    }

    /// <summary>Gets where Ctrl and an arrow go: to the last filled cell before a gap, to the first one after it, or to the end.</summary>
    private CellPosition FindFar(CellPosition begin, CellPosition next, CellDirection direction, CellAxis axis)
    {
        if (next == begin)
        {
            return begin;
        }

        var isVertical = direction is CellDirection.Up or CellDirection.Down;
        var isForward = direction is CellDirection.Down or CellDirection.End;
        var source = Source;
        var last = axis.GetVisible(isForward ? axis.VisibleCount - 1 : 0);
        var end = isVertical ? begin with { Row = last } : begin with { Column = last };
        if (!source.IsLoaded(Selection.FindFirst(next)))
        {
            // Nobody knows where the cells go on.
            return next;
        }

        if (IsFilled(begin) && IsFilled(next))
        {
            if (source.FindEdge(next, direction, toFilled: false) is not { } empty)
            {
                return end;
            }

            // The one before the gap.
            var line = Math.Clamp(isVertical ? empty.Row : empty.Column, 0, axis.Count - 1);
            line = isForward ? GetNext(axis, line, -1) : GetNext(axis, line, 1);
            return isVertical ? begin with { Row = line } : begin with { Column = line };
        }

        if (IsFilled(next))
        {
            return next;
        }

        // What nobody can see is not where the keys go.
        var found = source.FindEdge(next, direction, toFilled: true);
        while (found is { } cell && axis.IsHidden(isVertical ? cell.Row : cell.Column))
        {
            found = source.FindEdge(cell, direction, toFilled: true);
        }

        return found ?? end;

        bool IsFilled(CellPosition cell) => Selection.FindFirst(cell) is var first && source.IsLoaded(first) && !source.IsEmpty(first);
    }

    private void MovePage(bool isForward, bool isAcross, bool extends)
    {
        if (Selection.Active is null)
        {
            GoToFirst();
            return;
        }

        var (lines, axis) = isAcross ? (_surface.Columns, Source.Columns) : (_surface.Rows, Source.Rows);
        if (!ReferenceEquals(lines.Axis, axis) || (extends && (isAcross ? Selection.Last.IsWholeRows : Selection.Last.IsWholeColumns)))
        {
            return;
        }

        var begin = extends ? Selection.End : Selection.Lane;
        var line = isAcross ? begin.Column : begin.Row;
        var way = isForward ? lines.ScrolledView : -lines.ScrolledView;
        var place = lines.GetEdge(axis, line);

        // A line that is higher than the view is passed in one step too.
        var next = lines.Find(axis, Math.Clamp(place + way, 0, Math.Max(0, lines.GetEdge(axis, axis.Count) - .01)));
        next = next < 0 || next == line ? GetNext(axis, line, isForward ? 1 : -1) : next;
        way = lines.GetEdge(axis, next) - place;
        ScrollPart.ScrollBy(isAcross ? way : 0, isAcross ? 0 : way, Motion.None);
        _ = Go(isAcross ? begin with { Column = next } : begin with { Row = next }, extends);
    }

    private void MoveToEnd(bool isEnd, bool isFar, bool extends)
    {
        var (rows, columns) = (Source.Rows, Source.Columns);
        if (rows.VisibleCount == 0 || columns.VisibleCount == 0)
        {
            return;
        }

        var used = (Source.UsedRange ?? CellRange.All).Clamp(rows, columns);
        var begin = Selection.Active is null ? default : extends ? Selection.End : Selection.Lane;
        var column = isEnd ? FindLast(columns, used.ColumnEnd) : columns.GetVisible(0);
        var row = !isFar ? begin.Row : isEnd ? FindLast(rows, used.RowEnd) : rows.GetVisible(0);
        _ = Go(new CellPosition(row, column), extends);
        if (!isEnd)
        {
            // The first cell can be one that always stays in view. What is scrolled goes to its start too.
            var (toRow, toColumn) = (isFar ? FindScrolled(rows, Frozen.Rows) : row, FindScrolled(columns, Frozen.Columns));
            ScrollTo(new CellRange(row, column, Math.Max(row, toRow) - row + 1, Math.Max(column, toColumn) - column + 1));
        }

        static int FindScrolled(CellAxis axis, int frozen) => axis.GetVisible(Math.Min(axis.CountVisibleBefore(Math.Min(frozen, axis.Count)), axis.VisibleCount - 1));

        static int FindLast(CellAxis axis, int end) => axis.GetVisible(Math.Clamp(axis.CountVisibleBefore(end) - 1, 0, axis.VisibleCount - 1));
    }

    private void SelectByPress(ref PointerEvent e)
    {
        if (_pressed is not null)
        {
            // Another button, while the first one selects.
            e.IsHandled = true;
            return;
        }

        if (SelectionMode == CellSelectionMode.None || e.Button is not (PointerButton.Left or PointerButton.Right) || FindPressed(e.GetPosition(_surface), null) is not { } pressed)
        {
            return;
        }

        if (IsEditing && !LeaveCell(pressed, ref e))
        {
            return;
        }

        if (e.Button == PointerButton.Right)
        {
            // A menu is for what is selected, and for the cell under the pointer otherwise.
            if (!IsSelected(pressed.Range))
            {
                Select(pressed, e.Modifiers & ~KeyModifiers.Shift);
            }

            return;
        }

        e.IsHandled = true;
        if (e.Kind == PointerKind.Touch)
        {
            _isTouched = true;
            return;
        }

        var hand = FindHand(e.GetPosition(_surface));
        hand = hand == CellHand.MovesLines && e.Modifiers != KeyModifiers.None ? CellHand.Selects : hand;
        if (e.ClickCount == 2 && e.Modifiers == KeyModifiers.None && (hand == CellHand.Fills || pressed.Area == CellArea.Cells))
        {
            if (hand == CellHand.Fills)
            {
                FillBesideNeighbor();
            }
            else
            {
                Activate();
            }

            return;
        }

        if (hand == CellHand.Selects && pressed.Area == CellArea.Cells && PressCell(pressed.Cell, e))
        {
            return;
        }

        _hand = hand;
        if (hand != CellHand.Selects)
        {
            // What moves is taken where the hand is, so it stays under it.
            (_taken, _pressed, _pointer, _canPull) = (pressed.Cell, (hand == CellHand.MovesLines ? pressed.Area : CellArea.Cells, pressed.IsRowScrolled, pressed.IsColumnScrolled), e.PositionInWindow, default);
            return;
        }

        Selection.StartPress();
        if (Select(pressed, e.Modifiers))
        {
            (_pressed, _pointer, _canPull) = ((pressed.Area, pressed.IsRowScrolled, pressed.IsColumnScrolled), e.PositionInWindow, default);
        }
        else
        {
            Selection.EndPress();
        }
    }

    private void SelectByMove(ref PointerEvent e)
    {
        if (_pressed is null)
        {
            return;
        }

        e.IsHandled = true;
        _pointer = e.PositionInWindow;
        if (!e.IsDragging)
        {
            return;
        }

        SelectToPointer();
        if (_pressed is not null && GetPull() != default)
        {
            if (_pull is not { IsRunning: true })
            {
                (_pull ??= new UITimer(EdgeScroll.Interval, Pull) { IsRepeating = true }).Start();
            }
        }
        else
        {
            _pull?.Stop();
        }
    }

    private void SelectByRelease(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        var isTouched = _isTouched;
        _isTouched = false;
        if (isTouched && e is { IsInside: true, IsDragging: false } && FindPressed(e.GetPosition(_surface), null) is { } pressed)
        {
            e.IsHandled = true;
            if (e.ClickCount == 2 && pressed.Area == CellArea.Cells)
            {
                Activate();
            }
            else if (pressed.Area != CellArea.Cells || !PressCell(pressed.Cell, e))
            {
                _ = Select(pressed, e.Modifiers);
            }
        }

        e.IsHandled |= _pressed is not null;
        if (_pressed is not null && _hand != CellHand.Selects)
        {
            Drop(e);
        }

        EndPress();
    }

    private void EndPress()
    {
        _isTouched = false;
        _pull?.Stop();
        if (_pressed is not null)
        {
            FieldHelper.Clear(ref _pressed);
            (HandTarget, HandLine) = (null, null);
            if (_hand == CellHand.Selects)
            {
                Selection.EndPress();
            }
        }
    }

    private void Activate()
    {
        if (CanEditActive())
        {
            _ = BeginEdit();
        }
        else if (HasListener(ActivatedEvent) && Selection.Active is { } active)
        {
            Raise(ActivatedEvent, new ChosenEventArgs<CellPosition>(active));
        }
    }

    /// <summary>Selects what was pressed.</summary>
    /// <returns>Whether the hand can make it larger.</returns>
    private bool Select(in PressedCells pressed, KeyModifiers modifiers)
    {
        var selection = Selection;
        FieldHelper.Clear(ref _tabbed);
        if ((modifiers & KeyModifiers.Shift) != 0 && selection.Active is not null)
        {
            _ = selection.ExtendTo(pressed.Range, pressed.Cell);
            return true;
        }

        if ((modifiers & ItemsView.GetPrimaryKey(this)) == 0 || SelectionMode is not (CellSelectionMode.Ranges or CellSelectionMode.Rows))
        {
            selection.Replace(pressed.Range, pressed.Cell);
        }
        else if (!IsSelected(pressed.Range))
        {
            if (!selection.TryAdd(pressed.Range, pressed.Cell))
            {
                return false;
            }
        }
        else
        {
            // The last one stays: nobody wants to lose where the keys are.
            return !(selection.Ranges is [var only] && pressed.Range.Contains(only)) && selection.TryTake(pressed.Range);
        }

        if (pressed.Area != CellArea.Cells)
        {
            // From the title of a group a range goes on with the whole group.
            selection.SetFrom(pressed.Range);
        }

        return true;
    }

    private bool IsSelected(CellRange range)
    {
        foreach (var selected in Selection.Span)
        {
            if (selected.Contains(range))
            {
                return true;
            }
        }

        return false;
    }

    private void SelectToPointer()
    {
        var origin = _surface.GetPositionInWindow();
        var pointer = ScrollPart.ToLayout(_pointer);
        var point = new PointF64(pointer.X - origin.X, pointer.Y - origin.Y);
        if (_hand == CellHand.Selects && Selection.IsPressLost)
        {
            EndPress();
        }
        else if (FindPressed(point, _pressed) is { } pressed)
        {
            if (_hand == CellHand.Selects)
            {
                _ = Selection.ExtendTo(pressed.Range, pressed.Cell);
            }
            else
            {
                DragTo(pressed, point);
            }
        }
    }

    /// <summary>Finds what is under the pointer.</summary>
    /// <param name="point">The place in the surface.</param>
    /// <param name="begin">What was pressed. Then a place outside of the cells is the nearest one in them.</param>
    private PressedCells? FindPressed(PointF64 point, (CellArea Area, bool IsRowScrolled, bool IsColumnScrolled)? begin)
    {
        var (rows, columns) = (_surface.Rows, _surface.Columns);
        var (offset, view) = (GetSeenOffset(), ScrollPart.Bind.Viewport.Peek());
        var x = Bind.IsRightToLeft.Peek() ? view.Width - point.X : point.X;
        var (y, max) = (point.Y, ScrollPart.PeekMaxOffset());
        if (begin is var (_, isRowScrolled, isColumnScrolled))
        {
            (x, y) = (columns.Clamp(x, offset.X, max.X, isColumnScrolled), rows.Clamp(y, offset.Y, max.Y, isRowScrolled));
        }

        if (rows.Axis is null || rows.HitTest(y, offset.Y) is not var (rowPart, row, _) || columns.HitTest(x, offset.X) is not var (columnPart, column, _))
        {
            return null;
        }

        var area = begin?.Area ?? CellPane.GetArea(rowPart.Kind, columnPart.Kind);
        if (area is CellArea.None or CellArea.RowOutlines or CellArea.ColumnOutlines)
        {
            return null;
        }

        var source = _surface.GetPane(rowPart.Kind, columnPart.Kind)?.Source;
        var cell = new CellPosition(row, column);
        var merged = source?.Merges?.Find(cell) ?? new CellRange(cell);
        var range = area switch
        {
            CellArea.ColumnTitles => CellRange.Columns(merged.Column, merged.ColumnCount),
            CellArea.RowTitles => CellRange.Rows(merged.Row, merged.RowCount),
            CellArea.Corner => CellRange.All,
            _ => merged,
        };

        // The keys go on from a cell that can be seen.
        cell = area switch
        {
            CellArea.Cells => merged.Start,
            _ => new CellPosition(
                area == CellArea.RowTitles ? merged.Row : FindFirst(rows, rows.Axis, offset.Y),
                area == CellArea.ColumnTitles ? merged.Column : FindFirst(columns, columns.Axis!, offset.X)),
        };
        return new PressedCells(area, range, cell, rowPart.Kind == CellPartKind.Scrolled, columnPart.Kind == CellPartKind.Scrolled);
    }

    private (double Across, double Down) GetPull()
    {
        if (_pressed is not var (area, isRowScrolled, isColumnScrolled))
        {
            return default;
        }

        var (origin, pointer) = (_surface.GetPositionInWindow(), ScrollPart.ToLayout(_pointer));
        var (offset, max) = (ScrollPart.Bind.Offset.Peek(), ScrollPart.PeekMaxOffset());
        var (x, y) = (pointer.X - origin.X, pointer.Y - origin.Y);
        x = Bind.IsRightToLeft.Peek() ? ScrollPart.Bind.Viewport.Peek().Width - x : x;
        return (
            area is CellArea.Cells or CellArea.ColumnTitles ? GetPull(_surface.Columns, x, offset.X, max.X, isColumnScrolled, ref _canPull.Across) : 0,
            area is CellArea.Cells or CellArea.RowTitles ? GetPull(_surface.Rows, y, offset.Y, max.Y, isRowScrolled, ref _canPull.Down) : 0);

        static double GetPull(CellLines lines, double place, double offset, double max, bool isFromScrolled, ref bool canPull)
        {
            var (start, end) = lines.Scrolled.Seen;
            var speed = EdgeScroll.GetSpeed(place, start, end);
            canPull |= speed == 0 || place < start || place > end;

            // Who has pressed a cell that stays goes over the edge to the others, and nothing scrolls until they are at the other edge.
            return canPull && (isFromScrolled || speed > 0) && EdgeScroll.CanScroll(speed, offset, max) ? speed : 0;
        }
    }

    private void Pull()
    {
        var (across, down) = GetPull();
        if ((across == 0 && down == 0) || SystemWindow is null)
        {
            _pull!.Stop();
            return;
        }

        var seconds = EdgeScroll.Interval.TotalSeconds;
        ScrollPart.ScrollBy(across * seconds, down * seconds, Motion.None);
        SelectToPointer();
    }

    /// <summary>Like a handler of an event: nobody waits for the end.</summary>
    private async void CopyByKey()
    {
        try
        {
            _ = await CopyAsync(isByKey: true, CancellationToken.None);
        }
        catch (Exception exception) when (exception is InvalidOperationException or OperationCanceledException)
        {
            // The system does not take it, for example because another program holds the clipboard, or the application ends.
        }
    }

    /// <summary>Finds what to copy, or <see langword="null"/> when nobody can copy what is selected.</summary>
    private CellCopy? PlanCopy()
    {
        using var untracked = Run.Untracked();
        var source = Source;
        var ranges = new List<CellRange>();
        var count = 0L;
        foreach (var selected in Selection.Span)
        {
            var range = selected;
            if (range.RowCount == CellRange.ToEnd || range.ColumnCount == CellRange.ToEnd)
            {
                // Nobody wants a million empty lines.
                range = range.Intersect(source.UsedRange ?? CellRange.All) ?? default;
            }

            range = range.Clamp(source.Rows, source.Columns);
            if (!range.IsEmpty)
            {
                ranges.Add(range);
                count += CellSelection.CountVisible(range, source.Rows, source.Columns);
            }
        }

        return count is 0 or > MostCopied ? null : CellCopy.Create(source, ranges);
    }

    /// <summary>Gets what is selected for the clipboard, or <see langword="null"/> when nobody can cut it now.</summary>
    private CellCopyingEventArgs? CreateCopy()
    {
        using var untracked = Run.Untracked();
        if (PlanCopy() is not { } copy)
        {
            return null;
        }

        if (copy.Read() is { Count: > 0 } missing)
        {
            _ = RefuseMissing(Source, missing[0].Start);
            return null;
        }

        return copy.ToEvent();
    }

    /// <summary>What is under the pointer: a cell, or the title of rows or columns.</summary>
    private readonly record struct PressedCells(CellArea Area, CellRange Range, CellPosition Cell, bool IsRowScrolled, bool IsColumnScrolled);
}
