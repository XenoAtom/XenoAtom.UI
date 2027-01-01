// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>What the numbers of the selected cells are together, and how they look as a chart.</summary>
public sealed class SelectionFacts
{
    private const int MostSeries = 4;
    private const int MostPoints = 4_000;

    private SelectionFacts(Sheet sheet, IReadOnlyList<CellRange> ranges)
    {
        (Sheet, Ranges) = (sheet, ranges);
        foreach (var range in ranges)
        {
            foreach (var (cell, content) in sheet.Cells.GetCells(range))
            {
                if (content.Value.IsEmpty)
                {
                    continue;
                }

                Filled++;
                if (content.Value.Kind != CellValueKind.Number)
                {
                    continue;
                }

                // Days beside other numbers are their names, so they count only alone.
                var (number, look) = (content.Value.Number, sheet.GetLook(cell, content).Number);
                var isDate = look.Kind == NumberKind.Date;
                if (Numbers > 0 && isDate != (Look.Kind == NumberKind.Date))
                {
                    if (isDate)
                    {
                        continue;
                    }

                    (Numbers, Sum) = (0, 0);
                }

                Look = Numbers == 0 || look == Look ? look : default;
                (Smallest, Largest) = Numbers == 0 ? (number, number) : (Math.Min(Smallest, number), Math.Max(Largest, number));
                Sum += number;
                Numbers++;
            }
        }
    }

    /// <summary>Gets the sheet.</summary>
    public Sheet Sheet { get; }

    /// <summary>Gets the selected cells.</summary>
    public IReadOnlyList<CellRange> Ranges { get; }

    /// <summary>Gets how many cells are not empty.</summary>
    public int Filled { get; }

    /// <summary>Gets how many have a number.</summary>
    public int Numbers { get; }

    /// <summary>Gets the sum of the numbers.</summary>
    public double Sum { get; }

    /// <summary>Gets their mean.</summary>
    public double Mean => Numbers == 0 ? 0 : Sum / Numbers;

    /// <summary>Gets the smallest one.</summary>
    public double Smallest { get; }

    /// <summary>Gets the largest one.</summary>
    public double Largest { get; }

    /// <summary>Gets how the numbers are written, when all of them have the same look.</summary>
    public NumberLook Look { get; }

    /// <summary>Gets whether a sum says something: one of dates does not.</summary>
    public bool HasSum => Numbers > 0 && Look.Kind != NumberKind.Date;

    /// <summary>Reads the cells. Empty ones cost nothing, so a whole column is as quick as what is in it.</summary>
    public static SelectionFacts Read(Sheet sheet, IReadOnlyList<CellRange> ranges) => new(sheet, ranges);

    /// <summary>Writes a number as the cells do.</summary>
    public string Write(double value)
    {
        Span<char> text = stackalloc char[64];
        var look = Look.Kind == NumberKind.General ? new NumberLook(NumberKind.Number, Math.Round(value) == value ? 0 : 2) : Look;
        return look.Write(value, CultureInfo.CurrentCulture, text) is >= 0 and var length ? text[..length].ToString() : value.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>Makes the chart of the first selected range: the lines of it that are longer are the series, and the cells around it have their names.</summary>
    /// <returns>It, or <see langword="null"/> when there are fewer than two numbers beside each other.</returns>
    public SelectionChart? FindChart()
    {
        if (Ranges.Count != 1 || Sheet.UsedRange is not { } used || Ranges[0].Intersect(used) is not { } range || !HasSum)
        {
            return null;
        }

        // The names can be a part of what is selected.
        while (range.RowCount > 1 && IsNames(CellDirection.End))
        {
            range = new CellRange(range.Row + 1, range.Column, range.RowCount - 1, range.ColumnCount);
        }

        if (range.ColumnCount > 1 && IsNames(CellDirection.Down))
        {
            range = new CellRange(range.Row, range.Column + 1, range.RowCount, range.ColumnCount - 1);
        }

        var isAlongRow = range.ColumnCount >= range.RowCount;
        var (points, series) = isAlongRow ? (range.ColumnCount, range.RowCount) : (range.RowCount, range.ColumnCount);
        if (points < 2 || points > MostPoints || series > MostSeries)
        {
            return null;
        }

        var names = new ChartName[points];
        for (var i = 0; i < points; i++)
        {
            names[i] = isAlongRow ? FindName(new CellPosition(range.Row, range.Column + i), isAbove: true) : FindName(new CellPosition(range.Row + i, range.Column), isAbove: false);
        }

        var lines = new (string, double[])[series];
        for (var i = 0; i < series; i++)
        {
            var values = new double[points];
            for (var j = 0; j < points; j++)
            {
                var value = Sheet.GetValue(isAlongRow ? new CellPosition(range.Row + i, range.Column + j) : new CellPosition(range.Row + j, range.Column + i));
                values[j] = value.Kind == CellValueKind.Number ? value.Number : double.NaN;
            }

            lines[i] = (FindName(isAlongRow ? new CellPosition(range.Row + i, range.Column) : new CellPosition(range.Row, range.Column + i), isAbove: !isAlongRow).Text, values);
        }

        return new SelectionChart(names, lines, Look.Kind is NumberKind.Money ? Look.Symbol : null, Look.Kind == NumberKind.Percent);

        bool IsNames(CellDirection along)
        {
            var count = along == CellDirection.End ? range.ColumnCount : range.RowCount;
            var found = 0;
            for (var i = 0; i < count; i++)
            {
                var cell = along == CellDirection.End ? new CellPosition(range.Row, range.Column + i) : new CellPosition(range.Row + i, range.Column);
                var value = Sheet.GetValue(cell);
                if (value.Kind == CellValueKind.Number && Sheet.GetLook(cell).Number.Kind != NumberKind.Date)
                {
                    return false;
                }

                found += value.IsEmpty ? 0 : 1;
            }

            return found > 0;
        }
    }

    /// <summary>Finds the name of a row or a column of numbers: the next text before them, and otherwise its own letter or number.</summary>
    private ChartName FindName(CellPosition cell, bool isAbove)
    {
        var at = cell;
        for (var steps = 0; steps < 64 && Sheet.Cells.FindEdge(at, isAbove ? CellDirection.Up : CellDirection.Start, toFilled: true, isAbove ? Sheet.Rows.Count : Sheet.Columns.Count) is { } next; steps++)
        {
            var value = Sheet.GetValue(next);
            if (value.Kind == CellValueKind.Text)
            {
                // A title can have its unit below it.
                while (isAbove && next.Row > 0 && Sheet.GetValue(next with { Row = next.Row - 1 }) is { Kind: CellValueKind.Text } above)
                {
                    (next, value) = (next with { Row = next.Row - 1 }, above);
                }

                return new ChartName(value.Text!, null);
            }

            if (value.Kind == CellValueKind.Number && Sheet.GetLook(next).Number.Kind == NumberKind.Date && NumberLook.TryGetDate(value.Number, out var date))
            {
                return new ChartName(Sheet.GetText(next), date);
            }

            at = next;
        }

        // A long column has its title far above, in the rows that stay.
        for (var line = (isAbove ? Sheet.Frozen.Rows : Sheet.Frozen.Columns) - 1; line >= 0; line--)
        {
            if (Sheet.GetValue(isAbove ? cell with { Row = line } : cell with { Column = line }) is { Kind: CellValueKind.Text, Text: { } text })
            {
                return new ChartName(text, null);
            }
        }

        return new ChartName(isAbove ? CellName.OfColumn(cell.Column) : (cell.Row + 1).ToString(CultureInfo.InvariantCulture), null);
    }
}

/// <summary>The name of a point of a chart.</summary>
/// <param name="Text">The text.</param>
/// <param name="Date">The day, when it is one.</param>
public readonly record struct ChartName(string Text, DateOnly? Date);

/// <summary>Numbers that belong together in a chart.</summary>
/// <param name="Names">The name of each point.</param>
/// <param name="Series">The name and the values of each series.</param>
/// <param name="Symbol">The sign of the currency, or <see langword="null"/>.</param>
/// <param name="IsPercent">Whether the numbers are parts of a hundred.</param>
public sealed record SelectionChart(ChartName[] Names, (string Name, double[] Values)[] Series, string? Symbol, bool IsPercent)
{
    private const int MostBars = 24;

    /// <summary>Gets whether the points are days, one after the other.</summary>
    public bool IsTime { get; } = Names.All(static name => name.Date is not null) && Names.Zip(Names.Skip(1)).All(static pair => pair.First.Date < pair.Second.Date);

    /// <summary>Gets whether a line says more than bars: for many points.</summary>
    public bool IsLine => Names.Length > MostBars;

    /// <summary>Gets what it is about: the names of its series.</summary>
    public string Title => string.Join(", ", Series.Select(static one => one.Name));

    /// <summary>Returns whether another one looks the same, so that nobody draws it again.</summary>
    public bool Equals(SelectionChart? other)
        => other is not null && Symbol == other.Symbol && IsPercent == other.IsPercent && Names.AsSpan().SequenceEqual(other.Names) && Series.Length == other.Series.Length
            && Series.Zip(other.Series).All(static pair => pair.First.Name == pair.Second.Name && pair.First.Values.AsSpan().SequenceEqual(pair.Second.Values));

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Names.Length, Series.Length, Symbol);
}
