// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Text;

/// <summary>What the source of a text has made of the one that somebody has written, as the smallest difference between the two.</summary>
internal readonly struct TextAnswer
{
    private readonly string _answer;
    private readonly int _length;

    // How many characters are the same at the start, and at the end. In "aa" and "aaa" both are 2.
    private readonly int _same;
    private readonly int _sameAtEnd;

    /// <param name="written">The text that somebody has written.</param>
    /// <param name="answer">What the source has made of it.</param>
    public TextAnswer(string written, string answer)
    {
        (_answer, _length) = (answer, written.Length);
        (_same, _sameAtEnd) = FindSame(written, answer);
        (Start, var end) = FindDifference(written, answer);
        (Length, Text) = (written.Length - Start - end, answer.AsMemory(Start, answer.Length - Start - end));
    }

    /// <summary>Gets where the two begin to differ.</summary>
    public int Start { get; }

    /// <summary>Gets the length of what has gone.</summary>
    public int Length { get; }

    /// <summary>Gets what has come for it.</summary>
    public ReadOnlyMemory<char> Text { get; }

    /// <summary>Finds the part in which two texts differ. It never begins or ends within a pair of surrogates.</summary>
    /// <returns>How many characters are the same before it, and how many after it.</returns>
    public static (int Before, int After) FindDifference(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
        var (before, after) = FindSame(first, second);
        before -= before > 0 && char.IsHighSurrogate(first[before - 1]) ? 1 : 0;
        after = Math.Min(after, Math.Min(first.Length, second.Length) - before);
        after -= after > 0 && char.IsLowSurrogate(first[^after]) ? 1 : 0;
        return (before, after);
    }

    /// <summary>Gets where a caret of the written text is in the answer: after the same text, or else before the same text. With neither it is behind what the source has written.</summary>
    public EditorSelection Move(EditorSelection selection)
        => new(Move(selection.Anchor), selection.Caret with { Index = Move(selection.Caret.Index) });

    private int Move(int place)
    {
        var moved = place <= _same || _length == _answer.Length ? place
            : _length - place <= _sameAtEnd ? _answer.Length - (_length - place)
            : Start + Text.Length;
        return TextCharacters.FindStart(new TextOfString(_answer), moved);
    }

    private static (int Before, int After) FindSame(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
        var after = 0;
        while (after < Math.Min(first.Length, second.Length) && first[^(after + 1)] == second[^(after + 1)])
        {
            after++;
        }

        return (first.CommonPrefixLength(second), after);
    }

    private readonly struct TextOfString(string text) : ICharacterSource
    {
        public int Length => text.Length;

        public void CopyTo(int start, Span<char> destination) => text.AsSpan(start, destination.Length).CopyTo(destination);
    }
}
