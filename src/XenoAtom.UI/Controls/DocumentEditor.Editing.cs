// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

public abstract partial class DocumentEditor
{
    // The document that the lines and the carets are for, and which of its versions.
    private TextDocument? _shownDocument;
    private int _version;
    private bool _wasLoading;

    // The text in work of an input method.
    private TextInputEvent _composition;

    // The version after a text in work has taken the place of what was selected, or -1 when nothing was selected.
    private int _clearedVersion = -1;
    private bool _isClearing;

    // What an input method knows of the text. It is asked for with each frame, also while somebody only scrolls.
    private (int Version, int Start, string Text) _around = (-1, 0, "");

    /// <summary>
    /// Gets whether an input method shows a text in work at the caret, such as an accent that waits for its letter. The <see cref="Document"/> does not have this text. What was selected is away
    /// meanwhile, and comes back when there is no result, so an app that keeps the text for a crash takes the one of before. A function that reads it runs again when it changes.
    /// </summary>
    public bool IsComposing
    {
        get
        {
            _ = CaretsVersion;
            return HasComposition;
        }
    }

    /// <summary>The same for the library, which hears of a change in another way.</summary>
    internal bool HasComposition => _composition.Text is { Length: > 0 };

    internal TextNode? Root => _shownDocument!.Root;

    private int TextLength => TextNode.GetLength(Root);

    /// <summary>Gets <see cref="CanEdit"/> without a dependency of the current run.</summary>
    private bool CanEditNow
    {
        get
        {
            using var untracked = Run.Untracked();
            return CanEdit && IsEffectivelyEnabled;
        }
    }

    // ---- For an editor of an app

    /// <summary>Changes several parts of the text as an act of the user, as one step of undo. The carets stay at their characters.</summary>
    /// <param name="edits">The parts, in the order of the text. No two of them have a character in common. All places are those of the text before the first change.</param>
    /// <returns>Whether the text has changed. It does not when it cannot be changed now, see <see cref="CanEdit"/>.</returns>
    /// <exception cref="ArgumentException">The parts are not in order, or two of them have a character in common.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A part is not in the text.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Edit(ReadOnlySpan<TextEdit> edits) => Edit(edits, default, 0);

    /// <summary>Does the same as <see cref="Edit(ReadOnlySpan{TextEdit})"/>, and sets the carets.</summary>
    /// <param name="edits">The parts.</param>
    /// <param name="carets">The carets, with places in the new text. Without one the carets stay at their characters.</param>
    /// <param name="main">The index of the main one.</param>
    /// <returns>Whether the text has changed.</returns>
    /// <exception cref="ArgumentException">The parts are not in order, or two of them have a character in common.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A part is not in the text, a caret is not in the new text, or <paramref name="main"/> is not the index of a caret. Then nothing has changed.
    /// </exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Edit(ReadOnlySpan<TextEdit> edits, ReadOnlySpan<EditorCaret> carets, int main) => Edit(edits, edits, carets, main);

    /// <summary>Does the same as the others.</summary>
    /// <param name="edits">The parts to change.</param>
    /// <param name="moves">What moves the carets when none are given: the same change as <paramref name="edits"/>, maybe in smaller parts.</param>
    /// <param name="carets">The carets, or nothing.</param>
    /// <param name="main">The index of the main one.</param>
    private bool Edit(ReadOnlySpan<TextEdit> edits, ReadOnlySpan<TextEdit> moves, ReadOnlySpan<EditorCaret> carets, int main)
    {
        BeginCommand();
        VerifyCarets(carets, main, VerifyEdits(edits));
        if (!CanEditNow || edits.IsEmpty)
        {
            return false;
        }

        var (document, version) = (_shownDocument!, _version);

        // The document can have forgotten the first of very many changes, and then the carets do not know where they were.
        using var before = new PooledBuffer<EditorSelection>(CaretList.Count);
        CaretList.Items.CopyTo(before.Span);
        var mainBefore = CaretList.MainIndex;
        document.BeginStep(EditKind.Other, GetTime(), before.Span, default, 0, mainBefore);
        try
        {
            var shift = 0;
            foreach (ref readonly var edit in edits)
            {
                var text = edit.Text ?? "";
                document.Replace(edit.Start + shift, edit.Length, text);
                shift += text.Length - edit.Length;
            }

            Follow(movesCarets: false);
            using var buffer = new PooledBuffer<EditorSelection>(carets.IsEmpty ? before.Length : carets.Length);
            if (carets.IsEmpty)
            {
                Move(before.Span, moves, buffer.Span);
                CaretList.Set(buffer.Span, mainBefore);
                CaretList.Settle(new TextOfNode(Root));
            }
            else
            {
                for (var i = 0; i < carets.Length; i++)
                {
                    buffer.Span[i] = ToSelection(carets[i]);
                }

                CaretList.Set(buffer.Span, main);
            }
        }
        finally
        {
            document.EndStep(CaretList.Items, CaretList.MainIndex);
        }

        EndEdit(isEdited: _version != version);
        return _version != version;
    }

    /// <summary>Finds where carets are after some edits. Both are in the order of the text, so ten thousand edits at ten thousand carets are no problem.</summary>
    private static void Move(ReadOnlySpan<EditorSelection> carets, ReadOnlySpan<TextEdit> edits, Span<EditorSelection> moved)
    {
        var (first, last) = (default((int Edit, int Shift)), default((int Edit, int Shift)));
        for (var i = 0; i < carets.Length; i++)
        {
            var caret = carets[i];
            var start = MovePlace(edits, caret.Start, staysBefore: false, ref first);
            var end = Math.Max(start, MovePlace(edits, caret.End, staysBefore: !caret.IsEmpty, ref last));
            var isBackward = caret.Caret.Index < caret.Anchor;
            moved[i] = new EditorSelection(isBackward ? end : start, caret.Caret with { Index = isBackward ? start : end });
        }

        // It goes on where the caret before has ended.
        static int MovePlace(ReadOnlySpan<TextEdit> edits, int position, bool staysBefore, ref (int Edit, int Shift) next)
        {
            for (; next.Edit < edits.Length; next.Edit++)
            {
                ref readonly var edit = ref edits[next.Edit];
                if (position < edit.Start || (position == edit.Start && staysBefore))
                {
                    break;
                }

                if (position < edit.End)
                {
                    return edit.Start + next.Shift + (staysBefore ? 0 : edit.Text?.Length ?? 0);
                }

                next.Shift += (edit.Text?.Length ?? 0) - edit.Length;
            }

            return position + next.Shift;
        }
    }

    /// <summary>Writes a text at each caret, in the place of what is selected, as if somebody had pasted it.</summary>
    /// <param name="text">The text. Its line breaks become those of the document.</param>
    /// <returns>Whether the text has changed. It does not when it cannot be changed now, see <see cref="CanEdit"/>.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool Write(ReadOnlySpan<char> text)
    {
        BeginCommand();
        return Insert(text, EditKind.Other, GetTime());
    }

    // ---- The document

    /// <summary>Brings the lines and the carets to the document as it is now. Somebody else can have changed it since the last frame.</summary>
    internal void Sync()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        var document = Bind.Document.Peek();
        if (!ReferenceEquals(document, _shownDocument))
        {
            ArgumentNullException.ThrowIfNull(document, nameof(Document));
            if (_clearedVersion >= 0 && _shownDocument is { } old && old.Version == _clearedVersion)
            {
                // The text in work has no result, so what was selected before it goes back into the old document.
                old.TryTakeBack(out _);
            }

            (_shownDocument, _version, _around) = (document, document.Version, (-1, 0, ""));
            FieldHelper.Clear(ref _caretsAhead);
            _wasLoading = document.IsLoading;
            var wasComposing = ForgetComposition();
            DropPastes();
            _searchJob?.Cancel();
            Lines.Load(document.Root);
            Colors.Load(document.Root);
            _matches?.Apply(document, default);
            ForgetNotes();
            _folds?.Forget();
            _below?.Clear();
            _completions?.Close();
            _hint?.Close();
            CaretList.Set(new EditorSelection(0));
            ForgetView();
            OnDocumentChanged(default);
            TellCarets();
            if (wasComposing)
            {
                CancelComposition();
            }

            return;
        }

        Follow(movesCarets: true);
    }

    /// <summary>Lets the text stay as it is for another thread. The next change makes other nodes.</summary>
    /// <returns>Whether the lines have this text already.</returns>
    private bool KeepText()
    {
        using var untracked = Run.Untracked();
        return _shownDocument is { } document && document.Version == _version && document.CurrentSnapshot.Version == _version;
    }

    /// <summary>Lets a run hear of the text and of the carets, and gets both as they are now.</summary>
    private (EditorCarets Carets, TextNode? Root) Read()
    {
        if (Run.Current is null)
        {
            // A run hears of the text of the app with the next frame. It must not change what it can have read before.
            ReadSource();
        }

        _ = (Document.Version, CaretsVersion);
        if (Run.Current is { IsPure: true })
        {
            // To go with the document moves the view, writes properties and calls code of the app. A run that must only read, such as the one of a computed value, cannot do that.
            return (FindCarets(), Document.Root);
        }

        Sync();
        return (CaretList, Root);
    }

    // The carets for a document that the editor has not gone with yet.
    private (TextDocument Of, (int Text, int Carets) Version, EditorCarets Carets)? _caretsAhead;

    /// <summary>Finds where the carets are once the editor goes with the document, see <see cref="Follow"/>.</summary>
    private EditorCarets FindCarets()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        var document = Bind.Document.Peek();
        var (isShown, version) = (ReferenceEquals(document, _shownDocument), (document.Version, CaretList.Version));
        if (isShown && document.Version == _version)
        {
            return CaretList;
        }

        if (_caretsAhead is not var (of, at, known) || !ReferenceEquals(of, document) || at != version)
        {
            known = new EditorCarets();
            if (isShown)
            {
                known.Set(CaretList.Items, CaretList.MainIndex);
                if (!_wasLoading && document.TryGetChanges(_version, out var changes))
                {
                    known.Apply(changes);
                }

                known.Settle(new TextOfNode(document.Root));
            }

            _caretsAhead = (document, version, known);
        }

        return known;
    }

    /// <summary>Goes with the changes that the document has had since the last time.</summary>
    /// <param name="movesCarets">Whether the carets go with the text. They do not when somebody sets them after an edit.</param>
    private void Follow(bool movesCarets)
    {
        var document = _shownDocument!;
        var version = document.Version;
        if (version == _version)
        {
            return;
        }

        FieldHelper.Clear(ref _caretsAhead);

        // What was read of a file since then comes at the end, and nobody has written it. So a caret at the end, such as in the empty text at the start, stays.
        var isRead = _wasLoading;
        _wasLoading = document.IsLoading;
        if (!document.TryGetChanges(_version, out var changes))
        {
            _version = version;
            KeepPlace();
            Lines.Load(document.Root);
            Colors.Load(document.Root);
            _matches?.Apply(document, default);
            ForgetNotes();
            _folds?.Forget();
            _below?.Clear();
            _completions?.Close();
            _hint?.Close();
            var wasComposing = ForgetComposition();
            DropPastes();
            CaretList.Settle(new TextOfNode(Root));
            OnDocumentChanged(default);
            TellCarets();
            if (wasComposing)
            {
                CancelComposition();
            }

            return;
        }

        _version = version;
        _hint?.Close();
        _completions?.Move(changes);
        KeepPlace();
        MovePlace(changes);
        _below?.ForgetSpaces(changes);
        _below?.Move(changes);
        Lines.Apply(document.Root, changes);
        _below?.ForgetSpaces(changes);
        Colors.Apply(document.Root, changes);
        _matches?.Apply(document, changes);
        if (_notes?.Apply(changes) == true)
        {
            TellNotes();
        }

        _folds?.Move(changes);
        if (isRead)
        {
            _folds?.HurryAfterRead(isWhole: !_wasLoading);
        }
        else
        {
            MoveDrag(changes);
        }

        foreach (var request in CollectionsMarshal.AsSpan(_pastes))
        {
            request.Carets.Apply(changes);
            request.Carets.Settle(new TextOfNode(Root));
        }

        var haveMoved = movesCarets && ((!isRead && CaretList.Apply(changes)) | CaretList.Settle(new TextOfNode(Root)));
        OnDocumentChanged(changes);
        if (haveMoved)
        {
            TellCarets();
        }
        else
        {
            // At the same place in the text, a caret can be in another line, such as after a space before it has become a line break.
            TellLine();
        }

        Surface.Invalidate();
    }

    /// <summary>Puts places that were in another text at the start of a character of this one.</summary>
    private void Clamp(Span<EditorSelection> selections)
    {
        var text = new TextOfNode(Root);
        foreach (ref var selection in selections)
        {
            selection = new EditorSelection(TextCharacters.FindStart(text, selection.Anchor), selection.Caret with { Index = TextCharacters.FindStart(text, selection.Caret.Index) });
        }
    }

    private EditorSelection ToSelection(EditorCaret caret)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)caret.Anchor, (uint)TextLength, nameof(caret));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)caret.Position, (uint)TextLength, nameof(caret));
        var text = new TextOfNode(Root);
        return new EditorSelection(TextCharacters.FindStart(text, caret.Anchor), new TextPosition(TextCharacters.FindStart(text, caret.Position)));
    }

    // ---- Carets

    /// <summary>Sets the carets, as an act of the user.</summary>
    private void SetCarets(ReadOnlySpan<EditorSelection> selections, int main, ReadOnlySpan<double> columns = default, bool reveals = true)
    {
        if (CaretList.Set(selections, main, columns))
        {
            // The next letter is a step of undo of its own.
            _shownDocument!.CloseStep();
            TellCarets();
        }

        BlinkStart = GetTime();
        _reveals |= reveals;
        Surface.Invalidate();
    }

    private void TellCarets()
    {
        _folds?.OpenAtCarets();
        CaretsVersion = CaretList.Version;
        TellLine();
        TellMatchNumber();
        _completions?.Follow();
        OnSelectionChanged();
    }

    private void TellLine()
    {
        var caret = CaretList.Main.Caret.Index;
        var line = Root is { } root ? TextNode.GetLineIndex(root, caret) : 0;
        (Line, Column) = (line + 1, caret - (Root is null ? 0 : TextNode.GetLineStart(Root, line)) + 1);
    }

    /// <summary>Moves all carets.</summary>
    private void Move(CaretMove move, bool extends, bool stopsAtWordEnd)
    {
        if (!HasLook)
        {
            // Nobody has seen the text, so there are no rows.
            return;
        }

        var count = CaretList.Count;
        using var buffer = new PooledBuffer<EditorSelection>(count);
        using var columnBuffer = new PooledBuffer<double>(count);
        var selections = buffer.Span;
        var columns = columnBuffer.Span;
        for (var i = 0; i < count; i++)
        {
            var selection = CaretList.Items[i];
            columns[i] = CaretList.GetColumn(i);
            var target = FindTarget(selection, move, extends, stopsAtWordEnd, ref columns[i]);
            selections[i] = new EditorSelection(extends ? selection.Anchor : target.Index, target);
        }

        var isPage = move is CaretMove.PageUp or CaretMove.PageDown;
        if (isPage)
        {
            // The caret stays at its place in the view.
            ScrollPart.ScrollBy(0, move == CaretMove.PageUp ? -PageHeight : PageHeight, Motion.None);
        }

        SetCarets(selections, CaretList.MainIndex, isPage || move is CaretMove.Up or CaretMove.Down ? columns : default);
    }

    /// <summary>Adds a caret in the row above or below each one. A row that is shorter has it at its end, and the next one at the same place as the first one again.</summary>
    private protected void AddCaretsBeside(bool isDown)
    {
        BeginCommand();
        if (!HasLook)
        {
            return;
        }

        BeginLook();
        var count = CaretList.Count;
        using var buffer = new PooledBuffer<EditorSelection>(count * 2);
        using var columnBuffer = new PooledBuffer<double>(count * 2);
        var selections = buffer.Span;
        var columns = columnBuffer.Span;
        for (var i = 0; i < count; i++)
        {
            var column = CaretList.GetColumn(i);
            var target = FindBelow(CaretList.Items[i].Caret, isDown ? CaretMove.Down : CaretMove.Up, ref column);
            (selections[i], columns[i]) = (CaretList.Items[i], column);
            (selections[count + i], columns[count + i]) = (new EditorSelection(target.Index, target), column);
        }

        // The view goes with the one that is the farthest.
        SetCarets(selections, isDown ? (2 * count) - 1 : count, columns);
    }

    /// <summary>Sets carets without a scroll.</summary>
    internal void SelectQuietly(ReadOnlySpan<EditorCaret> carets, int main)
    {
        BeginCommand();
        using var buffer = new PooledBuffer<EditorSelection>(carets.Length);
        for (var i = 0; i < carets.Length; i++)
        {
            buffer.Span[i] = ToSelection(carets[i]);
        }

        SetCarets(buffer.Span, main, reveals: false);
    }

    /// <summary>Gets the word at a place or just before it, or an empty part.</summary>
    private protected TextRange GetWordAt(int position)
    {
        if (!HasLook)
        {
            return new TextRange(position, position);
        }

        BeginLook();
        for (var place = position; place >= Math.Max(0, position - 1); place--)
        {
            var word = Lines.GetWord(place);
            if (word.Length > 0 && word.Start <= position && TextNode.GetCharacter(Root!, word.Start) is var c && (char.IsLetterOrDigit(c) || c == '_'))
            {
                return word;
            }
        }

        return new TextRange(position, position);
    }

    private TextPosition FindTarget(EditorSelection selection, CaretMove move, bool extends, bool stopsAtWordEnd, ref double column)
    {
        var caret = selection.Caret;
        switch (move)
        {
            case CaretMove.Left or CaretMove.Right when !extends && !selection.IsEmpty:
                // The selection ends at the side to which the arrow points.
                return new TextPosition(move == CaretMove.Left != Lines.GetRow(caret).IsRightToLeft ? selection.Start : selection.End);
            case CaretMove.Left:
                return Lines.GetPositionBeside(caret, toRight: false);
            case CaretMove.Right:
                return Lines.GetPositionBeside(caret, toRight: true);
            case CaretMove.WordLeft or CaretMove.WordRight:
                return new TextPosition(Lines.FindWord(caret.Index, isForward: move == CaretMove.WordRight != Lines.GetRow(caret).IsRightToLeft, stopsAtWordEnd));
            case CaretMove.LineStart:
                return FindLineStart(caret);
            case CaretMove.LineEnd:
                var row = Lines.GetRow(caret);
                return caret.Index == row.ShownEnd ? EditorLines.AtEnd(GetLineOf(caret.Index)) : new TextPosition(row.ShownEnd) { IsAfterPrevious = row.ShownEnd > row.Start };
            case CaretMove.TextStart:
                return new TextPosition(0);
            case CaretMove.TextEnd:
                return new TextPosition(TextLength);
            default:
                return FindBelow(caret, move, ref column);
        }
    }

    /// <summary>Finds the start of a row. In the first one of a line it is the first character that is no space, and from there the start itself.</summary>
    private TextPosition FindLineStart(TextPosition caret)
    {
        var row = Lines.GetRow(caret);
        var line = GetLineOf(caret.Index);
        if (row.Start > line.Start && caret.Index != row.Start)
        {
            return new TextPosition(row.Start);
        }

        var start = line.Start + GetIndentLength(line);
        return new TextPosition(caret.Index == start || start > row.End ? line.Start : start);
    }

    /// <summary>Goes up and down by a row or by a page.</summary>
    private TextPosition FindBelow(TextPosition caret, CaretMove move, ref double column)
    {
        var place = Lines.GetCaret(caret);
        column = double.IsNaN(column) ? place.Left : column;
        double y;
        switch (move)
        {
            case CaretMove.Up:
                y = place.Top - (Lines.RowHeight / 2);
                break;
            case CaretMove.Down:
                // Below the last row of a line can be something else than the next line.
                var line = GetLineOf(caret.Index);
                y = Lines.GetRow(caret).End < line.End || !Lines.TryGetNext(line.Index, out var next) ? place.Bottom + (Lines.RowHeight / 2) : Lines.GetTop(next) + (Lines.RowHeight / 2);
                break;
            default:
                y = Lines.GetCaret(caret).Center.Y + (move == CaretMove.PageUp ? -PageHeight : PageHeight);
                break;
        }

        // Beyond the first and the last row is the end of the text.
        if (y < 0 && place.Top < 1)
        {
            return new TextPosition(0);
        }

        if (y >= Lines.Height && place.Bottom > Lines.Height - 1)
        {
            return new TextPosition(TextLength);
        }

        return Lines.HitTest(new PointF64(column, Math.Clamp(y, 0, Math.Max(0, Lines.Height - 1)))).Position;
    }

    /// <summary>Gets the line of a place.</summary>
    internal DocumentLine GetLineOf(int position) => TextNode.GetLine(Root, Root is null ? 0 : TextNode.GetLineIndex(Root, position));

    /// <summary>Gets how many spaces and tabs a line begins with.</summary>
    internal int GetIndentLength(in DocumentLine line)
    {
        Span<char> part = stackalloc char[64];
        for (var length = 0; ; length += part.Length)
        {
            part = part[..Math.Min(part.Length, line.Length - length)];
            if (part.IsEmpty)
            {
                return length;
            }

            TextNode.CopyTo(Root!, line.Start + length, part);
            if (part.IndexOfAnyExcept(' ', '\t') is >= 0 and var index)
            {
                return length + index;
            }
        }
    }

    // ---- Changes

    /// <summary>Writes a text at each caret, in the place of what is selected.</summary>
    /// <returns>Whether the text has changed.</returns>
    private bool Insert(ReadOnlySpan<char> added, EditKind kind, TimeSpan time)
    {
        var lineBreak = _shownDocument!.Format.LineBreakText;
        using var buffer = new PooledBuffer<char>(checked(added.Length * lineBreak.Length));
        var clean = buffer.Span[..TextCharacters.Clean(added, buffer.Span, lineBreak)];

        clean = clean[..TextCharacters.FindFit(clean, GetRoom(CaretList.SelectedLength, CaretList.Count))];

        // What cannot be written does not delete what is selected.
        if (clean.IsEmpty && !added.IsEmpty)
        {
            return false;
        }

        using var ranges = new PooledBuffer<TextRange>(CaretList.Count);
        for (var i = 0; i < ranges.Length; i++)
        {
            ranges.Span[i] = new TextRange(CaretList.Items[i].Start, CaretList.Items[i].End);
        }

        return Replace(ranges.Span, clean, kind, time);
    }

    /// <summary>Puts the same text into the place of a part for each caret. Each caret goes behind its text.</summary>
    /// <param name="ranges">The parts, in the order of the carets. No two have a character in common.</param>
    /// <param name="added">The text.</param>
    /// <param name="kind">Why, for undo.</param>
    /// <param name="time">When, for undo.</param>
    /// <returns>Whether the text has changed.</returns>
    private bool Replace(ReadOnlySpan<TextRange> ranges, ReadOnlySpan<char> added, EditKind kind, TimeSpan time)
    {
        if (!CanEditNow)
        {
            return false;
        }

        var (document, version) = (_shownDocument!, _version);
        using var buffer = new PooledBuffer<EditorSelection>(ranges.Length);
        document.BeginStep(kind, time, CaretList.Items, ranges, added.Length, CaretList.MainIndex);
        try
        {
            var shift = 0;
            for (var i = 0; i < ranges.Length; i++)
            {
                var (start, length) = (ranges[i].Start + shift, ranges[i].Length);
                document.Replace(start, length, added);
                shift += added.Length - length;
                buffer.Span[i] = new EditorSelection(start + added.Length, new TextPosition(start + added.Length) { IsAfterPrevious = !added.IsEmpty });
            }

            Follow(movesCarets: false);
            if (!added.IsEmpty)
            {
                // A letter can become one character with the sign behind it, and somebody who types goes on behind both.
                var text = new TextOfNode(Root);
                foreach (ref var caret in buffer.Span)
                {
                    var (place, start) = (caret.Caret.Index, TextCharacters.FindStart(text, caret.Caret.Index));
                    caret = start == place ? caret : new EditorSelection(TextCharacters.FindEnd(text, start));
                }
            }

            CaretList.Set(buffer.Span, CaretList.MainIndex);
            CaretList.Settle(new TextOfNode(Root));
        }
        finally
        {
            document.EndStep(CaretList.Items, CaretList.MainIndex);
        }

        EndEdit(isEdited: _version != version);
        return _version != version;
    }

    /// <summary>Deletes what is selected, or what a key means at a caret without a selection.</summary>
    /// <param name="move">Where the caret would go: to the left for Backspace, to the right for Delete. The side is the one of the text, not of the screen.</param>
    /// <param name="time">When it happens.</param>
    private void Delete(CaretMove move, TimeSpan time)
    {
        var hasSelection = CaretList.HasSelection;
        using var ranges = new PooledBuffer<TextRange>(CaretList.Count);
        var last = 0;
        for (var i = 0; i < ranges.Length; i++)
        {
            var item = CaretList.Items[i];
            var caret = item.Caret.Index;
            var target = !item.IsEmpty ? item.Anchor : move switch
            {
                CaretMove.Left => FindBackspace(caret),
                CaretMove.Right => FindDelete(caret),
                CaretMove.WordLeft or CaretMove.WordRight => FindDeletedWord(caret, isForward: move == CaretMove.WordRight),
                CaretMove.LineStart => GetLineOf(caret) is var line && caret > line.Start ? line.Start : FindBackspace(caret),
                _ => GetLineOf(caret) is var line && caret < line.End ? line.End : FindDelete(caret),
            };

            // Two carets in one word delete it once.
            var start = Math.Max(last, Math.Min(caret, target));
            last = Math.Max(start, Math.Max(item.IsEmpty && move == CaretMove.Left ? FindBackspaceEnd(caret) : caret, target));
            ranges.Span[i] = new TextRange(start, last);
        }

        var kind = hasSelection ? EditKind.Other : move switch
        {
            CaretMove.Left => EditKind.Backspace,
            CaretMove.Right => EditKind.Delete,
            _ => EditKind.Other,
        };
        Replace(ranges.Span, default, kind, time);
    }

    /// <summary>Finds what is deleted with a word. Beside a fold it is only the line break: nobody sees the lines in it, so they must not go too.</summary>
    private int FindDeletedWord(int caret, bool isForward)
    {
        var line = GetLineOf(caret);
        if (isForward ? caret == line.End && line.Index + 1 < Lines.Count && Lines.IsHidden(line.Index + 1) : caret == line.Start && line.Index > 0 && Lines.IsHidden(line.Index - 1))
        {
            return isForward ? FindDelete(caret) : FindBackspace(caret);
        }

        return Lines.FindWord(caret, isForward, stopsAtWordEnd: true);
    }

    /// <summary>Finds what Backspace deletes. A line break goes as a whole.</summary>
    private protected virtual int FindBackspace(int caret)
    {
        var text = new TextOfNode(Root);
        return caret == 0 ? 0 : TextCharacters.FindBackspace(text, TextCharacters.FindStart(text, caret - 1), caret);
    }

    /// <summary>Finds the end of what Backspace deletes. Mostly it is the caret.</summary>
    private protected virtual int FindBackspaceEnd(int caret) => caret;

    private int FindDelete(int caret) => TextCharacters.FindEnd(new TextOfNode(Root), caret);

    /// <summary>Deletes text around the main caret, as an input method wants it. It never deletes a half of a character.</summary>
    private void DeleteAround(int before, int after, TimeSpan time)
    {
        var (main, text) = (CaretList.Main, new TextOfNode(Root));
        var start = TextCharacters.FindStart(text, main.Start - Math.Clamp(before, 0, main.Start));
        var end = main.End + Math.Clamp(after, 0, TextLength - main.End);
        if (end > main.End && TextCharacters.FindStart(text, end) is var last && last != end)
        {
            end = TextCharacters.FindEnd(text, last);
        }

        // What is selected stays, and the input method replaces it later.
        CaretList.Set(main);
        Edit([new TextEdit(start, main.Start - start, ""), new TextEdit(main.End, end - main.End, "")]);
    }

    /// <summary>What comes after each key and command that can change the text.</summary>
    private void EndEdit(bool isEdited)
    {
        TellCarets();

        // The carets stand still while somebody types.
        BlinkStart = GetTime();
        Reveal();
        if (isEdited && !_isClearing)
        {
            OnEdited(_isPasted, _isPasted ? _isPastedByProgram : SystemWindow?.PersonActedAt is null);
        }
    }

    /// <summary>Takes what the source of the text has made of the one that somebody has written. It belongs to the same step of undo, and each caret stays.</summary>
    /// <param name="written">The text of the document.</param>
    /// <param name="answer">The one that comes for it.</param>
    private protected void Answer(string written, string answer)
    {
        Sync();
        if (answer == written)
        {
            return;
        }

        var change = new TextAnswer(written, answer);
        using var buffer = new PooledBuffer<EditorSelection>(CaretList.Count);
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer.Span[i] = change.Move(CaretList.Items[i]);
        }

        _shownDocument!.Answer(change.Start, change.Length, change.Text.Span, buffer.Span, CaretList.MainIndex);
        Follow(movesCarets: false);
        CaretList.Set(buffer.Span, CaretList.MainIndex);
        EndEdit(isEdited: false);
    }

    private void Undo(bool isRedo)
    {
        BeginCommand();
        if (!CanEditNow)
        {
            return;
        }

        if (isRedo ? _shownDocument!.TryRedo(out var carets) : _shownDocument!.TryUndo(out carets))
        {
            Follow(movesCarets: carets.IsEmpty);
            if (!carets.IsEmpty)
            {
                // The step can have come from another editor of the document, which has other carets. These are where the change is.
                CaretList.Set(carets.Span, carets.Main);
            }

            EndEdit(isEdited: true);
        }
    }

    // ---- Input methods

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        var wasComposing = HasComposition;
        ReadSource();
        Sync();
        if (wasComposing && !HasComposition)
        {
            // Another text has come, and this belongs to the one in work before it.
            return;
        }

        if (e.Kind == TextInputEventKind.Composition && e.Text.Length > 0 && CanEditNow)
        {
            Compose(e);
            return;
        }

        EndComposition();
        if (!CanEditNow)
        {
            return;
        }

        switch (e.Kind)
        {
            case TextInputEventKind.Delete:
                DeleteAround(e.DeleteBefore, e.DeleteAfter, e.Time);
                break;
            case TextInputEventKind.Commit when e.Text.Length > 0:
                // What an input method has made is one step of undo, and a letter belongs to the word.
                var isTyped = !SystemWindow!.HasComposed && e.Text.Length <= 2;
                if (!isTyped || !OnTyped(e.Text))
                {
                    Insert(e.Text, isTyped ? EditKind.Typing : EditKind.Other, e.Time);
                }

                if (isTyped)
                {
                    OfferCompletions(e.Text);
                }

                break;
        }
    }

    /// <summary>
    /// Called with a character that somebody types, before it is written. Override it to write something else with <see cref="Edit(ReadOnlySpan{TextEdit})"/>, such as a pair of brackets. It is
    /// not called for the text of an input method.
    /// </summary>
    /// <param name="text">The character.</param>
    /// <returns>Whether nothing is left to do. By default <see langword="false"/>, and the character is written at each caret.</returns>
    protected virtual bool OnTyped(string text) => false;

    /// <summary>Shows a text in work at the main caret. The document does not know it.</summary>
    private void Compose(in TextInputEvent e)
    {
        if (!HasComposition && CaretList.HasSelection)
        {
            // It comes in the place of what is selected, which can be many lines.
            _isClearing = true;
            try
            {
                _clearedVersion = Insert(default, EditKind.Other, e.Time) ? _version : -1;
            }
            finally
            {
                _isClearing = false;
            }
        }

        // Both are about the letters before the caret, and it is behind others now.
        _completions?.Close();
        _hint?.Close();

        // Numbers from outside: a wrong one must not fail later, in a frame.
        var (text, parts) = (e.Text, e.Parts);
        foreach (var part in parts)
        {
            if (part.Start < 0 || part.Length < 0 || part.Start > text.Length - part.Length)
            {
                parts = [];
                break;
            }
        }

        ShowComposition(e with { Caret = Math.Min(e.Caret, text.Length), Parts = parts });
    }

    /// <summary>Takes the text in work away. What was selected before it is there again, so its result is one step of undo with what it replaces.</summary>
    private void EndComposition()
    {
        if (!HasComposition)
        {
            return;
        }

        // When somebody else has changed the text meanwhile, what was selected is only a step of undo.
        var isCleared = _clearedVersion >= 0 && _clearedVersion != _version;
        if (_clearedVersion == _version && _shownDocument!.TryTakeBack(out var carets))
        {
            Follow(movesCarets: false);
            CaretList.Set(carets.Span, carets.Main);
        }

        _clearedVersion = -1;
        ShowComposition(default);
        if (isCleared)
        {
            // It does not come back, so the text is another one from now on.
            OnEdited(isPasted: false, SystemWindow?.PersonActedAt is null);
        }
    }

    /// <summary>The app has taken away, too, what a text in work has hidden. So it does not come back.</summary>
    private protected void KeepCleared() => _clearedVersion = -1;

    private bool ForgetComposition()
    {
        var wasComposing = HasComposition;
        FieldHelper.Clear(ref _composition);
        _clearedVersion = -1;
        return wasComposing;
    }

    private void ShowComposition(in TextInputEvent composition)
    {
        _composition = composition;
        Lines.Compose(CaretList.Main.Caret.Index, composition.Text ?? "");
        CaretsVersion = Bind.CaretsVersion.Peek() ^ int.MinValue;
        BlinkStart = GetTime();
        Reveal();
        Surface.Invalidate();
    }

    /// <summary>Gets the text in work of an input method.</summary>
    internal TextInputEvent ComposedText => _composition;

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput()
    {
        if (!CanEdit || !HasLook || SystemWindow is null)
        {
            return null;
        }

        using var untracked = Run.Untracked();
        Sync();
        var (caret, origin, viewer) = (FindMainCaretPlace(), GetTextOrigin(), ScrollPart.GetPositionInWindow());
        var viewport = ScrollPart.Bind.Viewport.Peek();
        var left = viewer.X + viewport.Left + Surface.Bind.Places.Peek().MarginWidth;
        var request = new TextInputRequest
        {
            Area = new RectF64(left, origin.Y + caret.Top, Math.Max(left, viewer.X + viewport.Right), origin.Y + caret.Bottom),
            Caret = Math.Max(0, origin.X + caret.Left - left),
            Kind = TextInputKind.Text,
            IsMultiline = true,
        };
        return (SystemWindow.Application!.Features & PlatformFeatures.TextAroundCaret) != 0 ? AddTextAround(request) : request;
    }

    /// <summary>Gets the place of the main caret without making glyphs. When nobody sees its line, this is where the line begins.</summary>
    private RectF64 FindMainCaretPlace()
        => IsShown(CaretList.Main.Caret) ? GetMainCaretPlace() : RectF64.FromSize(0, Lines.GetTop(Lines.GetLineIndex(CaretList.Main.Caret.Index)), 0, Lines.RowHeight);

    private TextInputRequest AddTextAround(in TextInputRequest request)
    {
        // As much as an input method can use to find the word that is meant. A longer selection is told as its last part.
        const int most = 64;
        const int longest = 1024;
        var (main, text) = (CaretList.Main, new TextOfNode(Root));
        var from = Math.Max(main.Start, main.End - longest);
        var start = TextCharacters.FindStart(text, from - most);
        var length = Math.Max(main.End, TextCharacters.FindStart(text, main.End + most)) - start;
        if (_around.Version != _version || _around.Start != start || _around.Text.Length != length)
        {
            _around = (_version, start, TextNode.GetText(Root, start, length));
        }

        return request with { TextAround = _around.Text, SelectionStart = from - start, SelectionLength = main.End - from };
    }

    private TimeSpan GetTime() => SystemWindow?.Application is { } application ? ApplicationInfo.GetTime(application.TimeProvider) : default;

    private long VerifyEdits(ReadOnlySpan<TextEdit> edits)
    {
        var (last, length) = (0, (long)TextLength);
        foreach (ref readonly var edit in edits)
        {
            TextNode.VerifyRange(Root, edit.Start, edit.Length);
            if (edit.Start < last)
            {
                throw new ArgumentException("The parts are not in the order of the text, or two of them have a character in common.", nameof(edits));
            }

            last = edit.End;
            length += (edit.Text?.Length ?? 0) - edit.Length;
        }

        return length;
    }

    /// <summary>Checks carets for a text that is not there yet.</summary>
    private static void VerifyCarets(ReadOnlySpan<EditorCaret> carets, int main, long length)
    {
        if (carets.IsEmpty)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)main, (uint)carets.Length, nameof(main));
        foreach (ref readonly var caret in carets)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)caret.Anchor, length, nameof(carets));
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)caret.Position, length, nameof(carets));
        }
    }
}
