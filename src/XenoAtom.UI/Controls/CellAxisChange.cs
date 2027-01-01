// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace XenoAtom.UI.Controls;

/// <summary>What has happened to the lines of a <see cref="CellAxis"/>.</summary>
internal enum CellAxisChangeKind
{
    /// <summary>Lines have another size, or are hidden or shown.</summary>
    Size,

    /// <summary>Lines have come.</summary>
    Insert,

    /// <summary>Lines have gone.</summary>
    Remove,

    /// <summary>Lines are at another place.</summary>
    Move,
}

/// <summary>A change of a <see cref="CellAxis"/>. What counts its lines follows with it.</summary>
/// <param name="Kind">What has happened.</param>
/// <param name="First">The first line.</param>
/// <param name="Count">The number of lines.</param>
/// <param name="NewIndex">For <see cref="CellAxisChangeKind.Move"/>, where the first one is after it.</param>
internal readonly record struct CellAxisChange(CellAxisChangeKind Kind, int First, int Count, int NewIndex = 0)
{
    /// <summary>Gets where a line is after the change, or -1 when it has gone.</summary>
    public int Map(int line)
    {
        switch (Kind)
        {
            case CellAxisChangeKind.Insert:
                return line >= First ? line + Count : line;

            case CellAxisChangeKind.Remove:
                return line < First ? line : line >= First + Count ? line - Count : -1;

            case CellAxisChangeKind.Move:
                if (line >= First && line < First + Count)
                {
                    return NewIndex + line - First;
                }

                line = line >= First + Count ? line - Count : line;
                return line >= NewIndex ? line + Count : line;

            default:
                return line;
        }
    }

    /// <summary>Gets a range in one piece after the change, or an empty one when all of it has gone.</summary>
    public CellRange Map(CellRange range, bool isRows)
    {
        Span<(int First, int End)> parts = stackalloc (int, int)[4];
        if (Kind == CellAxisChangeKind.Move && !range.IsEmpty && !(isRows ? range.IsWholeColumns : range.IsWholeRows))
        {
            var (start, stop) = isRows ? MapMoved(range.Row, range.RowEnd) : MapMoved(range.Column, range.ColumnEnd);
            return isRows ? CellRange.FromEnds(start, range.Column, stop, range.ColumnEnd) : CellRange.FromEnds(range.Row, start, range.RowEnd, stop);
        }

        if (range.IsEmpty || (isRows ? Map(range.Row, range.RowEnd, parts) : Map(range.Column, range.ColumnEnd, parts)) == 0)
        {
            return default;
        }

        var (first, end) = parts[0];
        return isRows ? CellRange.FromEnds(first, range.Column, end, range.ColumnEnd) : CellRange.FromEnds(range.Row, first, range.RowEnd, end);
    }

    /// <summary>Gets where neighboring lines are after the change. Lines that come between them belong to them.</summary>
    /// <param name="first">The first one.</param>
    /// <param name="end">The one after the last one, or the largest number when there is no last one.</param>
    /// <param name="parts">The lines after it, in their order, and none that touches another. It needs room for four.</param>
    /// <returns>The number of parts.</returns>
    public int Map(int first, int end, Span<(int First, int End)> parts)
    {
        Debug.Assert(first < end && parts.Length >= 4);
        var isOpen = end == int.MaxValue;
        switch (Kind)
        {
            case CellAxisChangeKind.Insert:
                parts[0] = (first >= First ? first + Count : first, isOpen || end <= First ? end : end + Count);

                // What goes up to the last line from the first one on has the new ones too.
                parts[0].First = isOpen && first == 0 ? 0 : parts[0].First;
                return 1;

            case CellAxisChangeKind.Remove:
                var removedEnd = First + Count;
                var start = first < First ? first : Math.Max(first, removedEnd) - Count;
                var stop = isOpen || end <= First ? end : Math.Max(end, removedEnd) - Count;
                parts[0] = (start, stop);
                return start < stop ? 1 : 0;

            case CellAxisChangeKind.Move when !(isOpen && first == 0):
                // All lines between the two places go a step to one side, and the moved ones to the other.
                var (low, high) = (Math.Min(First, NewIndex), Math.Max(First, NewIndex) + Count);
                var middle = NewIndex > First ? First + Count : First;
                var count = 0;
                Add(parts, ref count, first, Math.Min(end, low));
                AddMapped(parts, ref count, Math.Max(first, low), Math.Min(end, middle));
                AddMapped(parts, ref count, Math.Max(first, middle), Math.Min(end, high));
                Add(parts, ref count, Math.Max(first, high), end);
                return count;

            default:
                parts[0] = (first, end);
                return 1;
        }
    }

    /// <summary>Gets where neighboring lines are after a move, for something that stays in one piece: a visual that lies on them, or a group. Lines that are taken out of it no longer belong to it.</summary>
    public (int First, int End) MapMoved(int first, int end)
    {
        if (first >= First && end <= First + Count)
        {
            return (Map(first), Map(first) + end - first);
        }

        Span<(int First, int End)> part = stackalloc (int, int)[4];
        _ = new CellAxisChange(CellAxisChangeKind.Remove, First, Count).Map(first, end, part);
        (first, end) = part[0];
        return (first >= NewIndex ? first + Count : first, end > NewIndex && end != int.MaxValue ? end + Count : end);
    }

    private void AddMapped(Span<(int First, int End)> parts, ref int count, int first, int end)
    {
        if (first < end)
        {
            var start = Map(first);
            Add(parts, ref count, start, start + end - first);
        }
    }

    /// <summary>Adds lines in their order. Those that touch others become one with them.</summary>
    private static void Add(Span<(int First, int End)> parts, ref int count, int first, int end)
    {
        if (first >= end)
        {
            return;
        }

        var i = count;
        while (i > 0 && parts[i - 1].First > first)
        {
            i--;
        }

        if (i > 0 && parts[i - 1].End == first)
        {
            parts[i - 1].End = end;
            if (i < count && parts[i].First == end)
            {
                parts[i - 1].End = parts[i].End;
                parts[(i + 1)..count].CopyTo(parts[i..]);
                count--;
            }
        }
        else if (i < count && parts[i].First == end)
        {
            parts[i].First = first;
        }
        else
        {
            parts[i..count].CopyTo(parts[(i + 1)..]);
            parts[i] = (first, end);
            count++;
        }
    }
}
