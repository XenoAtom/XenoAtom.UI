// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Editor.Model;

/// <summary>Finds files by some letters of their names, in their order. The better a name fits, the higher it stands.</summary>
public static class FileMatch
{
    // Each kind of match is better than all of the next one.
    private const int WholeName = 6000;
    private const int NameStart = 5000;
    private const int WordInName = 4000;
    private const int LettersOfName = 2000;
    private const int PartOfWay = 1000;
    private const int MostLetters = 64;
    private const int LongestName = 128;

    /// <summary>Finds the best files.</summary>
    /// <param name="files">All files.</param>
    /// <param name="term">The letters. Each word of it has to fit, and one with <c>/</c> looks at the folders too.</param>
    /// <param name="last">The files that were used last, as ways, the newest first. They come before others that fit as well.</param>
    /// <param name="most">How many somebody wants.</param>
    /// <returns>The ways, the best first.</returns>
    public static List<string> Find(IReadOnlyList<WalkedFile> files, string term, IReadOnlyList<string> last, int most)
    {
        var words = term.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var found = new PriorityQueue<string, (int Score, int Order)>();
        for (var i = 0; i < files.Count; i++)
        {
            var way = files[i].Way;
            var score = 0;
            foreach (var word in words)
            {
                var part = GetScore(way, word);
                if (part == 0)
                {
                    score = 0;
                    break;
                }

                score += part;
            }

            if (score == 0)
            {
                continue;
            }

            for (var j = 0; j < last.Count; j++)
            {
                if (last[j] == way)
                {
                    score += 60 - Math.Min(j, 40);
                    break;
                }
            }

            // Among those that are as good the first one stays, so the worst is the one that comes last.
            if (found.Count < most)
            {
                found.Enqueue(way, (score, -i));
            }
            else
            {
                found.EnqueueDequeue(way, (score, -i));
            }
        }

        var best = new List<string>(found.Count);
        while (found.TryDequeue(out var way, out _))
        {
            best.Add(way);
        }

        best.Reverse();
        return best;
    }

    /// <summary>Gets how well a file fits, or 0 when it does not.</summary>
    /// <param name="way">Its way.</param>
    /// <param name="word">The letters, without a space.</param>
    public static int GetScore(ReadOnlySpan<char> way, ReadOnlySpan<char> word)
    {
        word = word[..Math.Min(word.Length, MostLetters)];
        var name = way[(way.LastIndexOf('/') + 1)..];
        var ending = name.LastIndexOf('.');
        var stem = ending > 0 ? name[..ending] : name;

        // A short name says more with the same letters, and a file near the top is meant more often.
        var rest = Math.Max(0, 300 - (3 * Math.Min(name.Length, 60)) - Math.Min(way.Length, 100));
        if (!word.Contains('/'))
        {
            if (name.Equals(word, StringComparison.OrdinalIgnoreCase) || stem.Equals(word, StringComparison.OrdinalIgnoreCase))
            {
                return WholeName + rest;
            }

            var place = name.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            if (place == 0)
            {
                return NameStart + rest;
            }

            if (place > 0)
            {
                for (var at = place; at < name.Length;)
                {
                    if (IsStart(name, at))
                    {
                        return WordInName + rest;
                    }

                    var next = name[(at + 1)..].IndexOf(word, StringComparison.OrdinalIgnoreCase);
                    if (next < 0)
                    {
                        break;
                    }

                    at += next + 1;
                }

            }

            // Letters side by side in the middle of a word say less than the starts of words: `ew` means EditorWindow and not TimeWindow.
            if (ScoreLetters(name, word, default) is > 0 and var letters)
            {
                return LettersOfName + letters + (rest / 4);
            }
        }

        if (way.LastIndexOf(word, StringComparison.OrdinalIgnoreCase) is >= 0 and var found)
        {
            return PartOfWay + (found == 0 || IsStart(way, found) ? 300 : 0) + rest;
        }

        // Letters here and there in a long way fit nearly each file, so somebody has to mean the folders.
        return word.Contains('/') && HasLetters(way, word) ? 1 + rest : 0;
    }

    /// <summary>Finds the letters that make a file fit, for somebody who looks at the list.</summary>
    /// <param name="text">The name or the way.</param>
    /// <param name="word">The letters.</param>
    /// <returns>Their places, or none when it does not fit.</returns>
    public static int[] GetPlaces(string text, ReadOnlySpan<char> word)
    {
        if (word.IsEmpty)
        {
            return [];
        }

        if (text.AsSpan().IndexOf(word, StringComparison.OrdinalIgnoreCase) is >= 0 and var place)
        {
            for (var at = place; at >= 0 && at < text.Length;)
            {
                if (IsStart(text, at))
                {
                    place = at;
                    break;
                }

                at = text.AsSpan(at + 1).IndexOf(word, StringComparison.OrdinalIgnoreCase) is >= 0 and var next ? at + 1 + next : -1;
            }

            return [.. Enumerable.Range(place, word.Length)];
        }

        var places = new int[word.Length];
        return word.Length <= MostLetters && ScoreLetters(text, word, places) > 0 ? places : [];
    }

    private static bool HasLetters(ReadOnlySpan<char> text, ReadOnlySpan<char> word)
    {
        foreach (var letter in word)
        {
            var place = text.IndexOfAny(char.ToLowerInvariant(letter), char.ToUpperInvariant(letter));
            if (place < 0)
            {
                return false;
            }

            text = text[(place + 1)..];
        }

        return true;
    }

    /// <summary>Finds the best way to take the letters in their order: the starts of words count most, and then letters side by side.</summary>
    /// <returns>A number up to 1000 that grows with the quality, or 0 when the letters are not there.</returns>
    private static int ScoreLetters(ReadOnlySpan<char> text, ReadOnlySpan<char> word, Span<int> places)
    {
        if (text.Length > LongestName || word.Length > text.Length || !HasLetters(text, word))
        {
            return 0;
        }

        // For each letter of the word and each place: the best sum when the letter is taken there. From one letter to the next only the last row counts.
        var width = text.Length;
        Span<short> sums = stackalloc short[2 * width];
        var from = places.IsEmpty ? null : new int[word.Length * width];
        for (var i = 0; i < word.Length; i++)
        {
            var row = sums.Slice((i & 1) * width, width);
            var before = sums.Slice(((i + 1) & 1) * width, width);
            var (best, bestPlace) = ((short)-1, -1);
            var letter = char.ToUpperInvariant(word[i]);
            for (var j = 0; j < width; j++)
            {
                if (i > 0 && j > 1 && before[j - 2] > best)
                {
                    (best, bestPlace) = (before[j - 2], j - 2);
                }

                row[j] = -1;
                if (char.ToUpperInvariant(text[j]) != letter)
                {
                    continue;
                }

                var own = IsStart(text, j) ? 8 : 1;
                var beside = i > 0 && j > 0 && before[j - 1] >= 0 ? before[j - 1] + 5 : -1;
                var sum = i == 0 ? 0 : Math.Max(beside, best);
                if (sum >= 0)
                {
                    row[j] = (short)(sum + own);
                    if (from is not null)
                    {
                        from[(i * width) + j] = beside >= best ? j - 1 : bestPlace;
                    }
                }
            }
        }

        var last = sums.Slice(((word.Length - 1) & 1) * width, width);
        var end = 0;
        for (var j = 1; j < width; j++)
        {
            end = last[j] > last[end] ? j : end;
        }

        if (from is not null)
        {
            for (var (i, j) = (word.Length - 1, end); i >= 0; j = from[(i * width) + j], i--)
            {
                places[i] = j;
            }
        }

        // The best has the start of a word for each letter.
        return Math.Max(1, last[end] * 1000 / (8 * word.Length + (5 * (word.Length - 1))));
    }

    /// <summary>Gets whether a word begins at a place: after a sign, with a capital, or with the first digit.</summary>
    private static bool IsStart(ReadOnlySpan<char> text, int place)
    {
        if (place == 0)
        {
            return true;
        }

        var (before, letter) = (text[place - 1], text[place]);
        return char.IsLetterOrDigit(letter) && (!char.IsLetterOrDigit(before) || (char.IsUpper(letter) && (!char.IsUpper(before) || (place + 1 < text.Length && char.IsLower(text[place + 1])))) || (char.IsDigit(letter) && !char.IsDigit(before)));
    }

    /// <summary>Takes the number of a line from the end of what somebody has written, as in <c>win:120</c>.</summary>
    /// <param name="text">The text.</param>
    /// <returns>What is before it, and the line from 1 on, or <see langword="null"/>.</returns>
    public static (string Term, int? Line) Split(string text)
    {
        var place = text.LastIndexOf(':');
        return place < 0 ? (text, null) : (text[..place], int.TryParse(text.AsSpan(place + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var line) && line > 0 ? line : null);
    }
}
