// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>Reads some cells as a text for the clipboard. It stops where cells are not loaded, and goes on when they are.</summary>
internal sealed class CellCopy
{
    // So many cells are asked from the source at once. What keeps its cells in pages has room for them.
    private const int MostAsked = 65_536;

    private readonly StringBuilder _text = new();
    private readonly List<CellRange> _ranges;
    private readonly CellPlace _place;

    // One table for each step down. It has one range or several beside each other.
    private readonly List<(CellLineMap Rows, List<CellLineMap> Columns)> _tables = [];
    private (int Table, int Row) _next;

    // The rows that are read next as soon as all their cells are here, and how many there are at most.
    private (int First, int End) _asked;
    private int _most = int.MaxValue;
    private bool _hasRow;

    private CellCopy(CellSource source, List<CellRange> ranges, bool isAcross)
    {
        (Source, _ranges, _place) = (source, ranges, new CellPlace(source, ranges[0]));
        var (rows, columns) = (source.Rows, source.Columns);
        if (isAcross)
        {
            _tables.Add((new CellLineMap(rows, ranges[0].Row, ranges[0].RowEnd), [.. ranges.Select(range => new CellLineMap(columns, range.Column, range.ColumnEnd))]));
        }
        else
        {
            _tables.AddRange(ranges.Select(range => (new CellLineMap(rows, range.Row, range.RowEnd), new List<CellLineMap> { new(columns, range.Column, range.ColumnEnd) })));
        }
    }

    public CellSource Source { get; }

    /// <summary>Plans a copy. Ranges beside each other or below each other are one table, and others are none.</summary>
    public static CellCopy? Create(CellSource source, List<CellRange> ranges)
    {
        var first = ranges[0];
        var hasSameRows = ranges.TrueForAll(range => (range.Row, range.RowCount) == (first.Row, first.RowCount));
        if (!hasSameRows && !ranges.TrueForAll(range => (range.Column, range.ColumnCount) == (first.Column, first.ColumnCount)))
        {
            return null;
        }

        ranges.Sort(static (a, b) => a.Row != b.Row ? a.Row.CompareTo(b.Row) : a.Column.CompareTo(b.Column));
        return new CellCopy(source, ranges, hasSameRows);
    }

    /// <summary>Gets whether it can read on after somebody has got the cells that were not there.</summary>
    public bool CanGoOn(List<CellRange> missing)
    {
        if (!_place.IsUntouched)
        {
            return false;
        }

        // Also those that were here before: they can have gone for the others.
        if (FindMissing(_tables[_next.Table].Columns, _asked.First, _asked.End) is null)
        {
            return true;
        }

        // The last ones are here, and others have gone again for them: the source has no room for all. Fewer rows at once can fit.
        if (_asked.End - _asked.First == 1 || !Source.IsLoaded(new CellPosition(missing[^1].RowEnd - 1, missing[^1].ColumnEnd - 1)))
        {
            return false;
        }

        _most = (_asked.End - _asked.First) / 2;
        return true;
    }

    public CellCopyingEventArgs ToEvent()
    {
        // A line break at the end ends the last row. When nothing is in this row, it needs one of its own.
        var text = _text.Length > 0 && _text[^1] == '\n' ? _text.Append('\n') : _text;
        return new(_ranges, new ClipboardData { Text = text.ToString() });
    }

    /// <summary>Reads on.</summary>
    /// <returns>The cells that it needs next and that are not loaded, or <see langword="null"/> at the end.</returns>
    public List<CellRange>? Read()
    {
        using var untracked = Run.Untracked();
        for (; _next.Table < _tables.Count; _next = (_next.Table + 1, 0))
        {
            var (rows, columns) = _tables[_next.Table];
            foreach (var (first, end, number) in rows.Runs)
            {
                var most = Math.Max(16, MostAsked / Math.Max(1, columns.Sum(static map => map.Count)));
                while (_next.Row < number + end - first)
                {
                    var row = first + _next.Row - number;
                    var until = Math.Min(end, row + Math.Min(most, _most));
                    if (FindMissing(columns, row, until) is { } missing)
                    {
                        _asked = (row, until);
                        return missing;
                    }

                    for (; row < until; row++)
                    {
                        AddRow(row, columns);
                    }

                    _next.Row = number + until - first;
                }
            }
        }

        return null;
    }

    private List<CellRange>? FindMissing(List<CellLineMap> columns, int row, int end)
    {
        List<CellRange>? missing = null;
        foreach (var map in columns)
        {
            foreach (var (first, last, _) in map.Runs)
            {
                if (CellRange.FromEnds(row, first, end, last) is var range && Source.FindMissing(range) is not null)
                {
                    (missing ??= []).Add(range);
                }
            }
        }

        return missing;
    }

    private void AddRow(int row, List<CellLineMap> columns)
    {
        _text.Append(_hasRow ? "\n" : "");
        (_hasRow, var isFirst) = (true, true);
        foreach (var map in columns)
        {
            foreach (var (first, end, _) in map.Runs)
            {
                for (var column = first; column < end; column++)
                {
                    _text.Append(isFirst ? "" : "\t");
                    isFirst = false;
                    var cell = new CellPosition(row, column);
                    var start = cell;
                    if (Source.Merges?.Find(cell) is { } merged)
                    {
                        if (cell != new CellPosition(GetFirstVisible(Source.Rows, merged.Row), GetFirstVisible(Source.Columns, merged.Column)))
                        {
                            continue;
                        }

                        // Their content is there as long as a part of them can be seen.
                        start = merged.Start;
                    }

                    TabText.Append(_text, Source.IsLoaded(start) ? Source.GetText(start) ?? "" : "");
                }
            }
        }
    }

    private static int GetFirstVisible(CellAxis axis, int first) => axis.GetVisible(axis.CountVisibleBefore(first));
}
