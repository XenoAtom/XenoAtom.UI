// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What the user has selected in a <see cref="TextBlock"/>, with its commands and its menu. Only a text that can be selected has one.</summary>
internal sealed class TextSelection
{
    private readonly TextBlock _owner;

    // In the whole text. A text that has changed can be shorter.
    private readonly State<TextRange> _range = new(default);
    private int _anchor;

    // What a press selects while the pointer moves: characters, words or paragraphs, and what it has selected first.
    private int _dragUnit;
    private TextRange _dragStart;

    private Command? _copy;
    private Command? _selectAll;

    // While it is open, the keyboard is there and comes back.
    private Menu? _menu;

    public TextSelection(TextBlock owner) => _owner = owner;

    /// <summary>Gets what is selected. A function that reads it runs again when it changes.</summary>
    public TextRange Range
    {
        get
        {
            var range = _range.Value;
            var text = _owner.Shown is { } lines ? lines.Text : default;
            return new TextRange(Clamp(range.Start, text), Clamp(range.End, text));

            // The place can be in the middle of a pair now.
            static int Clamp(int index, ReadOnlySpan<char> text)
                => index >= text.Length ? text.Length
                : index > 0 && char.IsLowSurrogate(text[index]) && char.IsHighSurrogate(text[index - 1]) ? index - 1
                : index;
        }
    }

    private IPlatformClipboard? Clipboard => _owner.Window?.Application?.Clipboard;

    public void Press(ref PointerEvent e)
    {
        if (e.Button != PointerButton.Left || _owner.Shown is not { } lines)
        {
            return;
        }

        _dragUnit = Math.Clamp(e.ClickCount, 1, 3);
        var unit = GetUnit(lines, e);
        if (_dragUnit == 1 && (e.Modifiers & KeyModifiers.Shift) != 0)
        {
            unit = new TextRange(_anchor, _anchor);
        }

        _dragStart = unit;
        _anchor = unit.Start;
        Drag(lines, e);
        e.IsHandled = true;
    }

    public void Move(ref PointerEvent e)
    {
        if (_dragUnit == 0)
        {
            return;
        }

        e.IsHandled = true;
        if (e.IsDragging && _owner.Shown is { } lines)
        {
            Drag(lines, e);
        }
    }

    public void Release(ref PointerEvent e)
    {
        if (_dragUnit != 0 && e.Button == PointerButton.Left)
        {
            _dragUnit = 0;
            e.IsHandled = true;
        }
    }

    public void Cancel() => _dragUnit = 0;

    public void GetFocus()
    {
        if (_copy is null)
        {
            _copy = new Command("Copy", Copy)
            {
                Gesture = KeyGesture.Primary(Key.C),
                IsDefault = true,
                CanExecute = () => Range.Length > 0 && Clipboard is not null,
            };
            _selectAll = new Command("Select all", SelectAll)
            {
                Gesture = KeyGesture.Primary(Key.A),
                IsDefault = true,
                CanExecute = () => _owner.Shown is { Text.Length: > 0 },
            };
            _owner.Commands.Add(_copy);
            _owner.Commands.Add(_selectAll);
        }
    }

    /// <summary>Without the keyboard nothing is selected, so there is one selection in a window that a copy can mean.</summary>
    public void LoseFocus()
    {
        if (!_owner.IsFocused && _menu is null)
        {
            _range.Value = default;
        }
    }

    /// <summary>The text cannot be selected any more, or has left its window.</summary>
    public void End()
    {
        _menu?.Close();
        _dragUnit = 0;
        _range.Value = default;
        if (_copy is not null)
        {
            _owner.Commands.Remove(_copy);
            _owner.Commands.Remove(_selectAll!);
            (_copy, _selectAll) = (null, null);
        }
    }

    public void Draw(DrawContext context, TextLines lines, PointF64 position)
    {
        if (Range is { Length: > 0 } range)
        {
            lines.FillRange(context, range, position, _owner.IsFocused ? ThemeColor.AccentSoft : ThemeColor.Choice);
        }
    }

    /// <summary>Shows the menu of the text.</summary>
    public void OpenMenu(ContextRequestedEventArgs e)
    {
        e.IsHandled = true;
        GetFocus();
        _menu = new Menu(new MenuItem(_copy!), new MenuItem(_selectAll!));
        _menu.Closed += (_, _) =>
        {
            _menu = null;
            LoseFocus();
        };
        _menu.Open(_owner, _owner, e.Position);
    }

    private void Copy()
    {
        if (_owner.Shown is { } lines && Range is { Length: > 0 } range)
        {
            ClipboardWriter.Write(Clipboard, lines.Text[range.Start..range.End].ToString());
        }
    }

    private void SelectAll()
    {
        _anchor = 0;
        _range.Value = new TextRange(0, _owner.Shown?.Text.Length ?? 0);
    }

    /// <summary>Selects from what was pressed first, which stays selected on both ways, to the place of the pointer.</summary>
    private void Drag(TextLines lines, in PointerEvent e)
    {
        var unit = GetUnit(lines, e);
        _range.Value = new TextRange(Math.Min(unit.Start, _dragStart.Start), Math.Max(unit.End, _dragStart.End));
    }

    /// <summary>Gets what a press selects at the pointer. For characters it is the empty place between two of them.</summary>
    private TextRange GetUnit(TextLines lines, in PointerEvent e)
    {
        var point = e.GetPosition(_owner);
        var place = new PointF64(point.X - _owner.GetLeft(lines), point.Y);
        var hit = lines.HitTest(place);
        switch (_dragUnit)
        {
            case 1:
                var index = lines.GetWholeIndex(hit, place);
                return new TextRange(index, index);
            case 2:
                var word = lines.GetWord(hit.Character.Start);
                return new TextRange(lines.GetWholeIndex(word.Start), lines.GetWholeIndex(word.End));
            default:
                var text = lines.Text;
                var start = lines.GetWholeIndex(hit.Character.Start);
                var length = text[start..].IndexOf('\n');
                return new TextRange(text[..start].LastIndexOf('\n') + 1, length < 0 ? text.Length : start + length);
        }
    }
}
