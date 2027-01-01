// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

// What happens around the letters that somebody writes: indents, brackets and quotes.
public sealed partial class CodeEditor
{
    // How far a bracket looks for its partner.
    private const int MostBracketLines = 2000;

    // The brackets and quotes that came by themselves, in the order of the text. Who writes one of them only goes over it.
    private readonly List<int> _closers = [];

    private string LineBreak => Document.Format.LineBreakText;

    private int IndentSize => Math.Clamp(TabSize, 1, 32);

    private string Indent => IndentsWithTabs ? "\t" : new string(' ', IndentSize);

    // ---- Tab

    /// <inheritdoc/>
    protected override bool OnTab(bool isBack)
    {
        if (!AcceptsTab || !CanEdit)
        {
            return false;
        }

        if (isBack)
        {
            IndentLines(isBack: true);
            return true;
        }

        for (var i = 0; i < CaretCount; i++)
        {
            var caret = GetCaret(i);
            if (Document.GetLineIndex(caret.Start) != Document.GetLineIndex(caret.End))
            {
                IndentLines(isBack: false);
                return true;
            }
        }

        // Spaces up to the next stop.
        var edits = new CaretEdits();
        for (var i = 0; i < CaretCount; i++)
        {
            var caret = GetCaret(i);
            var text = IndentsWithTabs ? "\t" : new string(' ', IndentSize - (GetWidth(Document.GetLine(Document.GetLineIndex(caret.Start)).Start, caret.Start) % IndentSize));
            edits.Replace(caret.Start, caret.Length, text);
            edits.AddCaret(caret.End, caret.End);
        }

        edits.Apply(this);
        return true;
    }

    /// <summary>Puts an indent before the lines of all carets, or takes one away.</summary>
    private void IndentLines(bool isBack)
    {
        var edits = new List<TextEdit>();
        foreach (var (first, last) in GetLineBlocks())
        {
            for (var index = first; index <= last; index++)
            {
                var line = Document.GetLine(index);
                if (!isBack)
                {
                    if (line.Length > 0)
                    {
                        edits.Add(new TextEdit(line.Start, 0, Indent));
                    }

                    continue;
                }

                var length = 0;
                while (length < Math.Min(line.Length, IndentSize) && Document[line.Start + length] == ' ')
                {
                    length++;
                }

                length += length < line.Length && length < IndentSize && Document[line.Start + length] == '\t' ? 1 : 0;
                if (length > 0)
                {
                    edits.Add(new TextEdit(line.Start, length, ""));
                }
            }
        }

        Edit(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(edits));
    }

    /// <summary>Gets how wide the start of a line is, in characters.</summary>
    private int GetWidth(int lineStart, int end)
    {
        const int longest = 4096;
        var length = end - lineStart;
        if (length > longest)
        {
            return length;
        }

        Span<char> text = stackalloc char[longest];
        text = text[..length];
        Document.CopyTo(lineStart, text);
        var width = 0;
        for (var i = 0; i < length; i += TextCharacters.GetLength(text[i..]))
        {
            width += text[i] == '\t' ? IndentSize - (width % IndentSize) : 1;
        }

        return width;
    }

    // ---- Enter

    /// <inheritdoc/>
    protected override void OnEnter()
    {
        var edits = new CaretEdits();
        for (var i = 0; i < CaretCount; i++)
        {
            var caret = GetCaret(i);
            var line = Document.GetLine(Document.GetLineIndex(caret.Start));
            var lineEnd = Document.GetLine(Document.GetLineIndex(caret.End)).End;
            var indentLength = Math.Min(GetIndentLength(line), caret.Start - line.Start);
            var indent = Document.GetText(line.Start, indentLength);
            var (start, end) = (caret.Start, caret.End);
            lineEnd = i + 1 < CaretCount ? Math.Min(lineEnd, GetCaret(i + 1).Start) : lineEnd;
            while (start > Math.Max(edits.End, line.Start + indentLength) && Document[start - 1] is ' ' or '\t')
            {
                start--;
            }

            var isInIndent = caret.IsEmpty && caret.Start < line.Start + GetIndentLength(line);
            while (!isInIndent && end < lineEnd && Document[end] is ' ' or '\t')
            {
                end++;
            }

            if (start == line.Start + indentLength)
            {
                // Nothing is before the caret, so the indent goes with it, and the line above stays empty.
                edits.Replace(Math.Max(line.Start, edits.End), start - Math.Max(line.Start, edits.End), "");
                edits.Replace(start, end - start, LineBreak + indent);
                edits.AddCaret(end, end);
                continue;
            }

            var kind = Brackets.IndexOf(Document[start - 1]);
            if (kind < 0 || kind % 2 == 1)
            {
                // A space before the caret stays, because somebody has written it.
                edits.Replace(caret.Start, end - caret.Start, LineBreak + indent);
                edits.AddCaret(end, end);
                continue;
            }

            edits.Replace(start, end - start, LineBreak + indent + Indent);
            edits.AddCaret(end, end);
            if (kind + 1 < Brackets.Length && end < lineEnd && Document[end] == Brackets[kind + 1])
            {
                edits.Replace(end, 0, LineBreak + indent);
            }
        }

        edits.Apply(this);
    }

    /// <inheritdoc/>
    private protected override int FindBackspace(int caret)
    {
        var line = GetLineOf(caret);
        var before = caret - line.Start;
        if (before > 0 && !IndentsWithTabs && before <= GetIndentLength(line) && Document[caret - 1] == ' ')
        {
            // In the indent it goes back to the last stop.
            var target = (GetWidth(line.Start, caret) - 1) / IndentSize * IndentSize;
            var start = caret - 1;
            while (start > line.Start && Document[start - 1] == ' ' && GetWidth(line.Start, start) > target)
            {
                start--;
            }

            return start;
        }

        return base.FindBackspace(caret);
    }

    /// <inheritdoc/>
    private protected override int FindBackspaceEnd(int caret)
    {
        // The second one of a pair goes with the first one, as long as nothing is between them.
        return caret > 0 && _closers.Contains(caret) && GetPartner(Document[caret - 1], isFirst: true) == Document[caret] ? caret + 1 : caret;
    }

    // ---- Brackets and quotes

    /// <inheritdoc/>
    protected override bool OnTyped(string text)
    {
        if (text.Length != 1)
        {
            return false;
        }

        var c = text[0];
        var kind = Brackets.IndexOf(c);
        var isQuote = Quotes.Contains(c);
        if (kind < 0 && !isQuote)
        {
            return false;
        }

        var isSpecial = false;
        var edits = new CaretEdits();
        var closers = new List<int>();
        for (var i = 0; i < CaretCount; i++)
        {
            var caret = GetCaret(i);
            if (caret.IsEmpty && _closers.Contains(caret.Position) && Document[caret.Position] == c)
            {
                edits.AddCaret(caret.Position + 1, caret.Position + 1);
                isSpecial = true;
            }
            else if ((isQuote || kind % 2 == 0) && GetPartner(c, isFirst: true) is var partner and not '\0' && (!caret.IsEmpty || IsPairAt(caret.Position, isQuote ? c : '\0')))
            {
                // Around what is selected, or with the caret between the two.
                edits.Replace(caret.Start, 0, text);
                edits.AddCaret(caret.Anchor, caret.Position);
                edits.Replace(caret.End, 0, partner.ToString());
                if (caret.IsEmpty)
                {
                    closers.Add(i);
                }

                isSpecial = true;
            }
            else
            {
                if (!isQuote && kind % 2 == 1 && caret.IsEmpty && FindIndentOfPartner(caret.Position, Brackets[kind - 1], c) is { } indent)
                {
                    // It is the first sign in its line, and goes below the start of the line with its partner.
                    var line = GetLineOf(caret.Position);
                    if (line.Start >= edits.End && Document.GetText(line.Start, caret.Position - line.Start) != indent)
                    {
                        edits.Replace(line.Start, caret.Position - line.Start, indent);
                        isSpecial = true;
                    }
                }

                edits.Replace(Math.Max(caret.Start, edits.End), caret.End - Math.Max(caret.Start, edits.End), text);
                edits.AddCaret(caret.End, caret.End);
            }
        }

        if (!isSpecial || !CanEdit)
        {
            return false;
        }

        edits.Apply(this);
        foreach (var index in closers)
        {
            if (index < CaretCount)
            {
                AddCloser(GetCaret(index).Position);
            }
        }

        return true;
    }

    /// <summary>Gets the other one of a pair, or <c>\0</c>.</summary>
    private char GetPartner(char c, bool isFirst)
    {
        var kind = Brackets.IndexOf(c);
        if (kind >= 0)
        {
            var partner = kind ^ 1;
            return partner < Brackets.Length && kind % 2 == (isFirst ? 0 : 1) ? Brackets[partner] : '\0';
        }

        return Quotes.Contains(c) ? c : '\0';
    }

    /// <summary>Gets whether a second one helps here: nothing comes behind the caret that would be in it then. A quote after a letter is an apostrophe or the end of a text.</summary>
    private bool IsPairAt(int position, char quote)
    {
        var next = position < Document.Length ? Document[position] : '\n';
        if (!char.IsWhiteSpace(next) && next is not (';' or ',' or '.' or ':') && !IsSecond(next))
        {
            return false;
        }

        var last = position > 0 ? Document[position - 1] : '\n';
        return quote == '\0' || (last != quote && last != '\\' && !char.IsLetterOrDigit(last) && last != '_');

        bool IsSecond(char c) => Brackets.IndexOf(c) is var kind && kind >= 0 && kind % 2 == 1;
    }

    /// <summary>Gets the indent of the line with the first one of a pair, when only spaces are before the second one.</summary>
    private string? FindIndentOfPartner(int position, char first, char second)
    {
        var line = GetLineOf(position);
        if (position - line.Start > GetIndentLength(line) || FindBracket(position, first, second, isForward: false) is not { } found)
        {
            return null;
        }

        var start = GetLineOf(found);
        return start.Index == line.Index ? null : Document.GetText(start.Start, GetIndentLength(start));
    }

    private void AddCloser(int position)
    {
        var index = _closers.BinarySearch(position);
        if (index < 0)
        {
            _closers.Insert(~index, position);
        }
    }

    private void MoveClosers(ReadOnlySpan<TextChange> changes)
    {
        if (changes.IsEmpty)
        {
            _closers.Clear();
            return;
        }

        foreach (ref readonly var change in changes)
        {
            for (var i = _closers.Count - 1; i >= 0; i--)
            {
                var position = _closers[i];
                if (position >= change.Start && position < change.Start + change.OldLength)
                {
                    _closers.RemoveAt(i);
                }
                else
                {
                    _closers[i] = change.Move(position, staysBefore: false);
                }
            }
        }
    }

    /// <summary>Who has left the line, or has gone behind the sign, writes the next one on purpose.</summary>
    private void ForgetClosers()
    {
        for (var i = _closers.Count - 1; i >= 0; i--)
        {
            var isNear = false;
            for (var index = FindCaret(GetLineOf(_closers[i]).Start); index < CaretCount && CaretList.Items[index].Start <= _closers[i]; index++)
            {
                isNear = true;
            }

            if (!isNear)
            {
                _closers.RemoveAt(i);
            }
        }
    }

    /// <summary>Finds the partner of a bracket.</summary>
    /// <param name="position">Where the search begins: behind the first one, or before the second one.</param>
    /// <param name="first">The first one of the pair.</param>
    /// <param name="second">The second one.</param>
    /// <param name="isForward">Whether the second one is wanted.</param>
    /// <returns>Its place, or <see langword="null"/>. It does not look very far, because this happens with each move of the caret.</returns>
    private int? FindBracket(int position, char first, char second, bool isForward)
    {
        var (open, index) = (1, GetLineOf(position).Index);
        var end = isForward ? Math.Min(Document.LineCount, index + MostBracketLines) : Math.Max(-1, index - MostBracketLines);
        for (; index != end; index += isForward ? 1 : -1)
        {
            var line = Document.GetLine(index);
            if (line.Length > EditorColors.LongestLine)
            {
                return null;
            }

            using var buffer = new Helpers.PooledBuffer<char>(line.Length);
            var text = buffer.Span;
            Document.CopyTo(line.Start, text);
            if (text.IndexOfAny(first, second) < 0)
            {
                continue;
            }

            // Brackets in texts and comments belong to nobody.
            if (!Colors.TryGetSpans(index, out var colors))
            {
                return null;
            }

            var (from, to) = isForward ? (Math.Max(0, position - line.Start), line.Length) : (0, Math.Min(line.Length, position - line.Start));
            for (var i = isForward ? from : to - 1; isForward ? i < to : i >= from; i += isForward ? 1 : -1)
            {
                if ((text[i] != first && text[i] != second) || IsQuiet(colors, i))
                {
                    continue;
                }

                open += text[i] == (isForward ? first : second) ? 1 : -1;
                if (open == 0)
                {
                    return line.Start + i;
                }
            }
        }

        return null;
    }

    /// <summary>Gets whether a place in a line is in a text or in a comment.</summary>
    private static bool IsQuiet(ReadOnlySpan<TextColorSpan> colors, int index)
    {
        foreach (ref readonly var span in colors)
        {
            if (index < span.End)
            {
                return index >= span.Start && span.Kind is TextColorKind.String or TextColorKind.Comment;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    internal override (int First, int Second)? FindMarkedPair() => CaretCount == 1 && CaretList.Main.IsEmpty && IsEffectivelyEnabled ? FindPair(CaretList.Main.Start) : null;

    /// <summary>Finds the pair of brackets that a caret touches. The one before the caret comes first.</summary>
    internal (int First, int Second)? FindPair(int position)
    {
        for (var place = position - 1; place <= position; place++)
        {
            if (place < 0 || place >= Document.Length || Brackets.IndexOf(Document[place]) is not (>= 0 and var kind) || (kind | 1) >= Brackets.Length)
            {
                continue;
            }

            var line = GetLineOf(place);
            if (!Colors.TryGetSpans(line.Index, out var colors) || IsQuiet(colors, place - line.Start))
            {
                continue;
            }

            var isFirst = kind % 2 == 0;
            if (FindBracket(isFirst ? place + 1 : place, Brackets[kind & ~1], Brackets[kind | 1], isFirst) is { } partner)
            {
                return isFirst ? (place, partner) : (partner, place);
            }
        }

        return null;
    }
}
