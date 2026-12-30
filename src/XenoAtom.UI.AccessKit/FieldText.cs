// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit;

/// <summary>
/// The text of a field as AccessKit wants it: in lines, and in parts of a line, with the characters and the words in them. It never changes, so any thread can ask
/// it for a place.
/// </summary>
internal sealed class FieldText
{
    private FieldText(ulong field, List<TextRun> runs) => (Field, Runs) = (field, runs);

    /// <summary>Gets the node of the field.</summary>
    public ulong Field { get; }

    /// <summary>Gets the parts. There is at least one.</summary>
    public List<TextRun> Runs { get; }

    /// <summary>Divides a text.</summary>
    /// <param name="field">The node of the field.</param>
    /// <param name="text">The text.</param>
    /// <param name="isSecret">Whether the text has only a dot for each character. Then nobody hears where a word ends.</param>
    public static FieldText Create(ulong field, string text, bool isSecret)
    {
        var runs = new List<TextRun>();
        var boundaries = ArrayPool<TextBoundaries>.Shared.Rent(text.Length + 1);
        var starts = new List<int>();
        var lengths = new List<byte>();
        var words = new List<byte>();
        try
        {
            var kinds = isSecret ? TextBoundaries.Character : TextBoundaries.Character | TextBoundaries.Word;
            TextAnalysis.GetBoundaries(text, kinds, boundaries.AsSpan(0, text.Length + 1));
            var (start, index, continuesLine) = (0, 0, false);
            while (index < text.Length && runs.Count < AccessId.MaxRuns)
            {
                var end = FindEnd(text, boundaries, index);
                if (isSecret ? index == 0 : (boundaries[index] & TextBoundaries.Word) != 0 && !char.IsWhiteSpace(text[index]))
                {
                    words.Add((byte)starts.Count);
                }

                starts.Add(index - start);
                lengths.Add((byte)Encoding.UTF8.GetByteCount(text.AsSpan(index, end - index)));
                index = end;
                var endsLine = text[index - 1] is '\n' or '\r' or '\v' or '\f' or '\u0085' or '\u2028' or '\u2029';
                if (endsLine || starts.Count == byte.MaxValue)
                {
                    Add();
                    (start, continuesLine) = (index, !endsLine);
                }
            }

            // A line can be empty, also the last one after the end of another one.
            if (runs.Count < AccessId.MaxRuns && (starts.Count > 0 || !continuesLine))
            {
                Add();
            }

            return new FieldText(field, runs);

            void Add()
            {
                runs.Add(new TextRun(text[start..index], start, [.. starts], [.. lengths], [.. words], continuesLine));
                starts.Clear();
                lengths.Clear();
                words.Clear();
            }
        }
        finally
        {
            ArrayPool<TextBoundaries>.Shared.Return(boundaries);
        }
    }

    /// <summary>Gets the place of an index of the text.</summary>
    public accesskit_text_position Find(int index)
    {
        var number = Runs.Count - 1;
        while (number > 0 && Runs[number].Start > index)
        {
            number--;
        }

        var run = Runs[number];
        var character = 0;
        while (character < run.Starts.Length && run.Start + run.Starts[character] < index)
        {
            character++;
        }

        // The end of a line belongs to the line. Behind it is the next one.
        return new accesskit_text_position { node = AccessId.GetRun(Field, number), character_index = (nuint)character };
    }

    /// <summary>Gets the index of a place that a reader has named, or <see langword="null"/> when it is in another field.</summary>
    public int? Find(in accesskit_text_position position)
    {
        var number = AccessId.GetRun(position.node);
        if (number < 0 || number >= Runs.Count || AccessId.GetRun(Field, number) != position.node)
        {
            return null;
        }

        var run = Runs[number];
        return run.Start + (position.character_index < (nuint)run.Starts.Length ? run.Starts[(int)position.character_index] : run.Text.Length);
    }

    public accesskit_text_selection Find(SemanticSelection selection)
    {
        var (start, end) = (Find(selection.Start), Find(selection.Start + selection.Length));
        return new accesskit_text_selection { anchor = selection.IsBackward ? end : start, focus = selection.IsBackward ? start : end };
    }

    public SemanticSelection? Find(in accesskit_text_selection selection)
        => Find(selection.anchor) is { } anchor && Find(selection.focus) is { } focus
            ? new SemanticSelection(Math.Min(anchor, focus), Math.Abs(focus - anchor)) { IsBackward = focus < anchor }
            : null;

    /// <summary>Finds the end of a character. One with more signs than AccessKit can count comes in pieces.</summary>
    private static int FindEnd(string text, TextBoundaries[] boundaries, int start)
    {
        var end = start;
        var bytes = 0;
        do
        {
            Rune.DecodeFromUtf16(text.AsSpan(end), out var rune, out var length);
            if (bytes + rune.Utf8SequenceLength > byte.MaxValue)
            {
                break;
            }

            bytes += rune.Utf8SequenceLength;
            end += length;
        }
        while (end < text.Length && (boundaries[end] & TextBoundaries.Character) == 0);
        return end;
    }
}
