// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

// Commands for whole lines.
public sealed partial class CodeEditor
{
    /// <summary>Gets the lines of all carets. A line at whose start a selection ends is not among them. Blocks that touch each other are one.</summary>
    private List<(int First, int Last)> GetLineBlocks(bool joins = true)
    {
        var blocks = new List<(int First, int Last)>();
        for (var i = 0; i < CaretCount; i++)
        {
            var caret = GetCaret(i);
            var (first, last) = (Document.GetLineIndex(caret.Start), Document.GetLineIndex(caret.End));
            last -= last > first && caret.End == Document.GetLine(last).Start ? 1 : 0;
            if (blocks is [.., var before] && first <= before.Last + (joins ? 1 : 0))
            {
                blocks[^1] = (before.First, Math.Max(before.Last, last));
            }
            else
            {
                blocks.Add((first, last));
            }
        }

        return blocks;
    }

    /// <summary>Makes the lines of the carets comments. When all of them are, it takes the signs away.</summary>
    private void ToggleComment()
    {
        if (LineComment is not { Length: > 0 } sign)
        {
            return;
        }

        var (edits, blocks) = (new List<TextEdit>(), GetLineBlocks());
        foreach (var block in blocks)
        {
            // An empty line needs no sign, except when there is nothing else.
            var (column, areAll, count) = (int.MaxValue, true, 0);
            for (var index = block.First; index <= block.Last; index++)
            {
                var line = Document.GetLine(index);
                var indent = GetIndentLength(line);
                if (indent < line.Length)
                {
                    count++;
                    column = Math.Min(column, indent);
                    areAll &= HasSign(line.Start + indent, line.End);
                }
            }

            for (var index = block.First; index <= block.Last; index++)
            {
                var line = Document.GetLine(index);
                var indent = GetIndentLength(line);
                if (count > 0 && indent == line.Length)
                {
                    continue;
                }

                var start = line.Start + indent;
                if (count > 0 && areAll)
                {
                    var length = sign.Length + (start + sign.Length < line.End && Document[start + sign.Length] == ' ' ? 1 : 0);
                    edits.Add(new TextEdit(start, length, ""));
                }
                else
                {
                    // All signs stand below each other.
                    edits.Add(new TextEdit(line.Start + (count > 0 ? column : indent), 0, sign + " "));
                }
            }
        }

        Edit(CollectionsMarshal.AsSpan(edits));

        bool HasSign(int start, int end) => end - start >= sign.Length && Document.GetText(start, sign.Length) == sign;
    }

    /// <summary>Moves the lines of the carets over the line above or below them. It is this line that moves, so a large block is as quick as a small one.</summary>
    private void MoveLines(bool isDown)
    {
        var blocks = GetLineBlocks();
        if (isDown ? blocks[^1].Last == Document.LineCount - 1 : blocks[0].First == 0)
        {
            return;
        }

        var edits = new List<TextEdit>();
        var shifts = new List<(int Start, int End, int Shift)>();
        foreach (var (first, last) in blocks)
        {
            var (start, end) = (Document.GetLine(first), Document.GetLine(last));
            var other = Document.GetLine(isDown ? last + 1 : first - 1);
            var (text, lineBreak) = (Document.GetText(other), Document.GetText(isDown ? end.End : other.End, isDown ? end.BreakLength : other.BreakLength));
            if (isDown)
            {
                edits.Add(new TextEdit(start.Start, 0, text + lineBreak));
                edits.Add(new TextEdit(end.End, lineBreak.Length + other.Length, ""));
            }
            else
            {
                edits.Add(new TextEdit(other.Start, other.Length + lineBreak.Length, ""));
                edits.Add(new TextEdit(end.End, 0, lineBreak + text));
            }

            shifts.Add((start.Start, end.End, (isDown ? 1 : -1) * (other.Length + lineBreak.Length)));
        }

        var (carets, block) = (new EditorCaret[CaretCount], 0);
        for (var i = 0; i < carets.Length; i++)
        {
            var caret = GetCaret(i);
            while (block + 1 < shifts.Count && caret.Start > shifts[block].End)
            {
                block++;
            }

            // What is selected beyond the last line stays within the lines.
            var (_, end, shift) = shifts[block];
            carets[i] = new EditorCaret(Math.Min(caret.Anchor, end) + shift, Math.Min(caret.Position, end) + shift);
        }

        Edit(CollectionsMarshal.AsSpan(edits), carets, MainCaretIndex);
    }

    /// <summary>Writes the lines of the carets once more. The carets stay in the lines above, or go with those below.</summary>
    private void CopyLines(bool isDown)
    {
        var (edits, carets, added) = (new List<TextEdit>(), new EditorCaret[CaretCount], 0);
        var next = 0;
        foreach (var (first, last) in GetLineBlocks())
        {
            var (start, end) = (Document.GetLine(first).Start, Document.GetLine(last).End);
            var text = LineBreak + Document.GetText(start, end - start);
            for (; next < carets.Length && GetCaret(next) is var caret && caret.Start <= end; next++)
            {
                var shift = added + (isDown ? text.Length : 0);
                carets[next] = new EditorCaret(Math.Min(caret.Anchor, end) + shift, Math.Min(caret.Position, end) + shift);
            }

            edits.Add(new TextEdit(end, 0, text));
            added += text.Length;
        }

        Edit(CollectionsMarshal.AsSpan(edits), carets, MainCaretIndex);
    }

    private void DeleteLines()
    {
        var edits = new CaretEdits();
        foreach (var (first, last) in GetLineBlocks())
        {
            var (start, end) = (Document.GetLine(first).Start, Document.GetLine(last).EndWithBreak);
            if (last == Document.LineCount - 1 && first > 0)
            {
                // The last line has no line break. So the one above loses its own.
                start = Math.Max(edits.End, Document.GetLine(first - 1).End);
            }

            edits.Replace(start, end - start, "");
            edits.AddCaret(end, end);
        }

        edits.Apply(this);
    }

    /// <summary>Begins an empty line beside the lines of the carets, wherever in them the carets are.</summary>
    private void InsertLines(bool isBelow)
    {
        var edits = new CaretEdits();
        foreach (var (first, last) in GetLineBlocks(joins: false))
        {
            var line = Document.GetLine(isBelow ? last : first);
            var indent = Document.GetText(line.Start, GetIndentLength(line));
            if (isBelow)
            {
                edits.Replace(line.End, 0, LineBreak + indent);
                edits.AddCaret(line.End, line.End);
            }
            else
            {
                edits.Replace(line.Start, 0, indent);
                edits.AddCaret(line.Start, line.Start);
                edits.Replace(line.Start, 0, LineBreak);
            }
        }

        edits.Apply(this);
    }

    /// <summary>Selects the lines of the carets, and once more the ones below them.</summary>
    private void SelectLines()
    {
        var carets = new EditorCaret[CaretCount];
        for (var i = 0; i < carets.Length; i++)
        {
            var caret = GetCaret(i);
            carets[i] = new EditorCaret(Document.GetLine(Document.GetLineIndex(caret.Start)).Start, Document.GetLine(Document.GetLineIndex(caret.End)).EndWithBreak);
        }

        Select(carets, MainCaretIndex);
    }

    private void GoToBracket()
    {
        if (FindPair(MainCaret.Position) is var (first, second))
        {
            // Outside of the pair, on both ways.
            var position = MainCaret.Position;
            SelectRange(position == first || position == first + 1 ? second + 1 : first, position == first || position == first + 1 ? second + 1 : first);
        }
    }
}
