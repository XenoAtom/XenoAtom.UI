// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Testing;

/// <summary>Compares the text of a tree with the one in a test. A line with only <c>…</c> stands for any number of lines, also for none.</summary>
internal static class TreeText
{
    private const string AnyLines = "…";

    /// <summary>Compares two texts line by line.</summary>
    /// <param name="expected">The text in the test. The end of a line and spaces before it do not count.</param>
    /// <param name="actual">The tree.</param>
    /// <returns>What differs, or <see langword="null"/>.</returns>
    public static string? Compare(string expected, string actual)
    {
        var (wanted, lines) = (Split(expected), Split(actual));
        var next = 0;
        for (var start = 0; start <= wanted.Length;)
        {
            var end = start;
            while (end < wanted.Length && wanted[end].Trim() != AnyLines)
            {
                end++;
            }

            // Lines between two gaps can be anywhere after the last ones, those at the start and at the end cannot.
            var part = wanted.AsSpan(start, end - start);
            var (first, last) = (next, lines.Length - part.Length);
            if (start == 0)
            {
                last = Math.Min(last, 0);
            }

            if (end == wanted.Length)
            {
                first = Math.Max(first, lines.Length - part.Length);
            }

            var (found, bestStart, bestCount) = (-1, -1, -1);
            for (var i = first; i <= last && found < 0; i++)
            {
                var count = lines.AsSpan(i).CommonPrefixLength(part);
                if (count == part.Length)
                {
                    found = i;
                }
                else if (count > bestCount)
                {
                    (bestStart, bestCount) = (i, count);
                }
            }

            if (found < 0)
            {
                if (bestCount < 0)
                {
                    // The tree has too few or too many lines.
                    bestStart = Math.Min(next, lines.Length);
                    bestCount = lines.AsSpan(bestStart).CommonPrefixLength(part);
                }

                var isAnywhere = start > 0 && end < wanted.Length && bestCount == 0;
                return Explain(wanted, start + bestCount, end, lines, isAnywhere ? -1 : bestStart + bestCount);
            }

            next = found + part.Length;
            start = end + 1;
        }

        return null;
    }

    private static string Explain(string[] wanted, int line, int end, string[] lines, int actualLine)
    {
        var expected = line < end ? wanted[line] : "no more lines";
        var actual = actualLine < 0 ? "no such line" : actualLine < lines.Length ? lines[actualLine] : "no more lines";
        return string.Create(CultureInfo.InvariantCulture, $"Line {line + 1} of the text differs.\n  expected: {expected}\n  is there: {actual}");
    }

    private static string[] Split(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = lines[i].TrimEnd(' ');
        }

        return lines;
    }
}
