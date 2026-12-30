// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Selects in the texts of a visual, with the pointer and with keys. It has the commands and the menu for it. Only what can be selected has one.</summary>
internal sealed class TextSelector(Visual owner)
{
    // How often the content moves while the pointer pulls a selection beyond the view.
    private static readonly TimeSpan s_pullInterval = TimeSpan.FromMilliseconds(30);

    private static readonly EventHandler<ContextRequestedEventArgs> s_openMenu = OpenMenu;

    private readonly State<bool> _hasSelection = new(false);

    // The texts in their order, as they were the last time that somebody has asked. In an area they come and go.
    private readonly List<ISelectableText> _texts = [];

    private TextPlace? _anchor;
    private TextPlace? _active;

    // Where the keys go up and down, from the left edge of the window.
    private double _column = double.NaN;

    // What a press selects while the pointer moves: characters, words or paragraphs, and what it has selected first.
    private int _dragUnit;
    private TextUnit _dragStart;

    // Where the pointer is in the window, and the timer that runs while it is above or below the view.
    private PointF64 _pointer;
    private UITimer? _pull;

    private Command? _copy;
    private Command? _selectAll;

    // While it is open, the keyboard is there and comes back.
    private Menu? _menu;

    private readonly record struct TextPlace(ISelectableText Text, int Index);

    /// <summary>What a press selects in a text. For characters it is the empty place between two of them.</summary>
    private readonly record struct TextUnit(ISelectableText Text, TextRange Range)
    {
        public TextPlace Start => new(Text, Range.Start);

        public TextPlace End => new(Text, Range.End);
    }

    /// <summary>Gets whether the keyboard is here. A copy means this selection then.</summary>
    public bool IsUsed => owner.IsFocused;

    private bool HasSelection => owner is ISelectableText { Selection: var own } ? own?.Range.Length > 0 : _hasSelection.Value;

    private IPlatformClipboard? Clipboard => owner.Window?.Application?.Clipboard;

    /// <summary>Lets the user select in one text, or not any more.</summary>
    public static void SetSelectable<T>(T text, bool value)
        where T : Visual, ISelectableText
    {
        if (value == text.Selection?.Own is not null)
        {
            return;
        }

        if (value)
        {
            var selector = new TextSelector(text);
            (text.Selection ??= new SelectedText(text, selector)).Own = selector;
            selector.Listen();
        }
        else if (text.Selection is { Own: { } own })
        {
            own.End();
            text.Selection = null;
            text.Cursor = null;
            text.ContextRequested -= s_openMenu;
            if (text.IsFocused)
            {
                text.Window!.SetFocus(null);
            }
        }
    }

    /// <summary>Gives the owner the picture of the pointer and the menu for a text.</summary>
    public void Listen()
    {
        // With a cursor, the pointer finds the text.
        owner.Cursor = CursorShape.Text;
        owner.ContextRequested += s_openMenu;
    }

    public void Press(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left)
        {
            return;
        }

        Collect();
        _dragUnit = Math.Clamp(e.ClickCount, 1, 3);
        if (Find(e.Position) is not { } unit)
        {
            _dragUnit = 0;
            return;
        }

        if (!owner.IsFocused)
        {
            // Something in the area can have the keyboard, such as code that scrolls.
            owner.Window!.SetFocus(owner);
        }

        if (_dragUnit == 1 && (e.Modifiers & KeyModifiers.Shift) != 0 && GetKnown(_anchor) is var (text, index))
        {
            unit = new TextUnit(text, new TextRange(index, index));
        }

        (_dragStart, _pointer) = (unit, e.Position);
        Drag();
        e.IsHandled = true;
    }

    public void Move(ref PointerEvent e)
    {
        if (_dragUnit == 0)
        {
            return;
        }

        e.IsHandled = true;
        if (!e.IsDragging)
        {
            return;
        }

        _pointer = e.Position;
        Collect();
        Drag();
        if (GetPull(out _) == 0)
        {
            _pull?.Stop();
        }
        else if (_pull is not { IsRunning: true })
        {
            (_pull ??= new UITimer(s_pullInterval, Pull) { IsRepeating = true }).Start();
        }
    }

    public void Release(ref PointerEvent e)
    {
        if (_dragUnit != 0 && e.Button == PointerButton.Left)
        {
            Cancel();
            e.IsHandled = true;
        }
    }

    public void Cancel()
    {
        _dragUnit = 0;
        _pull?.Stop();
    }

    /// <summary>Lets the selection go to another place with Shift and a key that moves a caret, and end with Escape. Without Shift a key belongs to what is around.</summary>
    public void KeyDown(ref KeyEvent e)
    {
        if (e is { Key: Key.Escape, Modifiers: KeyModifiers.None } && HasSelection)
        {
            // The next one is for what is around, such as a dialog.
            Clear();
            e.IsHandled = true;
            return;
        }

        if ((e.Modifiers & KeyModifiers.Shift) == 0 || EditorKey.Find(e, owner.Window!.Application!.KeyboardStyle, isMultiline: true) is not { Extends: true, Deletes: false, Move: var move })
        {
            return;
        }

        e.IsHandled = true;
        Collect();
        if (_texts.Count == 0)
        {
            return;
        }

        if (GetKnown(_active) is not { } active || GetKnown(_anchor) is null)
        {
            _anchor = active = FindFirstSeen();
        }

        var column = _column;
        _active = active = FindTarget(active, move, ref column);
        _column = column;
        Apply();
        owner.Window!.ScrollLater((Visual)active.Text, null, GetCaret(active));
    }

    public void GetFocus()
    {
        if (_copy is null)
        {
            _copy = new Command(UIStrings.English.Copy, Copy)
            {
                Gesture = KeyGesture.Primary(Key.C),
                IsDefault = true,
                CanExecute = () => HasSelection && Clipboard is not null,
            };
            _selectAll = new Command(UIStrings.English.SelectAll, SelectAll)
            {
                Gesture = KeyGesture.Primary(Key.A),
                IsDefault = true,
                CanExecute = () => owner is not ISelectableText text || text.Shown is { Text.Length: > 0 },
            };
            _copy.Bind.Text.BindTo(EditWords.Copy.For(owner));
            _selectAll.Bind.Text.BindTo(EditWords.SelectAll.For(owner));
            owner.Commands.Add(_copy);
            owner.Commands.Add(_selectAll);
        }
    }

    /// <summary>Without the keyboard nothing is selected, so there is one selection in a window that a copy can mean.</summary>
    public void LoseFocus()
    {
        if (!owner.IsFocused && _menu is null)
        {
            Clear();
        }
    }

    /// <summary>Selects nothing any more. The next Shift goes on from the same place.</summary>
    public void Clear()
    {
        Collect();
        foreach (var text in _texts)
        {
            Select(text, default);
        }

        _active = _anchor;
        _hasSelection.Value = false;
    }

    /// <summary>Nobody can select any more, or the owner has left its window.</summary>
    public void End()
    {
        _menu?.Close();
        Cancel();
        Clear();
        _texts.Clear();
        (_anchor, _active) = (null, null);
        if (_copy is not null)
        {
            owner.Commands.Remove(_copy);
            owner.Commands.Remove(_selectAll!);
            (_copy, _selectAll) = (null, null);
        }
    }

    public void SelectAll()
    {
        Collect();
        if (_texts is [var first, .., var last])
        {
            (_anchor, _active) = (new TextPlace(first, 0), new TextPlace(last, GetLength(last)));
        }
        else if (_texts is [var only])
        {
            (_anchor, _active) = (new TextPlace(only, 0), new TextPlace(only, GetLength(only)));
        }

        Apply();
    }

    /// <summary>Gets what is selected, with one line for each text.</summary>
    public string GetText()
    {
        Collect();
        var result = new StringBuilder();
        var isFirst = true;
        foreach (var text in _texts)
        {
            if (text.Selection?.Range is { Length: > 0 } range)
            {
                result.Append(isFirst ? "" : "\n").Append(text.Shown!.Text[range.Start..range.End]);
                isFirst = false;
            }
        }

        return result.ToString();
    }

    /// <summary>Shows the menu of the text, except when the app has a handler of its own here.</summary>
    private static void OpenMenu(object? sender, ContextRequestedEventArgs e)
    {
        var visual = (Visual)sender!;
        if (!ReferenceEquals(visual.Input!.Find(Visual.ContextRequestedEvent), s_openMenu))
        {
            return;
        }

        ((ISelectableText)visual).Selection?.Own?.OpenMenu(e);
    }

    private void OpenMenu(ContextRequestedEventArgs e)
    {
        e.IsHandled = true;
        GetFocus();
        _menu = new Menu(new MenuItem(_copy!), new MenuItem(_selectAll!));
        _menu.Closed += (_, _) =>
        {
            _menu = null;
            LoseFocus();
        };
        _menu.Open(owner, owner, e.Position);
    }

    private void Copy()
    {
        if (GetText() is { Length: > 0 } text)
        {
            ClipboardWriter.Write(Clipboard, text);
        }
    }

    /// <summary>Finds the texts that somebody can see, in the order of the tree.</summary>
    private void Collect()
    {
        _texts.Clear();
        if (owner is ISelectableText { Shown: not null } single)
        {
            _texts.Add(single);
        }
        else if (owner is not ISelectableText)
        {
            Collect(owner);
        }
    }

    private void Collect(Visual around)
    {
        foreach (var visual in around.UntrackedChildren)
        {
            if (!visual.Bind.IsVisible.Peek())
            {
                continue;
            }

            if (visual is ISelectableText text)
            {
                if (text.Shown is not null)
                {
                    _texts.Add(text);
                }
            }
            else if (visual is not (Pressable or TextField))
            {
                // The words on a button are no part of the text.
                Collect(visual);
            }
        }
    }

    private static int GetLength(ISelectableText text) => text.Shown!.Text.Length;

    /// <summary>Gets a place when its text is still here.</summary>
    private TextPlace? GetKnown(TextPlace? place) => place is { } known && _texts.Contains(known.Text) ? known with { Index = Math.Min(known.Index, GetLength(known.Text)) } : null;

    private int Compare(TextPlace first, TextPlace second)
        => ReferenceEquals(first.Text, second.Text) ? first.Index.CompareTo(second.Index) : _texts.IndexOf(first.Text).CompareTo(_texts.IndexOf(second.Text));

    /// <summary>Tells each text what is selected in it.</summary>
    private void Apply()
    {
        if (GetKnown(_anchor) is not { } start || GetKnown(_active) is not { } end)
        {
            return;
        }

        if (Compare(start, end) > 0)
        {
            (start, end) = (end, start);
        }

        var (isIn, hasSelection) = (false, false);
        foreach (var text in _texts)
        {
            var (isStart, isEnd) = (ReferenceEquals(text, start.Text), ReferenceEquals(text, end.Text));
            isIn |= isStart;
            var range = isIn ? new TextRange(isStart ? start.Index : 0, isEnd ? end.Index : GetLength(text)) : default;
            Select(text, range);
            hasSelection |= range.Length > 0;
            isIn &= !isEnd;
        }

        _hasSelection.Value = hasSelection;
    }

    private void Select(ISelectableText text, TextRange range)
    {
        if (text.Selection is { } selection)
        {
            (selection.Selector, selection.Range) = (this, range.Length > 0 ? range : default);
        }
        else if (range.Length > 0)
        {
            text.Selection = new SelectedText(text, this) { Range = range };
        }
    }

    /// <summary>Selects from what was pressed first, which stays selected on both ways, to the place of the pointer.</summary>
    private void Drag()
    {
        if (Find(_pointer) is not { } unit)
        {
            return;
        }

        if (!_texts.Contains(_dragStart.Text))
        {
            _dragStart = unit;
        }

        (_anchor, _active) = Compare(unit.Start, _dragStart.Start) < 0 ? (_dragStart.End, unit.Start) : (_dragStart.Start, Compare(unit.End, _dragStart.End) > 0 ? unit.End : _dragStart.End);
        _column = double.NaN;
        Apply();
    }

    /// <summary>Finds what a press selects at a point of the window. Between two texts it is the end of the one above, or the start of the one below, whichever is nearer.</summary>
    private TextUnit? Find(PointF64 position)
    {
        if (FindText(position) is not var (text, point))
        {
            return null;
        }

        var lines = text.Shown!;
        if (_texts.Count > 1 && (point.Y < 0 || point.Y >= ((Visual)text).Bind.Size.Peek().Height) && _dragUnit != 3)
        {
            var index = point.Y < 0 ? 0 : lines.Text.Length;
            return new TextUnit(text, new TextRange(index, index));
        }

        return new TextUnit(text, GetUnit(lines, new PointF64(point.X - text.GetLeft(lines), point.Y)));
    }

    /// <summary>Finds the text that is nearest to a point of the window, first above and below, then to the side, and the point in it.</summary>
    private (ISelectableText Text, PointF64 Point)? FindText(PointF64 position)
    {
        (ISelectableText, PointF64)? best = null;
        var (bestAbove, bestBeside) = (double.PositiveInfinity, double.PositiveInfinity);
        foreach (var text in _texts)
        {
            var visual = (Visual)text;
            var (origin, size) = (visual.GetPositionInWindow(), visual.Bind.Size.Peek());
            var point = new PointF64(position.X - origin.X, position.Y - origin.Y);
            var (above, beside) = (GetDistance(point.Y, size.Height), GetDistance(point.X, size.Width));
            if (above < bestAbove || (above == bestAbove && beside < bestBeside))
            {
                (best, bestAbove, bestBeside) = ((text, point), above, beside);
            }
        }

        return best;

        static double GetDistance(double place, double length) => Math.Max(0, Math.Max(-place, place - length));
    }

    private TextRange GetUnit(TextLines lines, PointF64 point)
    {
        var hit = lines.HitTest(point);
        switch (_dragUnit)
        {
            case 2:
                return lines.GetWholeWord(hit.Character.Start);
            case 3:
                var text = lines.Text;
                var start = lines.GetWholeIndex(hit.Character.Start);
                var length = text[start..].IndexOf('\n');
                return new TextRange(text[..start].LastIndexOf('\n') + 1, length < 0 ? text.Length : start + length);
            default:
                var index = lines.GetWholeIndex(hit, point);
                return new TextRange(index, index);
        }
    }

    // ---- The pointer beyond the view

    /// <summary>Gets how far the pointer is above or below what scrolls the text, or 0 when it does not scroll further there.</summary>
    private double GetPull(out ScrollViewer? viewer)
    {
        for (var visual = ((Visual)_dragStart.Text).PlaceParent; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is ScrollViewer found && found.PeekMaxOffset().Y is > 0 and var most)
            {
                viewer = found;
                var (viewport, offset) = (found.Bind.Viewport.Peek(), found.Bind.Offset.Peek().Y);
                var y = _pointer.Y - found.GetPositionInWindow().Y;
                return y < viewport.Top && offset > 0 ? y - viewport.Top : y > viewport.Bottom && offset < most ? y - viewport.Bottom : 0;
            }
        }

        viewer = null;
        return 0;
    }

    /// <summary>Moves the content while the pointer is above or below the view. The farther it is, the faster it goes.</summary>
    private void Pull()
    {
        if (_dragUnit == 0 || GetPull(out var viewer) is not (not 0 and var pull))
        {
            _pull?.Stop();
            return;
        }

        viewer!.ScrollBy(0, pull / 2, Motion.None);
        Collect();
        Drag();
    }

    // ---- Keys

    /// <summary>Finds where the keys begin when nobody has pressed a place yet: at the first text in the view.</summary>
    private TextPlace FindFirstSeen()
    {
        foreach (var text in _texts)
        {
            if (((Visual)text).CanBeSeen())
            {
                return new TextPlace(text, 0);
            }
        }

        return new TextPlace(_texts[0], 0);
    }

    private TextPlace FindTarget(TextPlace start, CaretMove move, ref double column)
    {
        var lines = start.Text.Shown!;
        var isBack = (move is CaretMove.Left or CaretMove.WordLeft) != owner.Bind.IsRightToLeft.Peek();
        if (move is CaretMove.Up or CaretMove.Down or CaretMove.PageUp or CaretMove.PageDown)
        {
            return FindLine(start, move, ref column);
        }

        column = double.NaN;
        switch (move)
        {
            case CaretMove.TextStart:
                return new TextPlace(_texts[0], 0);
            case CaretMove.TextEnd:
                return new TextPlace(_texts[^1], GetLength(_texts[^1]));
            case CaretMove.LineStart or CaretMove.LineEnd:
                ref readonly var line = ref lines.Lines[lines.GetLineIndex(start.Index)];
                return start with { Index = lines.GetWholeIndex(move == CaretMove.LineStart ? line.Range.Start : line.ContentEnd) };
        }

        var end = GetLength(start.Text);
        if (start.Index == (isBack ? 0 : end))
        {
            // The end of a text and the start of the next one are two places, as before and after a line break.
            var next = _texts.IndexOf(start.Text) + (isBack ? -1 : 1);
            return next < 0 || next == _texts.Count ? start : new TextPlace(_texts[next], isBack ? GetLength(_texts[next]) : 0);
        }

        if (move is CaretMove.WordLeft or CaretMove.WordRight)
        {
            return start with { Index = WordMove.Find(lines, start.Index, !isBack, stopsAtWordEnd: owner.Window!.Application!.KeyboardStyle != KeyboardStyle.Windows) };
        }

        return start with { Index = isBack ? lines.FindCharacterStart(start.Index - 1) : start.Index + StringInfo.GetNextTextElementLength(lines.Text[start.Index..]) };
    }

    /// <summary>Finds the place above or below another one, also in the next text.</summary>
    private TextPlace FindLine(TextPlace start, CaretMove move, ref double column)
    {
        var lines = start.Text.Shown!;
        var (isUp, visual) = (move is CaretMove.Up or CaretMove.PageUp, (Visual)start.Text);
        var origin = visual.GetPositionInWindow();
        var caret = GetCaret(start);
        if (double.IsNaN(column))
        {
            column = origin.X + caret.Left;
        }

        var last = isUp ? new TextPlace(_texts[0], 0) : new TextPlace(_texts[^1], GetLength(_texts[^1]));
        if (move is CaretMove.PageUp or CaretMove.PageDown)
        {
            var page = Math.Max(caret.Height, GetPageHeight() - caret.Height);
            var (text, point) = FindText(new PointF64(column, origin.Y + caret.Center.Y + (isUp ? -page : page)))!.Value;
            var target = FindPlace(text, point);
            return Compare(target, start) * (isUp ? -1 : 1) > 0 ? target : last;
        }

        var index = lines.GetLineIndex(start.Index) + (isUp ? -1 : 1);
        if (index >= 0 && index < lines.Lines.Length)
        {
            return FindPlace(start.Text, new PointF64(column - origin.X, lines.Lines[index].Bounds.Center.Y));
        }

        // The nearest text of all that are beyond this one. Cells of a row stand side by side.
        var edge = origin.Y + (isUp ? 0 : visual.Bind.Size.Peek().Height);
        var (best, bestWay, bestBeside) = (last, double.PositiveInfinity, double.PositiveInfinity);
        foreach (var text in _texts)
        {
            var (place, size) = (((Visual)text).GetPositionInWindow(), ((Visual)text).Bind.Size.Peek());
            var way = isUp ? edge - (place.Y + size.Height) : place.Y - edge;
            var beside = Math.Max(0, Math.Max(place.X - column, column - (place.X + size.Width)));
            if (way > -.5 && !ReferenceEquals(text, start.Text) && (way < bestWay || (way == bestWay && beside < bestBeside)))
            {
                var all = text.Shown!.Lines;
                (best, bestWay, bestBeside) = (FindPlace(text, new PointF64(column - place.X, all[isUp ? ^1 : 0].Bounds.Center.Y)), way, beside);
            }
        }

        return best;
    }

    /// <summary>Finds the place in a text at a point of it. At the end of a line it stays in this line.</summary>
    private static TextPlace FindPlace(ISelectableText text, PointF64 point)
    {
        var lines = text.Shown!;
        point = new PointF64(point.X - text.GetLeft(lines), point.Y);
        var hit = lines.HitTest(point);
        var index = lines.GetWholeIndex(hit, point);
        if (lines.Lines.Length > 0)
        {
            ref readonly var line = ref lines.Lines[lines.FindLine(point.Y)];
            index = Math.Min(index, Math.Max(lines.GetWholeIndex(line.ContentEnd), lines.GetWholeIndex(line.Range.Start)));
        }

        return new TextPlace(text, index);
    }

    /// <summary>Gets the line at a place, in its text. <c>Left</c> is where the caret stands.</summary>
    private static RectF64 GetCaret(TextPlace place)
    {
        var lines = place.Text.Shown!;
        var caret = lines.GetCaret(place.Index);
        return RectF64.FromSize(caret.Left + place.Text.GetLeft(lines), caret.Top, caret.Width, caret.Height);
    }

    private double GetPageHeight()
    {
        for (var visual = owner; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is ScrollViewer viewer)
            {
                return viewer.Bind.Viewport.Peek().Height;
            }
        }

        return owner.Bind.Size.Peek().Height;
    }
}
