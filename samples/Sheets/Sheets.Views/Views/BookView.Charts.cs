// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Views;

/// <summary>The charts that lie on the sheets.</summary>
internal sealed partial class BookView
{
    private static readonly SizeF64 s_chartSize = new(460, 270);
    private static readonly SizeF64 s_leastChartSize = new(200, 130);

    private readonly Dictionary<SheetChart, ChartCard> _cards = [];

    /// <summary>Gets the chart of the selected cells, when they have one.</summary>
    public SelectionChart? Chart => _chart.Value;

    /// <summary>Finds the chart of some cells, as they are now.</summary>
    public SelectionChart? FindChart(Sheet sheet, CellRange data)
    {
        _ = _version.Value;
        return SelectionFacts.Read(sheet, [data]).FindChart();
    }

    /// <summary>Puts the chart of the selected cells on the sheet, beside them or where the next free place is.</summary>
    public void AddChart()
    {
        if (Chart is null || Facts.Ranges is not [var data])
        {
            return;
        }

        var range = data.Intersect(Sheet.UsedRange ?? default) ?? data;
        var used = Sheet.UsedRange ?? range;
        var place = GetPlace(new CellPosition(range.Row, range.ColumnEnd));
        foreach (var start in (ReadOnlySpan<CellPosition>)[new(range.RowEnd + 1, range.Column), new(used.RowEnd + 1, range.Column)])
        {
            if (!IsFree(place))
            {
                place = GetPlace(start);
            }
        }

        using var edit = Book.Edit("Put a chart on the sheet");
        edit.Place = (Sheet, data);
        _ = edit.AddChart(Sheet, data, place);
        edit.Commit();
        Grid.ScrollTo(place);

        // At the end of the sheet it goes back as far as it needs.
        CellRange GetPlace(CellPosition start)
        {
            var (row, column) = (GetFirst(Sheet.Rows, start.Row, s_chartSize.Height), GetFirst(Sheet.Columns, start.Column, s_chartSize.Width));
            return new(row, column, GetCount(Sheet.Rows, row, s_chartSize.Height), GetCount(Sheet.Columns, column, s_chartSize.Width));
        }

        static int GetFirst(CellAxis lines, int first, double length) => Math.Min(first, FindEdge(lines, GetLength(lines, 0, lines.Count) - length));

        bool IsFree(CellRange place) => !Sheet.Cells.GetCells(place).Any() && Sheet.Charts.All(chart => chart.Place.Intersect(place) is null);
    }

    /// <summary>Takes a chart away.</summary>
    public void RemoveChart(Sheet sheet, SheetChart chart)
    {
        using var edit = Book.Edit("Remove the chart");
        edit.Place = (sheet, new CellRange(chart.Place.Start));
        edit.RemoveChart(sheet, chart);
        edit.Commit();
        _ = Grid.Focus();
    }

    /// <summary>Puts a chart where the hand has it now. It is always at the edge of a cell, and keeps its size.</summary>
    public void MoveChart(CellPin pin, SheetChart chart, SizeF64 delta)
    {
        var (rows, columns, place) = (Sheet.Rows, Sheet.Columns, chart.Place);
        var (row, column) = (FindEdge(rows, rows.GetStart(place.Row) + delta.Height), FindEdge(columns, columns.GetStart(place.Column) + (Grid.IsRightToLeft ? -delta.Width : delta.Width)));
        pin.Range = new CellRange(row, column, GetCount(rows, row, GetLength(rows, place.Row, place.RowEnd)), GetCount(columns, column, GetLength(columns, place.Column, place.ColumnEnd)));
    }

    /// <summary>Makes a chart as large as the hand wants it.</summary>
    public void ResizeChart(CellPin pin, SheetChart chart, SizeF64 delta)
    {
        var (rows, columns, place) = (Sheet.Rows, Sheet.Columns, chart.Place);
        var height = GetLength(rows, place.Row, place.RowEnd) + delta.Height;
        var width = GetLength(columns, place.Column, place.ColumnEnd) + (Grid.IsRightToLeft ? -delta.Width : delta.Width);
        pin.Range = new CellRange(place.Row, place.Column, GetCount(rows, place.Row, Math.Max(height, s_leastChartSize.Height)), GetCount(columns, place.Column, Math.Max(width, s_leastChartSize.Width)));
    }

    /// <summary>Makes a step of what the hand did, or goes back to what was there.</summary>
    public void EndMove(CellPin pin, SheetChart chart, bool isDone, string name)
    {
        var place = pin.Range;
        if (!isDone || place == chart.Place)
        {
            pin.Range = chart.Place;
            return;
        }

        using var edit = Book.Edit(name);
        edit.Place = (Sheet, new CellRange(chart.Place.Start));
        edit.MoveChart(chart, place);
        edit.Commit();
    }

    private static double GetLength(CellAxis lines, int first, int end) => (end < lines.Count ? lines.GetStart(end) : lines.GetStart(lines.Count - 1) + lines.GetSize(lines.Count - 1)) - lines.GetStart(first);

    /// <summary>Finds the line whose start is next to a place.</summary>
    private static int FindEdge(CellAxis lines, double place)
    {
        var line = lines.Find(Math.Max(0, place));
        return line < lines.Count - 1 && place - lines.GetStart(line) > lines.GetSize(line) * .5 ? line + 1 : line;
    }

    /// <summary>Finds how many lines are about as long as something: at least one.</summary>
    private static int GetCount(CellAxis lines, int first, double length) => Math.Max(1, FindEdge(lines, lines.GetStart(first) + length) - first);

    private void UpdateCharts((SheetChart Chart, CellRange Place)[] charts)
    {
        var sheet = Sheet;
        var pins = new List<CellPin>();
        foreach (var (chart, place) in charts)
        {
            if (!_cards.TryGetValue(chart, out var card))
            {
                _cards.Add(chart, card = new ChartCard(this, sheet, chart));
            }

            card.Pin.Range = place;
            pins.Add(card.Pin);
        }

        if (!pins.SequenceEqual(Grid.Pins))
        {
            Grid.Pins.Clear();
            foreach (var pin in pins)
            {
                Grid.Pins.Add(pin);
            }

            // One that was removed is made again when a step brings it back.
            foreach (var chart in _cards.Keys.Where(chart => !Book.Sheets.Any(one => one.Charts.Contains(chart))).ToArray())
            {
                _ = _cards.Remove(chart);
            }
        }
    }
}
