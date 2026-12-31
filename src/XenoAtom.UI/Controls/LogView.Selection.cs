// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <content>What somebody selects, copies and finds.</content>
public sealed partial class LogView
{
    // How often the lines move while the pointer pulls a selection beyond the view.
    private static readonly TimeSpan s_pullInterval = TimeSpan.FromMilliseconds(30);

    private static readonly EventHandler<ContextRequestedEventArgs> s_openMenu = OpenMenu;

    // What a press selects while the pointer moves: characters, words or lines, and what it has selected first.
    private int _dragUnit;
    private (LogPlace Start, LogPlace End) _dragStart;

    // Where the pointer is in the window, and the timer that runs while it is above or below the lines.
    private PointF64 _pointer;
    private UITimer? _pull;

    private Command? _copy;
    private Command? _selectAll;

    /// <summary>Gets what is selected.</summary>
    [Bindable]
    internal partial LogSelection Selected { get; private set; }

    private IPlatformClipboard? Clipboard => SystemWindow?.Application?.Clipboard;

    /// <summary>
    /// Gets the text that somebody has selected. A line that is selected from its start comes with its time and its source when they are shown, with tabs between them. Lines that the filter
    /// hides are left out, and so are those that have left the document.
    /// </summary>
    /// <returns>The text, with <c>\n</c> between the lines, or an empty one.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public string GetSelectedText()
    {
        Update();
        using var untracked = Run.Untracked();
        if (Selected is not { IsEmpty: false } selected)
        {
            return "";
        }

        var text = new StringBuilder();
        Span<char> time = stackalloc char[64];
        var isFirst = true;
        for (var i = FindIndex(selected.Start.Number); i < ItemCount; i++)
        {
            var line = GetItem(i);
            var part = selected.GetPart(line.Number);
            if (part.IsEmpty)
            {
                // It ends before this line.
                break;
            }

            if (!part.HasHead && part.Start >= line.Text.Length && line.DroppedCount == 0)
            {
                // It begins behind this line.
                continue;
            }

            text.Append(isFirst ? "" : "\n");
            isFirst = false;
            if (line.DroppedCount is > 0 and var dropped)
            {
                var words = LogRow.FormatWords(UIStrings.Of(this).GetDroppedLines(dropped), dropped);
                text.Append(words.Characters);
                words.Dispose();
                continue;
            }

            if (part.HasHead && ShowsTime)
            {
                text.Append(LogRow.FormatTime(line.Time, time)).Append('\t');
            }

            if (part.HasHead && HasSourceColumn)
            {
                text.Append(line.Source).Append('\t');
            }

            var end = Math.Min(part.End, line.Text.Length);
            text.Append(line.Text[Math.Min(part.Start, end)..end]);
        }

        return text.ToString();
    }

    /// <summary>Selects all lines that are shown. The view stays where it is, as with each selection.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void SelectAllText()
    {
        Update();
        if (Bind.ItemCount.Peek() is > 0 and var count)
        {
            Selected = new LogSelection(new LogPlace(GetKey(0), LogPlace.Head), GetEnd(count - 1));
            IsFollowing = false;
        }
    }

    /// <summary>Selects nothing any more.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ClearSelection()
    {
        VerifyAccess();
        Selected = default;
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        EndDrag();
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button is not (PointerButton.Left or PointerButton.Right) || e.Source is LogBar)
        {
            return;
        }

        Update();
        if (Find(e.PositionInWindow) is not var (index, unit))
        {
            return;
        }

        if (e.Button == PointerButton.Right || e.Kind == PointerKind.Touch)
        {
            // A menu is about what is selected already, and a finger scrolls.
            SetCurrentIndex(index);
            return;
        }

        e.IsHandled = true;
        _dragUnit = Math.Clamp(e.ClickCount, 1, 3);
        _pointer = e.PositionInWindow;
        unit = Find(e.PositionInWindow)!.Value.Unit;
        if (_dragUnit == 1 && (e.Modifiers & KeyModifiers.Shift) != 0 && Bind.Selected.Peek() is var last && last != default)
        {
            unit = (last.Anchor, last.Anchor);
        }

        _dragStart = unit;
        IsHeld = true;
        SetCurrentIndex(index);
        Drag();
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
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
        Drag();
        if (GetPull() == 0)
        {
            _pull?.Stop();
        }
        else if (_pull is not { IsRunning: true })
        {
            (_pull ??= new UITimer(s_pullInterval, Pull) { IsRepeating = true }).Start();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (_dragUnit != 0 && e.Button == PointerButton.Left)
        {
            e.IsHandled = true;
            EndDrag();
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => EndDrag();

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        AddCommands();
        Update();
        if (SystemWindow!.IsFocusVisible && Bind.CurrentIndex.Peek() < 0 && Bind.ItemCount.Peek() is > 0 and var count && Bind.IsFollowing.Peek())
        {
            // The keys begin at the newest line, and the view goes on with it.
            SetCurrentIndex(count - 1);
        }

        base.OnFocusGot();
    }

    /// <inheritdoc/>
    /// <remarks>Nobody finds a line with its first letters.</remarks>
    protected internal override TextInputRequest? GetTextInput() => null;

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        Update();
        var (modifiers, key) = (e.Modifiers, e.Key);
        if (Bind.SearchText.Peek() is { Length: > 0 }
            && ((key == Key.F3 && (modifiers & ~KeyModifiers.Shift) == 0) || (key == Key.G && PrimaryKey == KeyModifiers.System && (modifiers & ~KeyModifiers.Shift) == PrimaryKey)))
        {
            e.IsHandled = true;
            _ = Find((modifiers & KeyModifiers.Shift) != 0 ? -1 : 1);
            return;
        }

        if (Bind.ItemCount.Peek() == 0)
        {
            return;
        }

        var isWay = key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End;
        if (modifiers == KeyModifiers.Shift && (isWay || key is Key.Left or Key.Right))
        {
            e.IsHandled = true;
            Extend(key);
        }
        else if (key == Key.End && (modifiers & ~PrimaryKey) == 0)
        {
            e.IsHandled = true;
            GoToEnd();
        }
        else if (key == Key.Enter || (isWay && (modifiers & ~PrimaryKey) == 0))
        {
            if (Bind.CurrentIndex.Peek() < 0)
            {
                SetCurrentIndex(FindFirst());
            }

            base.OnKeyDown(ref e);
        }
    }

    /// <summary>Shows the menu of the text, except when the app has a handler of its own here.</summary>
    private static void OpenMenu(object? sender, ContextRequestedEventArgs e)
    {
        var view = (LogView)sender!;
        if (ReferenceEquals(view.Input!.Find(ContextRequestedEvent), s_openMenu))
        {
            e.IsHandled = true;
            view.AddCommands();
            new Menu(new MenuItem(view._copy!), new MenuItem(view._selectAll!)).Open(view, view, e.PositionInWindow);
        }
    }

    /// <summary>Gets where the keys begin when they have gone to no line yet.</summary>
    private int FindFirst()
        => Bind.IsFollowing.Peek() ? Bind.ItemCount.Peek() - 1 : Math.Max(0, Rows.FindIndex(ScrollPart.Bind.Offset.Peek().Y));

    private LogPlace GetEnd(int index) => new(GetKey(index), GetLength(GetItem(index)));

    /// <summary>Gets the length of what a line shows.</summary>
    private int GetLength(LogLine line)
    {
        if (line.DroppedCount is not (> 0 and var dropped))
        {
            return line.Text.Length;
        }

        using var untracked = Run.Untracked();
        var words = LogRow.FormatWords(UIStrings.Of(this).GetDroppedLines(dropped), dropped);
        var length = words.Characters.Length;
        words.Dispose();
        return length;
    }

    /// <summary>Finds the line at a point of the window, and what a press there selects. For characters it is the empty place between two of them.</summary>
    private (int Index, (LogPlace Start, LogPlace End) Unit)? Find(PointF64 position)
    {
        var (offset, viewport, origin) = (ScrollPart.Scroller?.GetOffsetOnWay().Y ?? 0, ScrollPart.Bind.Viewport.Peek().Height, Rows.GetPositionInWindow());
        position = ScrollPart.ToLayout(position);
        var point = new PointF64(position.X - origin.X, position.Y - origin.Y);
        var index = Rows.FindIndex(Math.Clamp(point.Y, offset, Math.Max(offset, offset + viewport - 1)));
        if (index < 0 || Rows.Find(index) is not { } found)
        {
            return null;
        }

        var row = (LogRow)found;
        var (top, height) = Rows.GetPlace(index);
        if (point.Y < top)
        {
            // Above the lines that are seen.
            var start = new LogPlace(GetKey(index), LogPlace.Head);
            return (index, (start, _dragUnit == 3 ? GetEnd(index) : start));
        }

        if (point.Y >= top + height)
        {
            // Below them.
            var end = GetEnd(index);
            return (index, (_dragUnit == 3 ? new LogPlace(end.Number, LogPlace.Head) : end, end));
        }

        var rowOrigin = row.GetPositionInWindow();
        var place = new PointF64(position.X - rowOrigin.X, position.Y - rowOrigin.Y);
        switch (_dragUnit)
        {
            case 2 when row.FindPlace(place) is { Column: >= 0 } inText:
                var word = row.FindWord(place);
                return (index, (inText with { Column = word.Start }, inText with { Column = word.End }));
            case 3:
                return (index, (new LogPlace(GetKey(index), LogPlace.Head), GetEnd(index)));
            default:
                var at = row.FindPlace(place);
                return (index, (at, at));
        }
    }

    /// <summary>Selects from what was pressed first, which stays selected on both ways, to the place of the pointer.</summary>
    private void Drag()
    {
        if (Find(_pointer) is not var (_, unit))
        {
            // The line there has no row yet.
            return;
        }

        var (start, end) = _dragStart;
        Selected = unit.Start.CompareTo(start) < 0 ? new LogSelection(end, unit.Start) : new LogSelection(start, unit.End.CompareTo(end) > 0 ? unit.End : end);
    }

    private void EndDrag()
    {
        _pull?.Stop();
        if (_dragUnit == 0)
        {
            return;
        }

        _dragUnit = 0;
        if (!Bind.Selected.Peek().IsEmpty)
        {
            // Who has selected something wants to read it.
            IsFollowing = false;
        }

        IsHeld = false;
    }

    /// <summary>Gets how far the pointer is above or below the lines.</summary>
    private double GetPull()
    {
        var (viewport, y) = (ScrollPart.Bind.Viewport.Peek().Height, ScrollPart.ToLayout(_pointer).Y - ScrollPart.GetPositionInWindow().Y);
        return y < 0 ? y : Math.Max(0, y - viewport);
    }

    /// <summary>Moves the lines while the pointer is above or below them. The farther it is, the faster they go.</summary>
    private void Pull()
    {
        ScrollPart.ScrollBy(0, GetPull() / 2, Motion.None);
        Update();
        Drag();
    }

    /// <summary>Lets the selection go to another place with a key. The first one selects a whole line.</summary>
    private void Extend(Key key)
    {
        var (count, selected) = (Bind.ItemCount.Peek(), Bind.Selected.Peek());
        var isBehindAll = false;
        if (selected.IsEmpty)
        {
            var from = Bind.CurrentIndex.Peek() is >= 0 and var current ? current : FindFirst();
            var (start, end) = (new LogPlace(GetKey(from), LogPlace.Head), from + 1 < count ? new LogPlace(GetKey(from + 1), LogPlace.Head) : GetEnd(from));
            selected = key is Key.Up or Key.PageUp or Key.Home or Key.Left ? new LogSelection(end, end) : new LogSelection(start, start);
            isBehindAll = from + 1 == count && key is (Key.Up or Key.PageUp);
        }

        // A line that has gone or is hidden lies between two others.
        var active = selected.Active;
        var index = FindIndex(active.Number);
        if (index == count || GetKey(index) != active.Number)
        {
            (index, active) = index == count ? (count - 1, GetEnd(count - 1)) : (index, new LogPlace(GetKey(index), LogPlace.Head));
        }

        if (isBehindAll)
        {
            // As if there were one more line, so that the first step selects the last one.
            (index, active) = (count, active with { Column = LogPlace.Head });
        }

        var height = Rows.GetPlace(Math.Min(index, count - 1)).Height;
        var page = height > 0 ? Math.Max(1, (int)(ScrollPart.Bind.Viewport.Peek().Height / height) - 1) : 1;
        var place = key switch
        {
            Key.Up => Move(-1),
            Key.Down => Move(1),
            Key.PageUp => Move(-page),
            Key.PageDown => Move(page),
            Key.Home => new LogPlace(GetKey(0), LogPlace.Head),
            Key.End => GetEnd(count - 1),
            _ => Step(isBack: (key == Key.Left) != Bind.IsRightToLeft.Peek()),
        };
        Selected = selected with { Active = place };
        index = Math.Min(FindIndex(place.Number), count - 1);
        SetCurrentIndex(index);
        Rows.GoTo(index, ControlMotions.Scroll);
        IsFollowing = false;

        LogPlace Move(int by)
        {
            var next = index + by;
            return next < 0 ? new LogPlace(GetKey(0), LogPlace.Head)
                : next >= count ? GetEnd(count - 1)
                : new LogPlace(GetKey(next), FindColumn(GetItem(next), active.Column));
        }

        // The column can lie within a character of the other line.
        int FindColumn(LogLine line, int column)
        {
            column = Math.Min(column, GetLength(line));
            return column > 0 && column < line.Text.Length && char.IsSurrogatePair(line.Text[column - 1], line.Text[column]) ? column - 1 : column;
        }

        LogPlace Step(bool isBack)
        {
            var text = GetItem(index).Text;
            var column = Math.Min(active.Column, text.Length);
            if (isBack)
            {
                return column > 0 ? active with { Column = column - (column > 1 && char.IsSurrogatePair(text[column - 2], text[column - 1]) ? 2 : 1) }
                    : column == 0 ? active with { Column = LogPlace.Head }
                    : index > 0 ? GetEnd(index - 1) : active;
            }

            return column < 0 ? active with { Column = 0 }
                : column < text.Length ? active with { Column = column + StringInfo.GetNextTextElementLength(text[column..]) }
                : index + 1 < count ? new LogPlace(GetKey(index + 1), LogPlace.Head) : active;
        }
    }

    /// <summary>Goes to a match and selects it.</summary>
    /// <param name="way">1 for the next one, or -1 for the one before.</param>
    private bool Find(int way)
    {
        Update();
        using var untracked = Run.Untracked();
        var (count, selected) = (ItemCount, Selected);
        if (SearchText is not { Length: > 0 } search || count == 0)
        {
            return false;
        }

        // It goes on behind what is selected, and otherwise it begins with what is seen.
        var (offset, viewport) = (ScrollPart.Offset.Y, ScrollPart.Viewport.Height);
        var from = !selected.IsEmpty ? (way > 0 ? selected.End : selected.Start)
            : new LogPlace(GetKey(Math.Max(0, Rows.FindIndex(way > 0 ? offset : offset + viewport - 1))), way > 0 ? 0 : int.MaxValue);
        var first = FindIndex(from.Number);
        if (first == count || (way < 0 && GetKey(first) != from.Number))
        {
            // The line has gone or is hidden, and this is the one after it.
            first = way < 0 ? (first + count - 1) % count : 0;
        }

        for (var step = 0; step <= count; step++)
        {
            var index = (int)((first + ((long)way * step) + count) % count);
            var line = GetItem(index);
            var text = line.Text;

            // The first line comes again at the end, for what was on the other side of the place.
            var column = step > 0 || line.Number != from.Number ? (way > 0 ? 0 : text.Length) : Math.Clamp(from.Column, 0, text.Length);
            var start = way > 0 ? text[column..].IndexOf(search, SearchComparison) : text[..column].LastIndexOf(search, SearchComparison);
            if (start < 0)
            {
                continue;
            }

            start += way > 0 ? column : 0;
            Selected = new LogSelection(new LogPlace(line.Number, start), new LogPlace(line.Number, start + search.Length));
            SetCurrentIndex(index);
            Rows.GoTo(index, ControlMotions.Scroll);
            IsFollowing = false;
            return true;
        }

        return false;
    }

    private void AddCommands()
    {
        if (_copy is not null)
        {
            return;
        }

        _copy = new Command(UIStrings.English.Copy, () => ClipboardWriter.Write(Clipboard, GetSelectedText()))
        {
            Gesture = KeyGesture.Primary(Key.C),
            IsDefault = true,
            CanExecute = () => !Selected.IsEmpty && Clipboard is not null,
        };
        _selectAll = new Command(UIStrings.English.SelectAll, SelectAllText)
        {
            Gesture = KeyGesture.Primary(Key.A),
            IsDefault = true,
            CanExecute = () => ItemCount > 0,
        };
        _copy.Bind.Text.BindTo(EditWords.Copy.For(this));
        _selectAll.Bind.Text.BindTo(EditWords.SelectAll.For(this));
        Commands.Add(_copy);
        Commands.Add(_selectAll);
    }
}
