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

    /// <summary>Measures a new order, a filter and changes of sorted items.</summary>
    public static void RunArranging()
    {
        Console.WriteLine("| Change | Until the result is there, median | Longest turn |");
        Console.WriteLine("| :--- | ---: | ---: |");
        RunArranging(100_000);
        RunArranging(Rows);
    }

    /// <summary>What a new order, a filter and changes of sorted items cost.</summary>
    private static void RunArranging(int count)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"{count:N0} items");
        var items = new BindableList<Person>();
        items.AddRange(Enumerable.Range(0, count).Select(Create));

        // Each time the other way, so nothing is in order already.
        Measure($"{name}: sort by a number", () =>
        {
            var (grid, i) = (CreatePeople(items), 0);
            grid.Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: false));
            return (grid, _ => grid.Sorts[0] = new DataGridSort(grid.Columns[1], ++i % 2 == 1));
        });
        Measure($"{name}: sort by a text", () =>
        {
            var (grid, i) = (CreatePeople(items), 0);
            grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: false));
            return (grid, _ => grid.Sorts[0] = new DataGridSort(grid.Columns[0], ++i % 2 == 1));
        });
        Measure($"{name}: filter by a text", () =>
        {
            var (grid, i) = (CreatePeople(items), 0);
            return (grid, _ => grid.Columns[0].Filter = ++i % 2 == 0 ? "ar" : "li");
        });
        Change(17);
        Change(100);

        void Change(int changes) => Measure($"{name}, sorted by a number: {changes} changes", () =>
        {
            var grid = CreatePeople(items);
            grid.Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: false));
            var random = new Random(7);
            return (grid, _ =>
            {
                for (var i = 0; i < changes; i++)
                {
                    var index = random.Next(count);
                    items[index] = items[index] with { Amount = random.Next(count) };
                }
            });
        });

        static void Measure(string name, Func<(Visual Content, Action<BenchmarkApplication> Change)> create)
        {
            const int Warmup = 2;
            const int Times = 5;
            var (content, change) = create();
            using var app = new BenchmarkApplication(new Window("Benchmark") { Width = s_size.Width, Height = s_size.Height, Content = content });
            var times = new List<double>();
            for (var i = 0; i < Warmup + Times; i++)
            {
                var start = Stopwatch.GetTimestamp();
                change(app);
                app.Turn();
                if (i >= Warmup)
                {
                    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }
            }

            times.Sort();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {name} | {times[Times / 2]:N1} ms | {times[^1]:N1} ms |"));
        }

        static Person Create(int i) => new(i, string.Create(CultureInfo.InvariantCulture, $"{s_names[i * 31 % s_names.Length]} {(i * 7919L % 1_000_003):000000}"), (int)(i * 7919L % 1_000_003));
    }

    private static DataGrid<Person, int> CreatePeople(BindableList<Person> items) => new(items, static person => person.Key)
    {
        RowHeight = RowHeight,
        Columns =
        {
            new TextColumn<Person>("Name", static person => person.Name) { Width = Track.Fixed(300) },
            new NumberColumn<Person, int>("Amount", static person => person.Amount) { Width = Track.Fixed(120) },
        },
    };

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

    private static readonly string[] s_names = ["Clara", "Émile", "Oliver", "Marta", "Zoé", "Ana", "Bjørn", "Lina"];

    private readonly record struct Item(int Key);

    private sealed record Person(int Key, string Name, int Amount);
}
