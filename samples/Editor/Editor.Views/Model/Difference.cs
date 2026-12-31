// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Editor.Model;

/// <summary>What a line of a <see cref="Difference"/> is.</summary>
public enum DifferenceKind
{
    /// <summary>It is in both texts.</summary>
    Same,

    /// <summary>It is only in the new text.</summary>
    Added,

    /// <summary>It is only in the old text.</summary>
    Removed,

    /// <summary>It is in none of them, and says where the next lines are.</summary>
    Head,
}

/// <summary>A line of a <see cref="Difference"/>.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Old">Its number in the old text, from 1 on, or that of the next line there.</param>
/// <param name="New">Its number in the new text, from 1 on, or that of the next line there.</param>
public readonly record struct DifferenceLine(DifferenceKind Kind, int Old, int New);

/// <summary>What is different between two texts, with some lines around it.</summary>
/// <param name="Text">The lines as they are in the file, without the signs of git.</param>
/// <param name="Lines">What each line of <paramref name="Text"/> is.</param>
public sealed record Difference(string Text, ImmutableArray<DifferenceLine> Lines)
{
    /// <summary>The first letter of a <see cref="DifferenceKind.Head"/>.</summary>
    public const char HeadSign = '…';

    /// <summary>Reads what <c>git diff</c> writes for one file.</summary>
    /// <param name="patch">The text of git.</param>
    public static Difference Read(string patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        var (text, lines) = (new StringBuilder(), ImmutableArray.CreateBuilder<DifferenceLine>());
        var (old, next, oldLeft, newLeft) = (0, 0, 0, 0);
        foreach (var range in patch.AsSpan().Split('\n'))
        {
            var line = patch.AsSpan(range);
            if (oldLeft > 0 || newLeft > 0)
            {
                var kind = line is ['+', ..] ? DifferenceKind.Added : line is ['-', ..] ? DifferenceKind.Removed : DifferenceKind.Same;
                if (line is ['\\', ..])
                {
                    // "No newline at end of file" is about the line before.
                    continue;
                }

                Add(new DifferenceLine(kind, old, next), line.IsEmpty ? line : line[1..]);
                if (kind != DifferenceKind.Added)
                {
                    (old, oldLeft) = (old + 1, oldLeft - 1);
                }

                if (kind != DifferenceKind.Removed)
                {
                    (next, newLeft) = (next + 1, newLeft - 1);
                }
            }
            else if (TryReadHead(line, out var oldStart, out var oldCount, out var newStart, out var newCount, out var around))
            {
                (old, next, oldLeft, newLeft) = (oldStart, newStart, oldCount, newCount);
                Add(new DifferenceLine(DifferenceKind.Head, old, next), around.IsEmpty ? $"{HeadSign}" : $"{HeadSign} {around}");
            }
        }

        return new Difference(text.ToString(), lines.ToImmutable());

        void Add(DifferenceLine line, ReadOnlySpan<char> content)
        {
            if (lines.Count > 0)
            {
                text.Append('\n');
            }

            // The end of a line on Windows is no part of it. Another one would make a line of its own that git does not count.
            var start = text.Length;
            text.Append(content is [.., '\r'] ? content[..^1] : content).Replace('\r', '␍', start, text.Length - start);
            lines.Add(line);
        }
    }

    /// <summary>Finds a line of the new text, or the next one after it that is there.</summary>
    /// <param name="number">Its number.</param>
    /// <returns>The number of the line in <see cref="Text"/>, from 1 on, or <see langword="null"/>.</returns>
    public int? FindNew(int number)
    {
        for (var i = 0; i < Lines.Length; i++)
        {
            if (Lines[i] is { Kind: DifferenceKind.Same or DifferenceKind.Added } line && line.New >= number)
            {
                return i + 1;
            }
        }

        return null;
    }

    // @@ -17,7 +18,7 @@ public sealed class TideTable
    private static bool TryReadHead(ReadOnlySpan<char> line, out int oldStart, out int oldCount, out int newStart, out int newCount, out ReadOnlySpan<char> around)
    {
        (oldStart, oldCount, newStart, newCount) = (0, 0, 0, 0);
        around = default;
        if (!line.StartsWith("@@ -") || line[4..].IndexOf(" @@") is not (>= 0 and var end))
        {
            return false;
        }

        var places = line.Slice(4, end);
        around = line[(4 + end + 3)..].Trim();
        return places.IndexOf(" +") is >= 0 and var middle && TryReadPlace(places[..middle], out oldStart, out oldCount) && TryReadPlace(places[(middle + 2)..], out newStart, out newCount);
    }

    private static bool TryReadPlace(ReadOnlySpan<char> place, out int start, out int count)
    {
        count = 1;
        var comma = place.IndexOf(',');
        return int.TryParse(comma < 0 ? place : place[..comma], NumberStyles.None, CultureInfo.InvariantCulture, out start)
            && (comma < 0 || int.TryParse(place[(comma + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out count));
    }
}
