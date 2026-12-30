// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A place in a log: a line, and the number of characters before the place in its text. It is -1 before the time and the source.</summary>
internal readonly record struct LogPlace(long Number, int Column) : IComparable<LogPlace>
{
    /// <summary>The column before everything that a line shows.</summary>
    public const int Head = -1;

    public int CompareTo(LogPlace other) => Number != other.Number ? Number.CompareTo(other.Number) : Column.CompareTo(other.Column);
}

/// <summary>What is selected in a log, from where somebody has begun to where they are.</summary>
internal readonly record struct LogSelection(LogPlace Anchor, LogPlace Active)
{
    public bool IsEmpty => Anchor == Active;

    public LogPlace Start => Anchor.CompareTo(Active) <= 0 ? Anchor : Active;

    public LogPlace End => Anchor.CompareTo(Active) <= 0 ? Active : Anchor;

    /// <summary>Gets what is selected of one line.</summary>
    /// <param name="number">The number of the line.</param>
    public LogLineSelection GetPart(long number)
    {
        var (start, end) = (Start, End);
        if (number < start.Number || number > end.Number)
        {
            return default;
        }

        var (from, to) = (number == start.Number ? start.Column : LogPlace.Head, number == end.Number ? end.Column : int.MaxValue);
        return from < to ? new LogLineSelection(from == LogPlace.Head, Math.Max(from, 0), to) : default;
    }
}

/// <summary>What is selected of one line.</summary>
/// <param name="HasHead">Whether the time and the source are selected.</param>
/// <param name="Start">The first character of the text.</param>
/// <param name="End">The place behind the last one. It is beyond the text when the selection goes on in the next line.</param>
internal readonly record struct LogLineSelection(bool HasHead, int Start, int End)
{
    public bool IsEmpty => !HasHead && Start >= End;
}
