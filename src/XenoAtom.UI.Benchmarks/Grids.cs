// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a grid with a million rows and a thousand columns costs in a window of 1920 x 1080.</summary>
internal static class Grids
{
    private const int Rows = 1_000_000;
    private const int Columns = 1000;
    private const double RowHeight = 28;
    private const double ColumnWidth = 90;
    private static readonly SizeF64 s_size = new(1920, 1080);

    public static void Run()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        RunDataGrid();
    }

    private static void RunDataGrid()
    {
        var items = new BindableList<Item>();
        items.AddRange(Enumerable.Range(0, Rows).Select(static i => new Item(i)));
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var watch = Stopwatch.StartNew();
        var first = CreateDataGrid(items);
        var app = new BenchmarkApplication(new Window("Grid") { Content = first, Width = s_size.Width, Height = s_size.Height });
        Console.WriteLine($"| DataGrid: the first picture | {watch.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture)} ms | | | | | {(GC.GetTotalMemory(forceFullCollection: true) - before) / 1024} KB stay | 1 |");
        app.Dispose();

        Scroll("DataGrid: three rows further", static i => new PointF64(0, i * 3 * RowHeight % ((Rows - 100) * RowHeight)));
        Scroll("DataGrid: a page further", static i => new PointF64(0, i * 1000 % ((Rows - 100) * RowHeight)));
        Scroll("DataGrid: somewhere else", static i => new PointF64(0, i * 7_777_777L % (long)((Rows - 100) * RowHeight)));
        Scroll("DataGrid: a column to the side", static i => new PointF64(i * ColumnWidth % ((Columns - 30) * ColumnWidth), 0));
        Scroll("DataGrid: a page to the side", static i => new PointF64(i * 1800 % ((Columns - 30) * ColumnWidth), 0));
        Benchmark.Run("DataGrid: another width of a column", 300, s_size, () =>
        {
            var grid = CreateDataGrid(items);
            var i = 0;
            return (grid, _ => grid.Columns[2].Width = Track.Fixed(90 + (++i % 50)));
        });

        void Scroll(string name, Func<int, PointF64> where) => Benchmark.Run(name, 500, s_size, () =>
        {
            var grid = CreateDataGrid(items);
            var i = 0;
            return (grid, _ => grid.ScrollPart.ScrollTo(where(++i), Motion.None));
        });
    }

    private static DataGrid<Item, int> CreateDataGrid(BindableList<Item> items)
    {
        var grid = new DataGrid<Item, int>(items, static item => item.Key) { RowHeight = RowHeight };
        for (var i = 0; i < Columns; i++)
        {
            var column = i;
            grid.Columns.Add(new NumberColumn<Item, int>(string.Create(CultureInfo.InvariantCulture, $"Value {i}"), item => (item.Key * 31) + (column * 7)) { Width = Track.Fixed(ColumnWidth) });
        }

        return grid;
    }

    private readonly record struct Item(int Key);
}
