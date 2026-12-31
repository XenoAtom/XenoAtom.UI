// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>A text of which only the part around a place is read.</summary>
internal interface ICharacterSource
{
    int Length { get; }

    void CopyTo(int start, Span<char> destination);
}

/// <summary>Where the characters of a text begin and end, as a person sees them. An emoji of a family is one, and so is a letter with its accents.</summary>
internal static class TextCharacters
{
    /// <summary>Gets the length of the first character of a text.</summary>
    public static int GetLength(ReadOnlySpan<char> characters)
    {
        if (IsSingle(characters))
        {
            return Math.Min(characters.Length, 1);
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

    /// <summary>Gets whether the first character is one of .NET, which nearly all are. Two letters of Latin are two characters.</summary>
    public static bool IsSingle(ReadOnlySpan<char> characters) => characters.Length < 2 || (characters[0] is >= ' ' and < '\u0300' && characters[1] < '\u0300');

    /// <summary>
    /// Gets the start of the character in which a place is, or the place itself between two characters. A place beyond the end is the end, so this also finds the
    /// place in a text that has changed.
    /// </summary>
    public static int FindStart<T>(T text, int index)
        where T : ICharacterSource
    {
        if (index <= 0 || index >= text.Length)
        {
            return Math.Clamp(index, 0, text.Length);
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

        // Letters and signs of Latin, and the characters of Chinese and Japanese, begin after nearly everything. A space does so in all scripts, except behind the few signs that
        // belong to what follows, such as the one of a number in Arabic. The rest needs the analysis.
        static bool IsSureStart(char before, char c)
            => (c is (>= ' ' and < '\u0300') or (>= '\u3041' and <= '\u3096') or (>= '\u30A1' and <= '\u30FA') or (>= '\u4E00' and <= '\u9FFF')
                    && before is < '\u0600' or (>= '\u3000' and <= '\u9FFF'))
                || (c == ' ' && !char.IsSurrogate(before)
                    && before is not ((>= '\u0600' and <= '\u0605') or '\u06DD' or '\u070F' or '\u0890' or '\u0891' or '\u08E2' or '\u0D4E'));
    }

    /// <summary>Gets the end of the character that begins at a place.</summary>
    public static int FindEnd<T>(T text, int index)
        where T : ICharacterSource
    {
        var length = text.Length - index;
        if (length <= 0)
        {
            return text.Length;
        }

        for (var look = 256;; look *= 4)
        {
            using var buffer = new PooledBuffer<char>(Math.Min(length, look));
            text.CopyTo(index, buffer.Span[..Math.Min(length, look)]);
            var after = length <= look ? buffer.Span[..length] : GetStart(buffer.Span, look - 1);
            if (GetLength(after) is var end && (end < after.Length || after.Length == length))
            {
                return index + end;
            }
        }
    }

    /// <summary>
    /// Finds what Backspace deletes: a whole character, but only its last sign in a script in which somebody types one after the other, such as a vowel in Hindi,
    /// Thai or Arabic. Letters of Latin, Greek and Cyrillic, and an emoji go with all that belongs to them.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The start of the character before the caret.</param>
    /// <param name="caret">The caret.</param>
    public static int FindBackspace<T>(T text, int start, int caret)
        where T : ICharacterSource
    {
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

        // It can be a part of a secret.
        SecretText.Wipe(character);
        return isSign ? caret - length : start;
    }

    /// <summary>Leaves out what no keyboard writes.</summary>
    /// <param name="added">What somebody writes or pastes.</param>
    /// <param name="destination">Gets the text. It has room for as many characters as there are, or for twice as many when <paramref name="lineBreak"/> has two.</param>
    /// <param name="lineBreak">What a line break becomes. A space is for a text in one line, in which a tab is a space, too.</param>
    /// <returns>The length.</returns>
    public static int Clean(ReadOnlySpan<char> added, Span<char> destination, ReadOnlySpan<char> lineBreak)
    {
        var length = 0;
        for (var i = 0; i < added.Length; i++)
        {
            var c = added[i];
            switch (c)
            {
                case '\r' or '\n' or '\u2028' or '\u2029':
                    i += c == '\r' && i + 1 < added.Length && added[i + 1] == '\n' ? 1 : 0;
                    lineBreak.CopyTo(destination[length..]);
                    length += lineBreak.Length;
                    break;
                case '\t':
                    destination[length++] = lineBreak is " " ? ' ' : '\t';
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

    /// <summary>Gets how much of a text has room, without a part of a character.</summary>
    /// <param name="text">The text.</param>
    /// <param name="room">The number of characters of .NET that have room.</param>
    /// <returns>The length.</returns>
    public static int FindFit(ReadOnlySpan<char> text, int room)
    {
        if (text.Length <= room)
        {
            return text.Length;
        }

        var end = 0;
        while (end < text.Length && GetLength(text[end..]) is var next && end + next <= room)
        {
            end += next;
        }

        return end;
    }

    /// <summary>Gets the first characters of a text, without a half of a pair at the end: its half would look like a character of its own.</summary>
    private static ReadOnlySpan<char> GetStart(ReadOnlySpan<char> characters, int most)
        => characters.Length <= most ? characters : characters[..(char.IsHighSurrogate(characters[most - 1]) ? most - 1 : most)];
}
