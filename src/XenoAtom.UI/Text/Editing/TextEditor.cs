// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Text;

/// <summary>Where a caret goes.</summary>
internal enum CaretMove
{
    /// <summary>One character on the screen.</summary>
    Left,
    Right,

    /// <summary>One word on the screen.</summary>
    WordLeft,
    WordRight,
    LineStart,
    LineEnd,
    Up,
    Down,
    PageUp,
    PageDown,
    TextStart,
    TextEnd,
}

/// <summary>The place for a text that comes later, such as the one of the clipboard. Changes before it move it.</summary>
internal sealed class TextMark(TextRange range)
{
    public TextRange Range { get; set; } = range;

    /// <summary>Gets or sets whether the place is gone, because somebody has gone back to an earlier text.</summary>
    public bool IsLost { get; set; }
}

/// <summary>How a text to edit looks.</summary>
internal readonly record struct EditorLook(TextService Texts, ThemeText Style, double MaxWidth);

/// <summary>
/// The caret, the selection and the text in work of an input method, over an <see cref="EditorText"/>. All controls in which somebody writes share it, and differ
/// only by its rules. It knows no visual, no window and no key.
/// </summary>
/// <remarks>
/// There are two texts. The document is what the app gets. What is seen can differ: a text in work stands in the place of the selection, and a secret shows a
/// bullet for each character. <see cref="Layout"/> has the seen one, and <see cref="GetSeen"/> goes from one to the other.
/// </remarks>
internal sealed class TextEditor(EditorText text)
{
    private const char Bullet = '•';

    private static readonly SearchValues<char> s_controls = SearchValues.Create([.. Enumerable.Range(0, 0xA0).Select(static c => (char)c).Where(static c => char.IsControl(c)), '\u2028', '\u2029']);

    private readonly ReusableTextLayout _layout = new();
    private EditorLook _look;
    private (int Text, int Composition) _laidOut = (-1, 0);
    private EditorSelection _selection;

    // Where up and down come from, until the caret moves in another way.
    private double _column = double.NaN;

    private string _composition = "";
    private TextInputEvent _compositionEvent;
    private int _compositionVersion;

    // In the order in which they were asked for.
    private List<TextMark>? _marks;

    // An empty list in the place of null would be a new object with each key, except where the compiler finds out that nobody needs it.
    private ReadOnlySpan<TextMark> Marks => CollectionsMarshal.AsSpan(_marks);

    public EditorText Text => text;

    /// <summary>Gets or sets whether the characters are not shown.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Gets or sets whether the text can have several lines.</summary>
    public bool IsMultiline { get; init; }

    /// <summary>Gets what the text of the user has to be, or <see langword="null"/>.</summary>
    public ITextRule? Rule { get; init; }

    /// <summary>Gets or sets the largest number of characters of .NET, or 0.</summary>
    public int MaxLength { get; set; }

    /// <summary>Gets the lines of a page, for the moves by page.</summary>
    public int LinesInPage { get; set; } = 1;

    public EditorSelection Selection => _selection;

    /// <summary>Gets a number that changes with all that can be seen.</summary>
    public int Version { get; private set; }

    /// <summary>Gets the text in work of an input method, or an empty one.</summary>
    public string Composition => _composition;

    public bool IsComposing => _composition.Length > 0;

    /// <summary>Gets or sets how the text looks. Nothing here needs it before the first question for a place.</summary>
    public EditorLook Look
    {
        get => _look;
        set
        {
            if (_look != value)
            {
                _look = value;
                _laidOut = (-1, 0);
                Version++;
            }
        }
    }

    /// <summary>Gets what is seen. It is made again when it is old.</summary>
    /// <exception cref="InvalidOperationException">There is no <see cref="Look"/> yet.</exception>
    public ReusableTextLayout Layout
    {
        get
        {
            if (_laidOut != (text.Version, _compositionVersion))
            {
                if (_look.Texts is null)
                {
                    throw new InvalidOperationException("The text was never shown.");
                }

                MakeLayout();
                _laidOut = (text.Version, _compositionVersion);
            }

            return _layout;
        }
    }

    // ---- What is seen

    /// <summary>Gets the caret in <see cref="Layout"/>, or <see langword="null"/> when the input method hides it.</summary>
    public TextPosition? SeenCaret => !IsComposing ? new TextPosition(GetSeen(_selection.Caret.Index)) { IsAfterPrevious = _selection.Caret.IsAfterPrevious }
        : _compositionEvent.Caret < 0 ? null
        : new TextPosition(SeenComposition.Start + GetSeenLength(_composition.AsSpan(0, _compositionEvent.Caret))) { IsAfterPrevious = _compositionEvent.Caret > 0 };

    /// <summary>Gets the selection in <see cref="Layout"/>. A text in work stands in its place.</summary>
    public TextRange SeenSelection => IsComposing ? default : new TextRange(GetSeen(_selection.Start), GetSeen(_selection.End));

    /// <summary>Gets the text in work in <see cref="Layout"/>.</summary>
    public TextRange SeenComposition
    {
        get
        {
            var start = GetSeenOfText(_selection.Start);
            return new TextRange(start, IsComposing ? start + GetSeenLength(_composition) : start);
        }
    }

    /// <summary>Gets the parts of the text in work.</summary>
    public int PartCount => _compositionEvent.Parts.Length;

    /// <summary>Gets a part of the text in work in <see cref="Layout"/>, and whether the user chooses another text for it now.</summary>
    public (TextRange Range, bool IsActive) GetPart(int index)
    {
        var part = _compositionEvent.Parts[index];
        var start = SeenComposition.Start;

        // Both ends are counted from the start: a part can begin with the accent of the letter before it, and a secret has one bullet for both.
        return (new TextRange(start + GetSeenLength(_composition.AsSpan(0, part.Start)), start + GetSeenLength(_composition.AsSpan(0, part.Start + part.Length))), part.IsActive);
    }

    /// <summary>Gets the length of the document as a person sees it. Of a secret it is the number of bullets.</summary>
    public int SeenLength => GetSeenOfText(text.Length);

    /// <summary>Gets the place in <see cref="Layout"/> of a place in the document.</summary>
    public int GetSeen(int index)
    {
        var seen = GetSeenOfText(index);
        if (!IsComposing || index <= _selection.Start)
        {
            return seen;
        }

        var composition = SeenComposition;
        return index < _selection.End ? composition.End : seen + composition.Length - (GetSeenOfText(_selection.End) - composition.Start);
    }

    /// <summary>Gets the place in the document of a place in <see cref="Layout"/>. There must be no text in work.</summary>
    public int GetIndex(int seen)
    {
        if (!IsSecret)
        {
            return seen;
        }

        var characters = ((SecretText)text).Characters;
        var index = 0;
        for (; seen > 0 && index < characters.Length; seen--)
        {
            index += GetCharacterLength(characters[index..]);
        }

        return index;
    }

    private int GetSeenOfText(int index) => IsSecret ? GetSeenLength(((SecretText)text).Characters[..index]) : index;

    private int GetSeenLength(ReadOnlySpan<char> characters)
    {
        if (!IsSecret)
        {
            return characters.Length;
        }

        var count = 0;
        for (; !characters.IsEmpty; count++)
        {
            characters = characters[GetCharacterLength(characters)..];
        }

        return count;
    }

    private void MakeLayout()
    {
        var composition = SeenComposition;
        var (start, end) = (composition.Start, GetSeenOfText(_selection.End));
        var length = SeenLength;
        var total = IsComposing ? length - (end - start) + composition.Length : length;
        using var buffer = new PooledBuffer<char>(total);
        var seen = buffer.Span[..total];
        if (IsSecret)
        {
            seen.Fill(Bullet);
        }
        else if (IsComposing)
        {
            text.CopyTo(0, seen[..start]);
            _composition.CopyTo(seen[start..]);
            text.CopyTo(_selection.End, seen[composition.End..]);
        }
        else
        {
            text.CopyTo(0, seen);
        }

        if (!IsMultiline)
        {
            // A text of the app can have several lines. It stays as it is, but it is seen as one line.
            for (var rest = seen; rest.IndexOfAny(s_controls) is >= 0 and var index; rest = rest[(index + 1)..])
            {
                if (rest[index..].StartsWith("\r\n"))
                {
                    // One character for the caret, as in the document. The second half has no width.
                    rest[index++] = ' ';
                    rest[index] = '\u034F';
                }
                else
                {
                    rest[index] = ' ';
                }
            }
        }

        _look.Texts.BuildEdited(seen, _look.Style, _look.MaxWidth, _layout);
    }

    // ---- Caret and selection

    /// <summary>Selects a part of the text.</summary>
    /// <param name="anchor">The end that stays when the selection grows.</param>
    /// <param name="caret">The end with the caret.</param>
    public void Select(int anchor, TextPosition caret)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(anchor);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(anchor, text.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(caret.Index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(caret.Index, text.Length);
        _column = double.NaN;
        SetSelection(new EditorSelection(anchor, caret));
    }

    /// <summary>Gets a copy of what is selected. A secret gives nothing.</summary>
    public string GetSelectedText()
        => IsSecret ? "" : string.Create(_selection.Length, (text, _selection.Start), static (destination, from) => from.text.CopyTo(from.Start, destination));

    public void SelectAll() => Select(0, new TextPosition(text.Length));

    /// <summary>Selects the word at a place in <see cref="Layout"/>, as a double click does.</summary>
    /// <returns>The word in the document.</returns>
    public TextRange SelectWord(int seen)
    {
        var word = GetWord(seen);
        Select(word.Start, new TextPosition(word.End));
        return word;
    }

    /// <summary>Gets the word at a place in <see cref="Layout"/>, in the document. A secret is one word, because its words would tell something.</summary>
    public TextRange GetWord(int seen)
    {
        if (IsSecret)
        {
            return new TextRange(0, text.Length);
        }

        // Behind the last character, the word before it is meant.
        var word = Layout.GetWord(seen);
        return word.Length == 0 && seen > 0 ? Layout.GetWord(seen - 1) : word;
    }

    /// <summary>Gets the line at a place in <see cref="Layout"/>, in the document, with the line break at its end.</summary>
    public TextRange GetLine(TextPosition seen)
    {
        var line = Layout.Lines[Layout.GetLineIndex(seen)].Range;
        return new TextRange(GetIndex(line.Start), GetIndex(line.End));
    }

    /// <summary>Moves the caret.</summary>
    /// <param name="move">Where it goes.</param>
    /// <param name="extends">Whether the selection grows. Otherwise it ends.</param>
    /// <param name="stopsAtWordEnd">Whether a move by word stops at the end of a word, as on a Mac, or at the start of the next one, as on Windows.</param>
    public void Move(CaretMove move, bool extends, bool stopsAtWordEnd)
    {
        var column = _column;
        var target = FindTarget(move, extends, stopsAtWordEnd, ref column);
        Select(extends ? _selection.Anchor : target.Index, target);
        _column = column;
    }

    private TextPosition FindTarget(CaretMove move, bool extends, bool stopsAtWordEnd, ref double column)
    {
        var layout = Layout;
        var caret = new TextPosition(GetSeen(_selection.Caret.Index)) { IsAfterPrevious = _selection.Caret.IsAfterPrevious };
        var lineIndex = layout.GetLineIndex(caret);
        var line = layout.Lines[lineIndex];
        if (!extends && !_selection.IsEmpty && move is CaretMove.Left or CaretMove.Right)
        {
            // The selection ends at the side to which the arrow points.
            return new TextPosition(move == CaretMove.Left != line.IsRightToLeft ? _selection.Start : _selection.End);
        }

        switch (move)
        {
            case CaretMove.Left:
                return ToDocument(layout.GetPositionLeftOf(caret));
            case CaretMove.Right:
                return ToDocument(layout.GetPositionRightOf(caret));
            case CaretMove.WordLeft or CaretMove.WordRight:
                return new TextPosition(FindWord(_selection.Caret.Index, isForward: move == CaretMove.WordRight != line.IsRightToLeft, stopsAtWordEnd));
            case CaretMove.LineStart:
                return ToDocument(new TextPosition(line.Range.Start));
            case CaretMove.LineEnd:
                return ToDocument(new TextPosition(line.ShownEnd) { IsAfterPrevious = line.ShownEnd > line.Range.Start });
            case CaretMove.TextStart:
                return new TextPosition(0);
            case CaretMove.TextEnd:
                return new TextPosition(text.Length);
        }

        var way = move switch
        {
            CaretMove.Up => -1,
            CaretMove.Down => 1,
            CaretMove.PageUp => -LinesInPage,
            _ => LinesInPage,
        };
        var next = Math.Clamp(lineIndex + way, 0, layout.Lines.Length - 1);
        if (next == lineIndex)
        {
            // Beyond the first and the last line is the end of the text.
            return new TextPosition(way < 0 ? 0 : text.Length);
        }

        if (double.IsNaN(column))
        {
            column = layout.GetCaret(caret).Left;
        }

        var place = layout.Lines[next];
        return ToDocument(layout.HitTest(new PointF64(column, place.Top + (place.Height / 2))).Position);
    }

    private TextPosition ToDocument(TextPosition seen) => seen with { Index = GetIndex(seen.Index) };

    /// <summary>Finds the end of a move by word.</summary>
    private int FindWord(int index, bool isForward, bool stopsAtWordEnd)
    {
        if (IsSecret)
        {
            return isForward ? text.Length : 0;
        }

        return WordMove.Find(new LayoutWords(Layout), index, isForward, stopsAtWordEnd);
    }

    private void SetSelection(EditorSelection selection)
    {
        if (selection != _selection)
        {
            _selection = selection;
            text.EndStep();
            Version++;
        }
    }

    // ---- Changes

    /// <summary>Replaces the whole text. The caret stays where it was, as far as there is text, and undo begins again.</summary>
    public void Load(string newText)
    {
        text.Load(newText);
        OnLoaded();
    }

    /// <summary>Does the same with a text that nobody has as a string.</summary>
    public void Load(ReadOnlySpan<char> newText)
    {
        text.Load(newText);
        OnLoaded();
    }

    private void OnLoaded()
    {
        _selection = new EditorSelection(FindCharacterStart(_selection.Anchor), new TextPosition(FindCharacterStart(_selection.Caret.Index)));
        _column = double.NaN;
        Version++;
        foreach (var mark in Marks)
        {
            mark.Range = new TextRange(_selection.Start, _selection.End);
        }
    }

    /// <summary>Replaces the whole secret, and wipes the one from before. A text that was asked for the old one does not come into the new one.</summary>
    public void LoadSecret(ReadOnlySpan<char> newText)
    {
        ((SecretText)text).Load(newText);
        _selection = new EditorSelection(text.Length);
        _column = double.NaN;
        Version++;
        foreach (var mark in Marks)
        {
            mark.IsLost = true;
        }
    }

    /// <summary>Writes a text in the place of the selection.</summary>
    /// <returns>Whether the text has changed.</returns>
    public bool Insert(ReadOnlySpan<char> added, EditKind kind, TimeSpan time) => Insert(new TextRange(_selection.Start, _selection.End), added, kind, time);

    /// <summary>Remembers the selection as the place for a text that comes later. <see cref="Insert(TextMark, ReadOnlySpan{char}, TimeSpan)"/> or <see cref="Remove"/> ends it.</summary>
    public TextMark Mark()
    {
        var mark = new TextMark(new TextRange(_selection.Start, _selection.End));
        (_marks ??= []).Add(mark);
        return mark;
    }

    public void Remove(TextMark mark) => _marks?.Remove(mark);

    /// <summary>Writes a text at the place where the selection was. What somebody has written since then stays behind it.</summary>
    /// <returns>Whether the text has changed.</returns>
    public bool Insert(TextMark mark, ReadOnlySpan<char> added, TimeSpan time)
    {
        var order = Marks.IndexOf(mark);
        Remove(mark);
        if (mark.IsLost)
        {
            return false;
        }

        var (start, length) = (mark.Range.Start, text.Length - mark.Range.Length);
        if (!Insert(mark.Range, added, EditKind.Other, time))
        {
            return false;
        }

        // Who has asked later gets the place behind it. The answers can come in another order.
        foreach (var later in Marks[order..])
        {
            if (later.Range.Start == start)
            {
                later.Range = Offset(later.Range, text.Length - length);
            }
        }

        return true;
    }

    private bool Insert(TextRange range, ReadOnlySpan<char> added, EditKind kind, TimeSpan time)
    {
        var room = MaxLength > 0 ? Math.Max(0, MaxLength - (text.Length - range.Length)) : int.MaxValue;
        using var buffer = new PooledBuffer<char>(added.Length);
        try
        {
            var clean = buffer.Span[..Clean(added, buffer.Span)];
            if (clean.Length > room)
            {
                clean = clean[..FindEnd(clean, room)];
            }

            // What cannot be written does not delete what is selected.
            return (!clean.IsEmpty || added.IsEmpty)
                && Replace(range.Start, range.Length, clean, kind, time, isElsewhere: range != new TextRange(_selection.Start, _selection.End));
        }
        finally
        {
            if (IsSecret)
            {
                SecretText.Wipe(buffer.Span);
            }
        }

        // Gets how much of a text has room, without a part of a character.
        int FindEnd(ReadOnlySpan<char> text, int room)
        {
            var end = 0;
            while (end < text.Length && GetCharacterLength(text[end..]) is var next && end + next <= room)
            {
                end += next;
            }

            return end;
        }
    }

    /// <summary>Deletes the selection, or what a key means when there is none.</summary>
    /// <param name="move">Where the caret would go: to the left for Backspace, to the right for Delete. The side is the one of the text, not of the screen.</param>
    /// <param name="time">When it happens.</param>
    /// <returns>Whether the text has changed.</returns>
    public bool Delete(CaretMove move, TimeSpan time)
    {
        if (!_selection.IsEmpty)
        {
            return Replace(_selection.Start, _selection.Length, default, EditKind.Other, time);
        }

        var caret = _selection.Caret.Index;
        var target = move switch
        {
            CaretMove.Left => FindBackspace(caret),
            CaretMove.Right => FindCharacterEnd(caret),
            CaretMove.WordLeft => FindWord(caret, isForward: false, stopsAtWordEnd: true),
            CaretMove.WordRight => FindWord(caret, isForward: true, stopsAtWordEnd: true),
            _ => FindLineEnd(move == CaretMove.LineEnd),
        };
        var (start, end) = (Math.Min(caret, target), Math.Max(caret, target));
        var kind = move switch
        {
            CaretMove.Left => EditKind.Backspace,
            CaretMove.Right => EditKind.Delete,
            _ => EditKind.Other,
        };
        return Replace(start, end - start, default, kind, time);

        int FindLineEnd(bool isEnd)
        {
            var column = 0.0;
            return FindTarget(isEnd ? CaretMove.LineEnd : CaretMove.LineStart, extends: true, stopsAtWordEnd: false, ref column).Index;
        }
    }

    /// <summary>Deletes text around the caret, as an input method wants it. It never deletes a half of a character.</summary>
    /// <returns>Whether the text has changed.</returns>
    public bool DeleteAround(int before, int after, TimeSpan time)
    {
        var start = FindCharacterStart(_selection.Start - Math.Clamp(before, 0, _selection.Start));
        var end = _selection.End + Math.Clamp(after, 0, text.Length - _selection.End);
        if (end > _selection.End && FindCharacterStart(end) is var last && last != end)
        {
            end = FindCharacterEnd(last);
        }

        if (_selection.IsEmpty)
        {
            return Replace(start, end - start, default, EditKind.Other, time);
        }

        // What is selected stays, and the input method replaces it later.
        return Replace(_selection.End, end - _selection.End, default, EditKind.Other, time, isElsewhere: true)
            | Replace(start, _selection.Start - start, default, EditKind.Other, time, isElsewhere: true);
    }

    public bool Undo() => text.CanUndo && Restore(text.Undo());

    public bool Redo() => text.CanRedo && Restore(text.Redo());

    // ---- Input methods

    /// <summary>Shows a text in work in the place of the selection. The document does not know it.</summary>
    public void Compose(in TextInputEvent input)
    {
        if (input.Text.Length == 0 && !IsComposing)
        {
            return;
        }

        // Numbers from outside: a wrong one must not fail later, in a frame.
        var length = input.Text.Length;
        var parts = input.Parts;
        foreach (var part in parts)
        {
            if (part.Start < 0 || part.Length < 0 || part.Start > length - part.Length)
            {
                parts = [];
                break;
            }
        }

        _composition = input.Text;
        _compositionEvent = input with { Caret = Math.Min(input.Caret, length), Parts = parts };
        _compositionVersion++;
        Version++;
    }

    public void EndComposition() => Compose(default);

    private static TextRange Offset(TextRange range, int distance) => new(range.Start + distance, range.End + distance);

    private bool Restore(EditorSelection selection)
    {
        _selection = selection;
        _column = double.NaN;
        Version++;
        foreach (var mark in Marks)
        {
            mark.IsLost = true;
        }

        return true;
    }

    /// <param name="start">The start of what goes.</param>
    /// <param name="length">The length of what goes.</param>
    /// <param name="added">What comes there.</param>
    /// <param name="kind">Why, for undo.</param>
    /// <param name="time">When, for undo.</param>
    /// <param name="isElsewhere">Whether the caret and the selection stay at their characters. Otherwise the caret goes behind the new text.</param>
    private bool Replace(int start, int length, ReadOnlySpan<char> added, EditKind kind, TimeSpan time, bool isElsewhere = false)
    {
        if (length == 0 && added.IsEmpty)
        {
            return false;
        }

        var (end, change) = (start + length, added.Length - length);
        var caret = start + added.Length;
        var after = new EditorSelection(caret, new TextPosition(caret) { IsAfterPrevious = added.Length > 0 });
        if (isElsewhere)
        {
            after = new EditorSelection(Move(_selection.Anchor), _selection.Caret with { Index = Move(_selection.Caret.Index) });
        }

        if (Rule is not null)
        {
            return ReplaceByRule(Rule, start, length, added, kind, time);
        }

        Replace(start, length, added, kind, time, after);
        return true;

        int Move(int index) => index >= end ? index + change : Math.Min(index, start);
    }

    /// <summary>Replaces a part of the text, and then what the rule makes of the rest. Both are one step of undo.</summary>
    private bool ReplaceByRule(ITextRule rule, int start, int length, ReadOnlySpan<char> added, EditKind kind, TimeSpan time)
    {
        using var buffer = new PooledBuffer<char>(text.Length + rule.MaxLength);
        var before = buffer.Span[..text.Length];
        var result = buffer.Span.Slice(text.Length, rule.MaxLength);
        text.CopyTo(0, before);
        if (!rule.Change(before, start, length, added, result, out var resultLength, out var caret))
        {
            return false;
        }

        result = result[..resultLength];
        if (before.SequenceEqual(result))
        {
            // Only a separator was deleted, which comes back. The caret goes over it, so that the next key finds a sign.
            caret = kind == EditKind.Delete ? start + length : caret;
            Select(caret, new TextPosition(caret));
            return false;
        }

        // Only what differs goes into the document, so letters beside each other are still one step of undo.
        var same = before.CommonPrefixLength(result);
        var sameEnd = 0;
        while (sameEnd < Math.Min(before.Length, result.Length) - same && before[^(sameEnd + 1)] == result[^(sameEnd + 1)])
        {
            sameEnd++;
        }

        Replace(same, before.Length - same - sameEnd, result[same..^sameEnd], kind, time, new EditorSelection(caret, new TextPosition(caret) { IsAfterPrevious = caret > 0 && !added.IsEmpty }));
        return true;
    }

    private void Replace(int start, int length, ReadOnlySpan<char> added, EditKind kind, TimeSpan time, EditorSelection after)
    {
        var (end, change) = (start + length, added.Length - length);
        foreach (var mark in Marks)
        {
            var range = mark.Range;
            if (range.End > start)
            {
                mark.Range = range.Start >= end ? Offset(range, change) : new TextRange(Math.Min(range.Start, start), Math.Min(range.Start, start));
            }
        }

        text.Replace(start, length, added, kind, _selection, after, time);
        _selection = after;
        _column = double.NaN;
        Version++;
    }

    /// <summary>Leaves out what no keyboard writes. In one line, a line break becomes a space.</summary>
    private int Clean(ReadOnlySpan<char> added, Span<char> destination)
    {
        var length = 0;
        for (var i = 0; i < added.Length; i++)
        {
            var c = added[i];
            switch (c)
            {
                case '\r' or '\n' or '\u2028' or '\u2029':
                    i += c == '\r' && i + 1 < added.Length && added[i + 1] == '\n' ? 1 : 0;
                    destination[length++] = IsMultiline ? '\n' : ' ';
                    break;
                case '\t':
                    destination[length++] = IsMultiline ? '\t' : ' ';
                    break;
                default:
                    if (!char.IsControl(c))
                    {
                        destination[length++] = c;
                    }

                    break;
            }
        }

        return length;
    }

    /// <summary>Gets the length of the first character of a text, as a person sees it.</summary>
    private int GetCharacterLength(ReadOnlySpan<char> characters)
    {
        // Two letters of Latin are two characters.
        if (characters.Length < 2 || (characters[0] is >= ' ' and < '\u0300' && characters[1] < '\u0300'))
        {
            return Math.Min(characters.Length, 1);
        }

        if (IsSecret)
        {
            // This leaves nothing about the text in memory. The analysis below does, and is of a newer Unicode, as the caret in the layout is.
            return StringInfo.GetNextTextElementLength(characters);
        }

        for (var look = 32;; look *= 4)
        {
            var part = GetStart(characters, look);
            using var buffer = new PooledBuffer<TextBoundaries>(part.Length + 1);
            var boundaries = buffer.Span[..(part.Length + 1)];
            TextAnalysis.GetBoundaries(part, TextBoundaries.Character, boundaries);
            var end = 1;
            while ((boundaries[end] & TextBoundaries.Character) == 0)
            {
                end++;
            }

            if (end < part.Length || part.Length == characters.Length)
            {
                return end;
            }
        }
    }

    /// <summary>Gets the first characters of a text, without a half of a pair at the end: its half would look like a character of its own.</summary>
    private static ReadOnlySpan<char> GetStart(ReadOnlySpan<char> characters, int most)
        => characters.Length <= most ? characters : characters[..(char.IsHighSurrogate(characters[most - 1]) ? most - 1 : most)];

    /// <summary>
    /// Gets the start of the character in which a place is, or the place itself between two characters. A place beyond the end is the end, so this also finds the
    /// place in a text that has changed.
    /// </summary>
    public int FindCharacterStart(int index)
    {
        if (index <= 0 || index >= text.Length)
        {
            return Math.Clamp(index, 0, text.Length);
        }

        if (IsSecret)
        {
            var characters = ((SecretText)text).Characters;
            var start = 0;
            while (GetCharacterLength(characters[start..]) is var next && start + next <= index)
            {
                start += next;
            }

            return start;
        }

        // The whole text would be long. The analysis has to begin where a character begins for sure: from the middle of a row of flags, it finds wrong pairs.
        for (var look = 64;; look *= 4)
        {
            // The place itself can be in the middle of a pair, so what is behind it belongs to the question.
            var first = Math.Max(0, index - look);
            var length = Math.Min(text.Length, index + 2) - first;
            using var buffer = new PooledBuffer<char>(length);
            var around = buffer.Span[..length];
            text.CopyTo(first, around);
            var sure = index - first;
            while (sure > 0 && !IsSureStart(around[sure - 1], around[sure]))
            {
                sure--;
            }

            if (sure == 0 && first > 0)
            {
                continue;
            }

            var found = index - first - sure;
            if (found > 0)
            {
                using var results = new PooledBuffer<TextBoundaries>(length - sure + 1);
                var boundaries = results.Span[..(length - sure + 1)];
                TextAnalysis.GetBoundaries(around[sure..], TextBoundaries.Character, boundaries);
                while (found > 0 && (boundaries[found] & TextBoundaries.Character) == 0)
                {
                    found--;
                }
            }

            return first + sure + found;
        }

        // Letters and signs of Latin, and the characters of Chinese and Japanese, begin after nearly everything. The rest needs the analysis.
        static bool IsSureStart(char before, char c)
            => c is (>= ' ' and < '\u0300') or (>= '\u3041' and <= '\u3096') or (>= '\u30A1' and <= '\u30FA') or (>= '\u4E00' and <= '\u9FFF')
                && before is < '\u0600' or (>= '\u3000' and <= '\u9FFF');
    }

    private int FindCharacterEnd(int index)
    {
        var length = text.Length - index;
        if (length <= 0)
        {
            return text.Length;
        }

        if (IsSecret)
        {
            return index + GetCharacterLength(((SecretText)text).Characters[index..]);
        }

        for (var look = 256;; look *= 4)
        {
            using var buffer = new PooledBuffer<char>(Math.Min(length, look));
            text.CopyTo(index, buffer.Span[..Math.Min(length, look)]);
            var after = length <= look ? buffer.Span[..length] : GetStart(buffer.Span, look - 1);
            if (GetCharacterLength(after) is var end && (end < after.Length || after.Length == length))
            {
                return index + end;
            }
        }
    }

    /// <summary>
    /// Finds what Backspace deletes: a whole character, but only its last sign in a script in which somebody types one after the other, such as a vowel in Hindi,
    /// Thai or Arabic. Letters of Latin, Greek and Cyrillic, and an emoji go with all that belongs to them.
    /// </summary>
    private int FindBackspace(int caret)
    {
        if (caret == 0)
        {
            return 0;
        }

        var start = FindCharacterStart(caret - 1);
        Span<char> character = stackalloc char[32];
        if (caret - start is < 2 or > 32)
        {
            return start;
        }

        character = character[..(caret - start)];
        text.CopyTo(start, character);
        var isValid = Rune.DecodeFromUtf16(character, out var first, out _) == OperationStatus.Done & Rune.DecodeLastFromUtf16(character, out var last, out var length) == OperationStatus.Done;
        var isSign = isValid && length < character.Length && first.Value is >= 0x0590 and not (>= 0x1E00 and < 0x2C00) and < 0xA000 && Rune.IsLetter(first)
            && last.Value is not (>= 0xFE00 and <= 0xFE0F)

            // The vowel "am" of Thai and Lao is a letter for Unicode.
            && (Rune.GetUnicodeCategory(last) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark || last.Value is 0x0E33 or 0x0EB3);
        Forget(character);
        return isSign ? caret - length : start;
    }

    private void Forget(Span<char> characters)
    {
        if (IsSecret)
        {
            SecretText.Wipe(characters);
        }
    }
}

/// <summary>The words of a layout.</summary>
internal readonly struct LayoutWords(ReusableTextLayout layout) : IWordSource
{
    public ReadOnlySpan<char> Text => layout.Text;

    public TextRange GetWord(int index) => layout.GetWord(index);
}
