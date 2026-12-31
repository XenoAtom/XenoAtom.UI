// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;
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

    /// <summary>Takes what the source of the text has made of the one that somebody has written. It belongs to the same step of undo. A secret has no source.</summary>
    public void Answer(string answer)
    {
        var document = (FieldDocument)text;
        var written = document.ToString();
        if (answer != written)
        {
            var change = new TextAnswer(written, answer);
            MoveMarks(change.Start, change.Length, change.Text.Length);
            _selection = change.Move(_selection);
            document.Answer(change.Start, change.Length, change.Text.Span, _selection);
            _column = double.NaN;
            Version++;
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
            var clean = buffer.Span[..TextCharacters.Clean(added, buffer.Span, IsMultiline ? "\n" : " ")];
            clean = clean[..TextCharacters.FindFit(clean, room)];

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
        var limit = MaxLength > 0 ? Math.Max(MaxLength, before.Length) : int.MaxValue;
        if (!rule.Change(before, start, length, added, limit, result, out var resultLength, out var caret))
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
        var (same, sameEnd) = TextAnswer.FindDifference(before, result);
        Replace(same, before.Length - same - sameEnd, result[same..^sameEnd], kind, time, new EditorSelection(caret, new TextPosition(caret) { IsAfterPrevious = caret > 0 && !added.IsEmpty }));
        return true;
    }

    private void Replace(int start, int length, ReadOnlySpan<char> added, EditKind kind, TimeSpan time, EditorSelection after)
    {
        MoveMarks(start, length, added.Length);
        text.Replace(start, length, added, kind, _selection, after, time);
        _selection = after;
        _column = double.NaN;
        Version++;
    }

    private void MoveMarks(int start, int length, int newLength)
    {
        foreach (var mark in Marks)
        {
            var range = mark.Range;
            if (range.End > start)
            {
                mark.Range = range.Start >= start + length ? Offset(range, newLength - length) : new TextRange(Math.Min(range.Start, start), Math.Min(range.Start, start));
            }
        }
    }

    /// <summary>Gets the length of the first character of a text, as a person sees it. The analysis for a secret leaves nothing about it in memory.</summary>
    private int GetCharacterLength(ReadOnlySpan<char> characters)
        => !IsSecret || TextCharacters.IsSingle(characters) ? TextCharacters.GetLength(characters) : StringInfo.GetNextTextElementLength(characters);

    /// <inheritdoc cref="TextCharacters.FindStart"/>
    public int FindCharacterStart(int index)
    {
        if (!IsSecret || index <= 0 || index >= text.Length)
        {
            return TextCharacters.FindStart(text, index);
        }

        var characters = ((SecretText)text).Characters;
        var start = 0;
        while (GetCharacterLength(characters[start..]) is var next && start + next <= index)
        {
            start += next;
        }

        return start;
    }

    private int FindCharacterEnd(int index)
        => IsSecret && index < text.Length ? index + GetCharacterLength(((SecretText)text).Characters[index..]) : TextCharacters.FindEnd(text, index);

    /// <inheritdoc cref="TextCharacters.FindBackspace"/>
    private int FindBackspace(int caret) => caret == 0 ? 0 : TextCharacters.FindBackspace(text, FindCharacterStart(caret - 1), caret);
}

/// <summary>The words of a layout.</summary>
internal readonly struct LayoutWords(ReusableTextLayout layout) : IWordSource
{
    public ReadOnlySpan<char> Text => layout.Text;

    public TextRange GetWord(int index) => layout.GetWord(index);
}
