// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Some rows or columns without the hidden ones, as they are now: each one has a number, and a change can keep them.</summary>
internal sealed class CellLineMap
{
    private readonly List<(int First, int End, int Number)> _runs = [];

    /// <summary>Takes the lines between two others.</summary>
    /// <param name="axis">The rows or the columns.</param>
    /// <param name="first">The first one.</param>
    /// <param name="end">The one after the last one.</param>
    public CellLineMap(CellAxis axis, int first, int end)
    {
        end = Math.Min(end, axis.Count);
        var (number, last) = (axis.CountVisibleBefore(Math.Min(first, end)), axis.CountVisibleBefore(end));
        Count = last - number;
        for (var (at, taken) = (number, 0); at < last;)
        {
            // From a visible line to the next hidden one.
            var begin = axis.GetVisible(at);
            var (low, high) = (1, last - at);
            while (low < high)
            {
                var middle = low + ((high - low + 1) / 2);
                (low, high) = axis.GetVisible(at + middle - 1) == begin + middle - 1 ? (middle, high) : (low, middle - 1);
            }

            _runs.Add((begin, begin + low, taken));
            (at, taken) = (at + low, taken + low);
        }
    }

    private CellLineMap(List<(int First, int End, int Number)> runs, int count) => (_runs, Count) = (runs, count);

    /// <summary>Gets how many lines there are.</summary>
    public int Count { get; }

    /// <summary>Gets the lines that are next to each other, and the number of the first one.</summary>
    public IReadOnlyList<(int First, int End, int Number)> Runs => _runs;

    /// <summary>Gets one line.</summary>
    public static CellLineMap ForOne(int line) => new([(line, line + 1, 0)], 1);

    /// <summary>Gets the number of a line, or -1 when it is not one of them.</summary>
    public int Find(int line)
    {
        var (low, high) = (0, _runs.Count - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            var (first, end, number) = _runs[middle];
            if (line < first)
            {
                high = middle - 1;
            }
            else if (line >= end)
            {
                low = middle + 1;
            }
            else
            {
                return number + line - first;
            }
        }

        return -1;
    }

    /// <summary>Gets the line with a number.</summary>
    public int GetLine(int number)
    {
        foreach (var (first, end, begin) in _runs)
        {
            if (number < begin + end - first)
            {
                return first + number - begin;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(number));
    }

    /// <summary>Gets the ranges that some rows and columns have together.</summary>
    public static List<CellRange> Cross(CellLineMap rows, CellLineMap columns)
    {
        var ranges = new List<CellRange>(rows._runs.Count * columns._runs.Count);
        foreach (var (row, rowEnd, _) in rows._runs)
        {
            foreach (var (column, columnEnd, _) in columns._runs)
            {
                ranges.Add(CellRange.FromEnds(row, column, rowEnd, columnEnd));
            }
        }

        return ranges;
    }
}
