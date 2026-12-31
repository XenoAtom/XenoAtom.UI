// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Selects in the texts of a region, with the pointer and with keys. It has the commands and the menu for it. Only what can be selected has one.</summary>
/// <remarks>
/// Both ends of a selection are places in a text. So they stay when texts between them come and go, and when their texts move or change.
/// </remarks>
/// <param name="owner">The visual that gets the pointer and the keyboard for it.</param>
/// <param name="region">Has the texts. One text is a region of its own.</param>
internal sealed class TextSelector(Visual owner, ITextRegion region)
{
    // How often the content moves while the pointer pulls a selection beyond the view.
    private static readonly TimeSpan s_pullInterval = TimeSpan.FromMilliseconds(30);

    private static readonly EventHandler<ContextRequestedEventArgs> s_openMenu = OpenMenu;

    private readonly State<bool> _hasSelection = new(false);

    // The texts as they were the last time that somebody has asked. In an area they come and go.
    private readonly TextOrder _texts = new();

    // Those that show a part of the selection.
    private readonly List<SelectedText> _marked = [];
    private int _markNumber;

    // Looks at the texts of an area while there is something between both ends.
    private Watch? _watch;

    private TextPlace? _anchor;
    private TextPlace? _active;

    // Where Shift goes on while nothing is selected. The app can have thrown the text away.
    private WeakReference<ISelectableText>? _resting;
    private int _restingIndex;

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

    /// <summary>Gets whether the button is down that has begun a selection.</summary>
    public bool IsDragging => _dragUnit != 0;

    /// <summary>Gets whether there is something between both ends. It can be empty for a while, such as when the texts there are hidden.</summary>
    public bool HasRange => _anchor != _active;

    /// <summary>Gets the texts with both ends, when there is a selection or somebody begins one.</summary>
    public (ISelectableText? Anchor, ISelectableText? Active) Ends => (_anchor?.Text, _active?.Text);

    private bool HasSelection => owner is ISelectableText { Selection: var own } ? own?.Range.Length > 0 : _hasSelection.Value;

    private IPlatformClipboard? Clipboard => owner.SystemWindow?.Application?.Clipboard;

    /// <summary>Lets the user select in one text, or not any more.</summary>
    public static void SetSelectable<T>(T text, bool value)
        where T : Visual, ISelectableText, ITextRegion
    {
        if (value == text.Selection?.Own is not null)
        {
            return;
        }

        if (value)
        {
            var selector = new TextSelector(text, text);
            (text.Selection ??= new SelectedText(text, selector)).Own = selector;
            selector.Listen();

            // The pointer finds a text by its cursor.
            text.Cursor = CursorShape.Text;
        }
        else if (text.Selection is { Own: { } own })
        {
            own.End();
            text.Selection = null;
            text.Cursor = null;
            text.ContextRequested -= s_openMenu;
            if (text.IsFocused)
            {
                text.SystemWindow!.SetFocus(null);
            }
        }
    }

    /// <summary>Gives the owner the menu for a text.</summary>
    public void Listen() => owner.ContextRequested += s_openMenu;

    /// <summary>The app has said that other texts can be selected.</summary>
    public void Refresh() => _watch?.Invalidate();

    public void Press(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && region.TakesPointerOf(e.Source))
        {
            e.IsHandled = Begin(e.PositionInWindow, e.ClickCount, e.Modifiers);
        }
    }

    /// <summary>Takes a press over from a link, when the pointer moves on with it.</summary>
    /// <param name="e">The move.</param>
    /// <param name="text">The text with the link.</param>
    public void TakeOver(ref PointerEvent e, ISelectableText text)
    {
        Collect();
        if (_texts.HasHost(text.Host) && Begin(e.PressPositionInWindow, 1, e.Modifiers))
        {
            owner.SystemWindow!.Capture(owner);
            Move(ref e);
        }
    }

    private bool Begin(PointF64 position, int clickCount, KeyModifiers modifiers)
    {
        Wake();
        Collect();
        _dragUnit = Math.Clamp(clickCount, 1, 3);
        if (Find(position) is not { } unit)
        {
            _dragUnit = 0;
            return false;
        }

        if (!owner.IsFocused)
        {
            // Something in the area can have the keyboard, such as code that scrolls.
            owner.SystemWindow!.SetFocus(owner);
        }

        if (_dragUnit == 1 && (modifiers & KeyModifiers.Shift) != 0 && GetKnown(_anchor) is var (text, index))
        {
            unit = new TextUnit(text, new TextRange(index, index));
        }

        (_dragStart, _pointer) = (unit, position);
        Drag();
        return true;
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

        _pointer = e.PositionInWindow;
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
        (_dragUnit, _dragStart) = (0, default);
        _pull?.Stop();
        Rest();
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

        if ((e.Modifiers & KeyModifiers.Shift) == 0 || EditorKey.Find(e, owner.SystemWindow!.Application!.KeyboardStyle, isMultiline: true) is not { Extends: true, Deletes: false, Move: var move })
        {
            return;
        }

        e.IsHandled = true;
        Wake();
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
        if (!active.Text.HasHost || (active.Text.Shown is null && !active.Text.IsWhole))
        {
            region.Show(active.Text);
        }
        else
        {
            owner.SystemWindow!.ScrollLater(active.Text.Host, null, GetCaret(active).Offset(new SizeF64(active.Text.Place.Left, active.Text.Place.Top)));
        }

        Rest();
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
            _selectAll = new Command(UIStrings.English.SelectAll, SelectAllByUser)
            {
                Gesture = KeyGesture.Primary(Key.A),
                IsDefault = true,
                CanExecute = () => owner is not ISelectableText text || text.Length > 0,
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
        _active = _anchor;
        BeginMarks();
        EndMarks();
        Rest();
    }

    /// <summary>Nobody can select any more, or the owner has left its window.</summary>
    public void End()
    {
        _menu?.Close();
        Cancel();
        Clear();
        (_anchor, _active, _resting) = (null, null, null);
        _watch?.Dispose();
        _watch = null;
        if (_copy is not null)
        {
            owner.Commands.Remove(_copy);
            owner.Commands.Remove(_selectAll!);
            (_copy, _selectAll) = (null, null);
        }
    }

    public void SelectAll()
    {
        if (owner.SystemWindow is null)
        {
            // Nobody sees it. A selection ends when its texts leave the window.
            return;
        }

        Collect();
        if (_texts.Count > 0)
        {
            (_anchor, _active) = (GetStart(), GetEnd());
            Apply();
        }

        Rest();
    }

    /// <summary>Gets what is selected: a tab between two texts in one row of a table, and a new line between all others. A row without letters has no line.</summary>
    public string GetText()
    {
        _texts.Clear();
        region.AddAllTexts(_texts);
        if (GetSelection() is not var (start, end))
        {
            Rest();
            return "";
        }

        var (first, last) = (_texts.IndexOf(start.Text), _texts.IndexOf(end.Text));
        if (first < last && start.Index > 0 && start.Index == GetLength(start.Text))
        {
            // It begins behind this one. An empty cell counts: the others of its row stay in their columns.
            first++;
        }

        var result = new StringBuilder();
        var (tabCount, hasLine) = (0, false);
        for (var i = first; i <= last; i++)
        {
            var isInRow = _texts.IsInRow(i);
            (tabCount, hasLine) = i == first && (isInRow || ReferenceEquals(_texts[i], start.Text)) ? (0, false) : ((isInRow ? tabCount : 0) + _texts.GetColumnCount(i), isInRow && hasLine);
            var text = _texts[i];
            var from = ReferenceEquals(text, start.Text) ? start.Index : 0;
            var to = ReferenceEquals(text, end.Text) ? end.Index : GetLength(text);
            if (from < to)
            {
                if (text.IsWhole && text.Text.Length == 0)
                {
                    // A picture about which nobody says anything.
                    continue;
                }

                result.Append(hasLine || result.Length == 0 ? "" : "\n").Append('\t', tabCount);
                if (from == 0 && first < last && text.Marker is { Length: > 0 } marker)
                {
                    result.Append(marker).Append(' ');
                }

                result.Append(text.IsWhole ? text.Text : text.Text[from..to]);
                (tabCount, hasLine) = (0, true);
            }
        }

        Rest();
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

        visual.TextSelector?.OpenMenu(e);
    }

    private void OpenMenu(ContextRequestedEventArgs e)
    {
        if (e.Source is { } source && !region.TakesPointerOf(source))
        {
            return;
        }

        e.IsHandled = true;
        GetFocus();
        _menu = new Menu(new MenuItem(_copy!), new MenuItem(_selectAll!));
        _menu.Closed += (_, _) =>
        {
            _menu = null;
            LoseFocus();
        };
        _menu.Open(owner, owner, e.PositionInWindow);
    }

    private void Copy()
    {
        if (GetText() is { Length: > 0 } text)
        {
            ClipboardWriter.Write(Clipboard, text);
        }
    }

    private void SelectAllByUser()
    {
        if (!owner.IsFocused && _menu is null)
        {
            // The keyboard is on something in the area. Without this nobody would end the selection.
            owner.SystemWindow!.SetFocus(owner);
        }

        SelectAll();
    }

    /// <summary>While nothing is selected, and nobody is selecting, it keeps no text in memory.</summary>
    private void Rest()
    {
        if (HasRange || IsDragging)
        {
            return;
        }

        _texts.Clear();
        region.Hold(null);
        if (_anchor is var (text, index))
        {
            (_resting, _restingIndex) = (new WeakReference<ISelectableText>(text), index);
            (_anchor, _active) = (null, null);
        }
    }

    /// <summary>Goes on where the last selection was.</summary>
    private void Wake()
    {
        if (_anchor is null && _resting is not null && _resting.TryGetTarget(out var text))
        {
            _anchor = _active = new TextPlace(text, _restingIndex);
        }

        _resting = null;
    }

    /// <summary>Asks for the texts that are here now.</summary>
    private void Collect()
    {
        _texts.Clear();
        region.AddTexts(_texts);
    }

    private static int GetLength(ISelectableText text) => text.Length;

    private TextPlace GetStart() => new(_texts[0], 0);

    private TextPlace GetEnd() => new(_texts[^1], GetLength(_texts[^1]));

    /// <summary>Gets a place when its text is still here. In a text that is shorter now it is the end.</summary>
    private TextPlace? GetKnown(TextPlace? place)
    {
        if (place is not { } known || _texts.IndexOf(known.Text) < 0)
        {
            return null;
        }

        var index = Math.Min(known.Index, GetLength(known.Text));
        return known with { Index = known.Text.Shown is { } lines ? lines.FindCharacterStart(index) : index };
    }

    private int Compare(TextPlace first, TextPlace second)
        => ReferenceEquals(first.Text, second.Text) ? first.Index.CompareTo(second.Index) : _texts.IndexOf(first.Text).CompareTo(_texts.IndexOf(second.Text));

    /// <summary>Gets both ends, the first one in the order of the texts first, or <see langword="null"/> when one of them has gone.</summary>
    private (TextPlace Start, TextPlace End)? GetSelection()
        => GetKnown(_anchor) is not { } anchor || GetKnown(_active) is not { } active ? null : Compare(anchor, active) > 0 ? (active, anchor) : (anchor, active);

    /// <summary>Tells each text what is selected in it.</summary>
    private void Apply()
    {
        BeginMarks();
        if (GetSelection() is var (start, end))
        {
            var last = _texts.IndexOf(end.Text);
            for (var i = _texts.IndexOf(start.Text); i <= last; i++)
            {
                var text = _texts[i];
                Mark(text, new TextRange(ReferenceEquals(text, start.Text) ? start.Index : 0, i == last ? end.Index : GetLength(text)));
            }
        }
        else
        {
            // One end has left. What is left between nothing and the other end is not what somebody has selected.
            (_anchor, _active) = (null, null);
        }

        EndMarks();
        region.Hold(_active?.Text);
    }

    private void BeginMarks() => _markNumber++;

    private void Mark(ISelectableText text, TextRange range)
    {
        if (range.Length <= 0)
        {
            return;
        }

        // All that are in the list have the number of the last time.
        var selection = text.Selection ??= new SelectedText(text, this);
        if (!ReferenceEquals(selection.Selector, this) || selection.MarkNumber != _markNumber - 1)
        {
            _marked.Add(selection);
        }

        (selection.Selector, selection.Range, selection.MarkNumber) = (this, range, _markNumber);
    }

    /// <summary>What was not marked again is not selected any more.</summary>
    private void EndMarks()
    {
        for (var i = _marked.Count - 1; i >= 0; i--)
        {
            var selection = _marked[i];
            if (selection.MarkNumber == _markNumber && ReferenceEquals(selection.Selector, this))
            {
                continue;
            }

            if (ReferenceEquals(selection.Selector, this))
            {
                // The text can live longer than what is around it.
                (selection.Range, selection.Selector, selection.MarkNumber) = (default, selection.Own, -1);
            }

            _marked.RemoveAt(i);
        }

        _hasSelection.Value = _marked.Count > 0;
        if (HasRange && owner is not ISelectableText)
        {
            _watch ??= new Watch(this, owner);
            _watch.Start();
        }
    }

    /// <summary>Selects from what was pressed first, which stays selected on both ways, to the place of the pointer.</summary>
    private void Drag()
    {
        if (Find(_pointer) is not { } unit)
        {
            return;
        }

        if (_texts.IndexOf(_dragStart.Text) < 0)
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
        var found = _texts.Find(position, out var point);
        if (found < 0)
        {
            return null;
        }

        var text = _texts[found];
        if (_texts.Count > 1 && (point.Y < 0 || point.Y >= text.Place.Height) && _dragUnit != 3)
        {
            var index = point.Y < 0 ? 0 : GetLength(text);
            return new TextUnit(text, new TextRange(index, index));
        }

        if (text.Shown is not { } lines)
        {
            var end = FindEnd(text, point);
            return new TextUnit(text, _dragUnit == 1 ? new TextRange(end, end) : new TextRange(0, GetLength(text)));
        }

        return new TextUnit(text, GetUnit(lines, new PointF64(point.X - text.GetLeft(lines), point.Y)));
    }

    /// <summary>Gets the end that is nearer to a point, of a text without lines.</summary>
    private static int FindEnd(ISelectableText text, PointF64 point) => point.Y < text.Place.Height / 2 ? 0 : GetLength(text);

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
        for (var visual = _dragStart.Text.Host.PlaceParent; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is ScrollViewer found && found.PeekMaxOffset().Y is > 0 and var most)
            {
                viewer = found;
                var (viewport, offset) = (found.Bind.Viewport.Peek(), found.Bind.Offset.Peek().Y);
                var y = found.ToLayout(_pointer).Y - found.GetPositionInWindow().Y;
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
        for (var i = 0; i < _texts.Count; i++)
        {
            if (_texts[i] is { HasHost: true } text && text.Host.CanBeSeen())
            {
                return new TextPlace(text, 0);
            }
        }

        return GetStart();
    }

    private TextPlace FindTarget(TextPlace start, CaretMove move, ref double column)
    {
        var lines = start.Text.Shown;
        if (move is CaretMove.Up or CaretMove.Down or CaretMove.PageUp or CaretMove.PageDown)
        {
            return FindLine(start, move, ref column);
        }

        // A text can go to the left in an area that goes to the right.
        var isBack = (move is CaretMove.Left or CaretMove.WordLeft) != (lines is { Lines.Length: > 0 } ? lines.Lines[lines.GetLineIndex(start.Index)].IsRightToLeft : owner.Bind.IsRightToLeft.Peek());
        column = double.NaN;
        switch (move)
        {
            case CaretMove.TextStart:
                return GetStart();
            case CaretMove.TextEnd:
                return GetEnd();
            case CaretMove.LineStart or CaretMove.LineEnd when lines is null:
                return start with { Index = move == CaretMove.LineStart ? 0 : GetLength(start.Text) };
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

        if (lines is null)
        {
            return start with { Index = isBack ? 0 : end };
        }

        if (move is CaretMove.WordLeft or CaretMove.WordRight)
        {
            return start with { Index = WordMove.Find(lines, start.Index, !isBack, stopsAtWordEnd: owner.SystemWindow!.Application!.KeyboardStyle != KeyboardStyle.Windows) };
        }

        return start with { Index = isBack ? lines.FindCharacterStart(start.Index - 1) : start.Index + StringInfo.GetNextTextElementLength(lines.Text[start.Index..]) };
    }

    /// <summary>Finds the place above or below another one, also in the next text.</summary>
    private TextPlace FindLine(TextPlace start, CaretMove move, ref double column)
    {
        var isUp = move is CaretMove.Up or CaretMove.PageUp;
        var origin = TextOrder.GetBounds(start.Text);
        var caret = GetCaret(start);
        if (double.IsNaN(column))
        {
            column = origin.Left + caret.Left;
        }

        var last = isUp ? GetStart() : GetEnd();
        if (move is CaretMove.PageUp or CaretMove.PageDown)
        {
            var page = Math.Max(caret.Height, GetPageHeight(start.Text.Host) - caret.Height);
            var goal = new PointF64(column, origin.Top + caret.Center.Y + (isUp ? -page : page));

            // First in what scrolls the text, also where nobody sees it yet, and then around it.
            if (_texts.FindInView(_texts.IndexOf(start.Text), goal, out var point) is >= 0 and var inner && FindPlace(_texts[inner], point) is var scrolled && IsBeyond(scrolled))
            {
                return scrolled;
            }

            var target = FindPlace(_texts[_texts.Find(goal, out point)], point);
            return IsBeyond(target) ? target : last;

            bool IsBeyond(TextPlace place) => Compare(place, start) * (isUp ? -1 : 1) > 0;
        }

        if (start.Text.Shown is { } lines && lines.GetLineIndex(start.Index) + (isUp ? -1 : 1) is >= 0 and var index && index < lines.Lines.Length)
        {
            return FindPlace(start.Text, new PointF64(column - origin.Left, lines.Lines[index].Bounds.Center.Y));
        }

        if (_texts.FindBeyond(_texts.IndexOf(start.Text), column, isUp) is not (>= 0 and var next))
        {
            return last;
        }

        var text = _texts[next];
        if (text.Shown is not { Lines: var all })
        {
            return new TextPlace(text, isUp ? GetLength(text) : 0);
        }

        return FindPlace(text, new PointF64(column - TextOrder.GetBounds(text).Left, all.Length == 0 ? 0 : all[isUp ? ^1 : 0].Bounds.Center.Y));
    }

    /// <summary>Finds the place in a text at a point of it. At the end of a line it stays in this line.</summary>
    private static TextPlace FindPlace(ISelectableText text, PointF64 point)
    {
        if (text.Shown is not { } lines)
        {
            return new TextPlace(text, FindEnd(text, point));
        }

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
        if (place.Text.Shown is not { } lines)
        {
            return RectF64.FromSize(0, 0, 0, place.Text.Place.Height);
        }

        var caret = lines.GetCaret(place.Index);
        return RectF64.FromSize(caret.Left + place.Text.GetLeft(lines), caret.Top, caret.Width, caret.Height);
    }

    private double GetPageHeight(Visual text)
    {
        for (var visual = text; visual is not null; visual = visual.PlaceParent)
        {
            if (visual is ScrollViewer viewer)
            {
                return viewer.Bind.Viewport.Peek().Height;
            }
        }

        return owner.Bind.Size.Peek().Height;
    }

    /// <summary>Keeps the selection of an area right while its texts come, go, move and change. It looks only while there is something between both ends.</summary>
    private sealed class Watch(TextSelector selector, Visual owner) : Run
    {
        private readonly Window _window = owner.SystemWindow!;
        private bool _isLooking;

        // After all texts have their lines, and before they are drawn.
        public override int Order => Phase.Group.GetOrder(owner.Depth);

        public override string ToString() => $"Selection in {owner}";

        public void Start()
        {
            if (_isLooking)
            {
                return;
            }

            _isLooking = true;
            if (IsInvalid)
            {
                // It has never run, so nobody tells the queue.
                _window.Queue.Enqueue(this);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void Execute()
        {
            _isLooking = selector.HasRange;
            if (_isLooking)
            {
                selector.Collect();
                using var untracked = Untracked();
                selector.Apply();
                selector.Rest();
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => _window.Queue.Enqueue(this, invalidation);
    }
}
