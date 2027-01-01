// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>Goes on with some cells in one direction: it repeats them, or counts on from numbers that have the same step.</summary>
internal sealed class CellFill
{
    private readonly CellLineMap _seedLines;
    private readonly CellLineMap _targetLines;
    private readonly CellLineMap _across;
    private readonly string[,] _texts;
    private readonly (decimal First, decimal Last, decimal Step)?[] _series;
    private readonly bool _isVertical;
    private readonly bool _isBack;
    private readonly CultureInfo _culture;
    private readonly CellMerges? _merges;

    /// <param name="source">The cells.</param>
    /// <param name="seed">What goes on.</param>
    /// <param name="target">The cells behind it, in the direction.</param>
    /// <param name="direction">The direction.</param>
    /// <param name="turnsSeries">Whether one number counts on, and several are repeated. Otherwise it is the other way.</param>
    /// <param name="culture">How numbers are written.</param>
    public CellFill(CellSource source, CellRange seed, CellRange target, CellDirection direction, bool turnsSeries, CultureInfo culture)
    {
        (_culture, _merges) = (culture, source.Merges);
        _isVertical = direction is CellDirection.Up or CellDirection.Down;
        _isBack = direction is CellDirection.Up or CellDirection.Start;
        var (along, across) = _isVertical ? (source.Rows, source.Columns) : (source.Columns, source.Rows);
        _seedLines = _isVertical ? new CellLineMap(along, seed.Row, seed.RowEnd) : new CellLineMap(along, seed.Column, seed.ColumnEnd);
        _targetLines = _isVertical ? new CellLineMap(along, target.Row, target.RowEnd) : new CellLineMap(along, target.Column, target.ColumnEnd);
        _across = _isVertical ? new CellLineMap(across, seed.Column, seed.ColumnEnd) : new CellLineMap(across, seed.Row, seed.RowEnd);
        Targets = _isVertical ? CellLineMap.Cross(_targetLines, _across) : CellLineMap.Cross(_across, _targetLines);
        _texts = new string[_across.Count, _seedLines.Count];
        _series = new (decimal, decimal, decimal)?[_across.Count];
        foreach (var (first, end, number) in _across.Runs)
        {
            for (var line = first; line < end; line++)
            {
                var at = number + line - first;
                foreach (var (from, to, count) in _seedLines.Runs)
                {
                    for (var i = from; i < to; i++)
                    {
                        _texts[at, count + i - from] = GetContent(_isVertical ? new CellPosition(i, line) : new CellPosition(line, i)) is { } cell ? source.GetEditText(cell) ?? "" : "";
                    }
                }

                _series[at] = FindSeries(at, turnsSeries);
                IsSeries |= _series[at] is not null;
            }
        }
    }

    public IReadOnlyList<CellRange> Targets { get; }

    /// <summary>Gets whether some numbers count on.</summary>
    public bool IsSeries { get; }

    public bool IsEmpty => _seedLines.Count == 0 || _across.Count == 0 || _targetLines.Count == 0;

    public object? GetValue(CellPosition cell)
    {
        var (line, other) = _isVertical ? (cell.Row, cell.Column) : (cell.Column, cell.Row);
        var (at, number, count) = (_across.Find(other), _targetLines.Find(line), _seedLines.Count);
        if (at < 0 || number < 0)
        {
            return "";
        }

        // How many lines it is away from what goes on.
        number = _isBack ? _targetLines.Count - 1 - number : number;
        if (_series[at] is var (first, last, step))
        {
            return (_isBack ? first - (step * (number + 1)) : last + (step * (number + 1))).ToString(_culture);
        }

        return _texts[at, _isBack ? count - 1 - (number % count) : number % count];
    }

    /// <summary>Gets the cell that another one repeats, also where numbers count on.</summary>
    public CellPosition? GetOrigin(CellPosition cell)
    {
        var (line, other) = _isVertical ? (cell.Row, cell.Column) : (cell.Column, cell.Row);
        var (number, count) = (_targetLines.Find(line), _seedLines.Count);
        if (number < 0 || _across.Find(other) < 0)
        {
            return null;
        }

        number = _isBack ? count - 1 - ((_targetLines.Count - 1 - number) % count) : number % count;
        var origin = _seedLines.GetLine(number);
        return GetContent(_isVertical ? cell with { Row = origin } : cell with { Column = origin });
    }

    /// <summary>Gets the cell whose content another one shows. Merged cells show it in the first one of them that can be seen.</summary>
    private CellPosition? GetContent(CellPosition cell) => _merges is null ? cell : _merges.FindContent(cell);

    private (decimal First, decimal Last, decimal Step)? FindSeries(int at, bool turnsSeries)
    {
        var count = _seedLines.Count;
        if (count > 1 == turnsSeries)
        {
            return null;
        }

        var (first, last, step) = (0m, 0m, 1m);
        for (var i = 0; i < count; i++)
        {
            if (!decimal.TryParse(_texts[at, i], NumberStyles.Float, _culture, out var value) || Math.Abs(value) > 1e18m || (i > 1 && value - last != step))
            {
                return null;
            }

            first = i == 0 ? value : first;
            (step, last) = (i == 1 ? value - last : step, value);
        }

        return (first, last, step);
    }
}
