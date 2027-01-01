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
    public bool CanGoOn(List<CellRange> missing) => _place.IsUntouched && missing.TrueForAll(range => Source.FindMissing(range) is null);

    public CellCopyingEventArgs ToEvent() => new(_ranges, new ClipboardData { Text = _text.ToString() });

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
                    var until = Math.Min(end, row + most);
                    if (FindMissing(columns, row, until) is { } missing)
                    {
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
                    if (Source.Merges?.Find(cell) is not { } merged || merged.Start == cell)
                    {
                        TabText.Append(_text, Source.GetText(cell) ?? "");
                    }
                }
            }
        }
    }
}
