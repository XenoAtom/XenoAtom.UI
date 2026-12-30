// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace XenoAtom.UI.Text;

/// <summary>A text that knows its words.</summary>
internal interface IWordSource
{
    ReadOnlySpan<char> Text { get; }

    /// <summary>Gets the word at a place, or what is between two words.</summary>
    TextRange GetWord(int index);
}

/// <summary>Where the keys go that move by a word.</summary>
internal static class WordMove
{
    /// <summary>Finds the end of a move by word.</summary>
    /// <param name="words">The text.</param>
    /// <param name="index">Where it begins.</param>
    /// <param name="isForward">Whether it goes to the end of the text.</param>
    /// <param name="stopsAtWordEnd">Whether it stops at the end of a word, and not at the start of the next one as on Windows.</param>
    public static int Find<T>(T words, int index, bool isForward, bool stopsAtWordEnd)
        where T : IWordSource
    {
        var seen = words.Text;
        if (isForward)
        {
            if (!stopsAtWordEnd && index < seen.Length && IsWord(seen, words.GetWord(index), stopsAtWordEnd))
            {
                index = words.GetWord(index).End;
            }

            while (index < seen.Length && !IsWord(seen, words.GetWord(index), stopsAtWordEnd))
            {
                index = words.GetWord(index).End;
            }

            return stopsAtWordEnd && index < seen.Length ? words.GetWord(index).End : index;
        }

        while (index > 0 && !IsWord(seen, words.GetWord(index - 1), stopsAtWordEnd))
        {
            index = words.GetWord(index - 1).Start;
        }

        return index > 0 ? words.GetWord(index - 1).Start : 0;
    }

    /// <summary>Gets whether a move by word stops here. Signs such as a comma are a word on Windows, and are passed over elsewhere.</summary>
    private static bool IsWord(ReadOnlySpan<char> text, TextRange word, bool skipsSigns)
    {
        foreach (var rune in text[word.Start..word.End].EnumerateRunes())
        {
            if (skipsSigns ? Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) == UnicodeCategory.OtherSymbol : !Rune.IsWhiteSpace(rune))
            {
                return true;
            }
        }

        return false;
    }
}
