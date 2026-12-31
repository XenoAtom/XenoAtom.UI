// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

public abstract partial class DocumentEditor
{
    // While the pointer rests beyond the edge, the text goes on.
    private static readonly TimeSpan s_pullInterval = TimeSpan.FromMilliseconds(40);

    // What a press selects while the pointer moves.
    private DragUnit _dragUnit;

    // What the press has selected. It goes with the text.
    private TextRange _dragStart;

    // For a block: the line and the place in it where it begins.
    private (int Line, double X) _dragCorner;
    private PointF64 _dragPoint;
    private UITimer? _pull;

    private enum DragUnit
    {
        None,
        Character,
        Word,
        Line,
        Block,
    }

    // ---- Keys

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (!IsFocused)
        {
            // It comes from the bar in the corner.
            return;
        }

        _hint?.Close();
        if (_completions?.OnKey(ref e) == true)
        {
            return;
        }

        BeginLook();
        var style = SystemWindow!.Application!.KeyboardStyle;
        if (GetEditCommands().PressSecondKeys(this, e, style))
        {
            e.IsHandled = true;
            return;
        }

        var plain = e.Modifiers & ~KeyModifiers.Shift;
        switch (e.Key)
        {
            case Key.Enter when plain == KeyModifiers.None:
                e.IsHandled = CanEditNow;
                if (e.IsHandled)
                {
                    OnEnter();
                }

                return;
            case Key.Tab when plain == KeyModifiers.None:
                e.IsHandled = OnTab(isBack: e.Modifiers == KeyModifiers.Shift);
                return;
            case Key.Escape when e.Modifiers == KeyModifiers.None && CaretList.Count > 1:
                SetCarets([CaretList.Main], 0);
                e.IsHandled = true;
                return;
        }

        if (EditorKey.Find(e, style, isMultiline: true) is not { } key)
        {
            return;
        }

        if (!key.Deletes)
        {
            Move(key.Move, key.Extends, stopsAtWordEnd: style != KeyboardStyle.Windows);
        }
        else if (CanEditNow)
        {
            Delete(key.Move, e.Time);
        }

        e.IsHandled = true;
    }

    /// <summary>Called for the Enter key while somebody can write. By default it begins a new line at each caret. Override it for another one, such as a line that is indented.</summary>
    protected virtual void OnEnter() => Insert("\n", EditKind.Other, GetTime());

    /// <summary>Called for the Tab key. By default it does nothing, and the keyboard goes to the next control.</summary>
    /// <param name="isBack">Whether Shift is down.</param>
    /// <returns>Whether the editor has used it.</returns>
    protected virtual bool OnTab(bool isBack) => false;

    // ---- Pointer

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (!HasLook || (e.Source is not (EditorSurface or EditorMargin or DocumentEditor) && !ReferenceEquals(e.Source, ScrollPart)))
        {
            // It is a scroll bar, or something that the app has put here.
            return;
        }

        _hint?.Close();
        _completions?.Close();
        CancelComposition();
        BeginLook();
        var point = ToText(ScrollPart.ToLayout(e.PositionInWindow));
        var hit = Lines.HitTest(point);
        if (e.Button == PointerButton.Right || (e.Button == PointerButton.Left && e.Kind == PointerKind.Touch))
        {
            // The menu is about what is selected, or about the place that was pressed. A finger scrolls, and puts the caret where it goes up again.
            if (e.Button == PointerButton.Right && !IsSelected(hit.Position.Index))
            {
                SetCarets([new EditorSelection(hit.Position.Index, hit.Position)], 0);
            }

            return;
        }

        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        if (e is { Modifiers: KeyModifiers.None, Source: not EditorMargin } && FindFoldMark(point) is { } folded)
        {
            ToggleFold(folded.Index);
            return;
        }

        _dragPoint = ScrollPart.ToLayout(e.PositionInWindow);
        var (extends, adds) = ((e.Modifiers & KeyModifiers.Shift) != 0, (e.Modifiers & KeyModifiers.Alt) != 0);
        _dragUnit = e.Source is EditorMargin ? DragUnit.Line : (DragUnit)Math.Clamp(e.ClickCount, 1, 3);
        if (extends && adds)
        {
            // From the caret that is there to the pointer.
            var caret = Lines.GetCaret(CaretList.Main.Caret);
            (_dragUnit, _dragCorner) = (DragUnit.Block, (Lines.GetLineIndex(CaretList.Main.Caret.Index), caret.Left));
            SelectBlock(point);
            return;
        }

        if (extends)
        {
            _dragStart = _dragUnit == DragUnit.Character ? new TextRange(CaretList.Main.Anchor, CaretList.Main.Anchor) : GetUnit(CaretList.Main.Anchor);
            SetCarets([Extend(hit.Position, hit.Character.Start)], 0);
            return;
        }

        _dragStart = _dragUnit == DragUnit.Character ? new TextRange(hit.Position.Index, hit.Position.Index) : GetUnit(hit.Character.Start);
        var selection = _dragUnit == DragUnit.Character ? new EditorSelection(hit.Position.Index, hit.Position) : new EditorSelection(_dragStart.Start, new TextPosition(_dragStart.End));
        if (!adds)
        {
            // A line that is higher than the view, or a word at its edge, does not move the text away under the pointer.
            SetCarets([selection], 0, reveals: _dragUnit == DragUnit.Character);
            return;
        }

        if (_dragUnit == DragUnit.Character && CaretList.Count > 1 && FindCaret(selection.Start) is var index && index < CaretList.Count && CaretList.Items[index].Start <= selection.Start)
        {
            // A second press takes it away.
            CaretList.RemoveAt(index);
            _dragUnit = DragUnit.None;
        }
        else
        {
            CaretList.Add(selection);
        }

        _shownDocument!.CloseStep();
        TellCarets();
        BlinkStart = GetTime();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_dragUnit == DragUnit.None)
        {
            FindHint(e);
            return;
        }

        e.IsHandled = true;
        if (e.IsDragging)
        {
            _dragPoint = ScrollPart.ToLayout(e.PositionInWindow);
            Drag();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (_dragUnit != DragUnit.None && e.Button == PointerButton.Left)
        {
            e.IsHandled = true;
            EndDrag();
        }
        else if (e is { Kind: PointerKind.Touch, Button: PointerButton.Left, IsDragging: false } && HasLook && e.Source is EditorSurface)
        {
            BeginLook();
            var hit = Lines.HitTest(ToText(ScrollPart.ToLayout(e.PositionInWindow)));
            SetCarets([new EditorSelection(hit.Position.Index, hit.Position)], 0);
            e.IsHandled = true;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => EndDrag();

    /// <summary>Selects up to the place of the pointer.</summary>
    private void Drag()
    {
        BeginLook();
        var (viewport, corner) = (ScrollPart.Bind.Viewport.Peek(), ScrollPart.GetPositionInWindow());
        var seen = viewport.Offset(new SizeF64(corner.X, corner.Y));

        // Beyond the edge it is the last row that is seen. The text goes on by itself, so somebody sees what is selected.
        var point = ToText(new PointF64(_dragPoint.X, Math.Clamp(_dragPoint.Y, seen.Top, Math.Max(seen.Top, seen.Bottom - 1))));
        if (_dragUnit == DragUnit.Block)
        {
            SelectBlock(point);
        }
        else
        {
            var hit = Lines.HitTest(point);
            var selection = Extend(hit.Position, hit.Character.Start);
            if (CaretList.Main != selection)
            {
                CaretList.SetMain(selection);
                TellCarets();
                BlinkStart = GetTime();
            }
        }

        if (GetPull() == default)
        {
            _pull?.Stop();
        }
        else if (_pull is not { IsRunning: true })
        {
            (_pull ??= new UITimer(s_pullInterval, Pull) { IsRepeating = true }).Start();
        }
    }

    /// <summary>Gets a selection from what was pressed first to a place. What was pressed first stays selected, on both ways.</summary>
    private EditorSelection Extend(TextPosition position, int character)
    {
        if (_dragUnit == DragUnit.Character)
        {
            return new EditorSelection(_dragStart.Start, position);
        }

        var unit = GetUnit(character);
        return unit.Start < _dragStart.Start
            ? new EditorSelection(_dragStart.End, new TextPosition(unit.Start))
            : new EditorSelection(_dragStart.Start, new TextPosition(Math.Max(unit.End, _dragStart.End)));
    }

    /// <summary>Gets the word or the line at a place. A line has its line break, so that a cut takes all of it.</summary>
    private TextRange GetUnit(int position)
    {
        if (_dragUnit == DragUnit.Word)
        {
            return Lines.GetWord(position);
        }

        var line = GetLineOf(position);
        if (IsFolded(line.Index))
        {
            // With what is folded below it.
            var last = Lines.TryGetNext(line.Index, out var next) ? next - 1 : Lines.Count - 1;
            return new TextRange(line.Start, TextNode.GetLine(Root, last).EndWithBreak);
        }

        return new TextRange(line.Start, line.EndWithBreak);
    }

    /// <summary>Selects the same part of the screen in each row between two places. A line that ends before gets a caret at its end when nothing of it is selected.</summary>
    private void SelectBlock(PointF64 point)
    {
        var (first, x) = _dragCorner;
        var last = Lines.FindLineAt(point.Y);
        var step = last < first ? -1 : 1;
        var most = Math.Min(Math.Abs(last - first) + 1, EditorCarets.MaxCount);
        using var buffer = new PooledBuffer<EditorSelection>(most);
        var (count, hasText) = (0, false);
        for (var line = first; count < most; line += step)
        {
            if (!Lines.IsHidden(line))
            {
                var y = Lines.GetTop(line) + (Lines.RowHeight / 2);
                var (from, to) = (Lines.HitTest(new PointF64(x, y)).Position, Lines.HitTest(new PointF64(point.X, y)).Position);
                buffer.Span[count++] = new EditorSelection(from.Index, to);
                hasText |= from.Index != to.Index;
            }

            if (line == last)
            {
                break;
            }
        }

        var selections = buffer.Span[..count];
        if (hasText)
        {
            // Lines that do not reach the block are not a part of it.
            var kept = 0;
            foreach (var selection in selections)
            {
                if (!selection.IsEmpty)
                {
                    selections[kept++] = selection;
                }
            }

            selections = selections[..kept];
        }

        SetCarets(selections, selections.Length - 1, reveals: false);
    }

    private bool IsSelected(int position)
    {
        var index = FindCaret(position);
        return index < CaretList.Count && CaretList.Items[index] is { IsEmpty: false } item && position >= item.Start && position <= item.End;
    }

    /// <summary>Gets how far the text goes with each step while the pointer rests beyond the edge. It is faster farther away.</summary>
    private PointF64 GetPull()
    {
        var (viewport, corner) = (ScrollPart.Bind.Viewport.Peek(), ScrollPart.GetPositionInWindow());
        var seen = viewport.Offset(new SizeF64(corner.X, corner.Y));
        var (unit, room) = (Lines.RowHeight, seen.Size);
        var left = seen.Left + Surface.Bind.Places.Peek().MarginWidth;

        // To the left it begins only beyond the numbers, which somebody passes on the way to the first letter.
        var x = Lines.Look.Wraps ? 0 : GetSpeed(_dragPoint.X < left ? _dragPoint.X - left : Math.Max(0, _dragPoint.X - seen.Right), room.Width);
        return new PointF64(x, GetSpeed(_dragPoint.Y < seen.Top ? _dragPoint.Y - seen.Top : Math.Max(0, _dragPoint.Y - seen.Bottom), room.Height));

        double GetSpeed(double distance, double most) => distance == 0 ? 0 : Math.Sign(distance) * Math.Min(unit * (1 + (Math.Abs(distance) / (2 * unit))), Math.Max(unit, most));
    }

    private void Pull()
    {
        if (_dragUnit == DragUnit.None || SystemWindow is null)
        {
            EndDrag();
            return;
        }

        var pull = GetPull();
        ScrollPart.ScrollBy(pull.X, pull.Y, Motion.None);
        Drag();
    }

    private void EndDrag()
    {
        _dragUnit = DragUnit.None;
        _pull?.Stop();
        _pull = null;
    }

    /// <summary>What was pressed goes with the text.</summary>
    private void MoveDrag(ReadOnlySpan<TextChange> changes)
    {
        if (_dragUnit == DragUnit.None)
        {
            return;
        }

        foreach (ref readonly var change in changes)
        {
            var start = change.Move(_dragStart.Start, staysBefore: false);
            _dragStart = new TextRange(start, Math.Max(start, change.Move(_dragStart.End, staysBefore: _dragStart.Length > 0)));
            if (_dragCorner.Line >= change.FirstLineIndex + change.OldLineCount)
            {
                _dragCorner.Line += change.LineDelta;
            }
        }

        _dragCorner.Line = Math.Min(_dragCorner.Line, Lines.Count - 1);
    }
}
