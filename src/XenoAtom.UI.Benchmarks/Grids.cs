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
        Console.WriteLine("| Change | Until the result is there, median | Longest turn, median |");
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
        Change(1000);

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

        // The first total of a column, and the one after a change.
        Measure($"{name}: the first total", () =>
        {
            var (grid, i) = (CreatePeople(items), 0);
            grid.ShowsFooter = true;
            return (grid, _ =>
            {
                grid.Columns.RemoveAt(1);
                grid.Columns.Add(CreateAmount(++i % 2 == 0 ? NumberSummary.Sum : NumberSummary.Average));
            });
        });
        Measure($"{name} with a total: one change", () =>
        {
            var (grid, i) = (CreatePeople(items), 0);
            grid.ShowsFooter = true;
            grid.Columns.RemoveAt(1);
            grid.Columns.Add(CreateAmount(NumberSummary.Sum));
            return (grid, _ =>
            {
                var index = ++i * 7919 % count;
                items[index] = items[index] with { Amount = items[index].Amount + 1 };
            });
        });

        // A thousand items in each open folder, and the folders have no order of their own.
        Measure($"{name} in an open sorted tree: 17 changes", () =>
        {
            var folders = Enumerable.Range(0, count / 1000).Select(i => new Folder(-1 - i, new BindableList<Person>(items.Skip(i * 1000).Take(1000)))).ToArray();
            var roots = new BindableList<Person>(folders.Select(static folder => new Person(folder.Key, $"Folder {-folder.Key}", 0)));
            var grid = new DataGrid<Person, int>(roots, static person => person.Key, person => person.Key < 0 ? folders[-1 - person.Key].Items : null)
            {
                RowHeight = RowHeight,
                Columns = { CreateName(), CreateAmount(NumberSummary.None) },
            };
            grid.Expanded.SetAll();
            grid.Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: false));
            var random = new Random(7);
            return (grid, _ =>
            {
                for (var i = 0; i < 17; i++)
                {
                    var folder = folders[random.Next(folders.Length)].Items;
                    var index = random.Next(folder.Count);
                    folder[index] = folder[index] with { Amount = random.Next(count) };
                }
            });
        });

        static void Measure(string name, Func<(ItemsView Grid, Action<BenchmarkApplication> Change)> create)
        {
            const int Warmup = 2;
            const int Times = 9;
            var (grid, change) = create();
            using var app = new BenchmarkApplication(new Window("Benchmark") { Width = s_size.Width, Height = s_size.Height, Content = grid });
            Finish();
            var (times, turns) = (new List<double>(), new List<double>());
            for (var i = 0; i < Warmup + Times; i++)
            {
                // The memory of the last time is not what this one costs.
                GC.Collect();
                var start = Stopwatch.GetTimestamp();
                change(app);
                var longest = Finish();
                if (i >= Warmup)
                {
                    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    turns.Add(longest);
                }
            }

            times.Sort();
            turns.Sort();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {name} | {times[Times / 2]:N2} ms | {turns[Times / 2]:N2} ms |"));

            double Finish()
            {
                var longest = 0d;
                do
                {
                    var start = Stopwatch.GetTimestamp();
                    app.TurnOnce();
                    longest = Math.Max(longest, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }
                while (grid.IsArranging || app.HasWork);

                return longest;
            }
        }

        static Person Create(int i) => new(i, string.Create(CultureInfo.InvariantCulture, $"{s_names[i * 31 % s_names.Length]} {(i * 7919L % 1_000_003):000000}"), (int)(i * 7919L % 1_000_003));
    }

    private static DataGrid<Person, int> CreatePeople(BindableList<Person> items) => new(items, static person => person.Key)
    {
        RowHeight = RowHeight,
        Columns =
        {
            CreateName(),
            CreateAmount(NumberSummary.None),
        },
    };

    private static TextColumn<Person> CreateName() => new("Name", static person => person.Name) { Width = Track.Fixed(300) };

    private static NumberColumn<Person, int> CreateAmount(NumberSummary summary) => new("Amount", static person => person.Amount) { Width = Track.Fixed(120), Summary = summary };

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

    /// <summary>What a sheet of cells costs in the same window. The cells are 80 x 22, so 1,100 of them are seen.</summary>
    public static void RunCellGrid()
    {
        const double Height = 22;
        const double Width = 80;
        const double Deepest = (Rows - 100) * Height;
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        for (var i = 0; i < 2; i++)
        {
            // The first one compiles the code.
            var before = GC.GetTotalMemory(forceFullCollection: true);
            var watch = Stopwatch.StartNew();
            var grid = new CellGrid(new Sheet());
            var app = new BenchmarkApplication(new Window("Grid") { Content = grid, Width = s_size.Width, Height = s_size.Height });
            Console.WriteLine($"| CellGrid: picture {i + 1} | {watch.Elapsed.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture)} ms | | | | | {(GC.GetTotalMemory(forceFullCollection: true) - before) / 1024} KB stay | 1 |");
            app.Dispose();
        }

        Scroll("CellGrid: three rows further", static i => new PointF64(0, i * 3 * Height % Deepest));
        Scroll("CellGrid: a page further", static i => new PointF64(0, i * 1000 % Deepest));
        Scroll("CellGrid: somewhere else", static i => new PointF64(i * 77_777L % (long)((Columns - 30) * Width), i * 7_777_777L % (long)Deepest));
        Scroll("CellGrid: a column to the side", static i => new PointF64(i * Width % ((Columns - 30) * Width), 0));
        Scroll("CellGrid: a page to the side", static i => new PointF64(i * 1800 % ((Columns - 30) * Width), 0));
        Change("CellGrid: 1,000 cells change in view", 500, static (sheet, i) => Invalidate(sheet, 0));
        Change("CellGrid: 1,000 cells change out of view", 500, static (sheet, i) => Invalidate(sheet, 500_000));
        Change("CellGrid: one cell changes", 500, static (sheet, i) => sheet.Invalidate(new CellPosition(i % 40, i % 20)));
        Change("CellGrid: another width of a column", 300, static (sheet, i) => sheet.Columns.SetSize(2, 1, 80 + (i % 50)));
        Change("CellGrid: a row comes at the top", 300, static (sheet, i) => sheet.Rows.Insert(0, 1));

        static void Invalidate(Sheet sheet, int row)
        {
            for (var i = 0; i < 1000; i++)
            {
                sheet.Invalidate(new CellPosition(row + (i / 23), i % 23));
            }
        }

        static void Change(string name, int times, Action<Sheet, int> change) => Benchmark.Run(name, times, s_size, () =>
        {
            var (sheet, i) = (new Sheet(), 0);
            return (new CellGrid(sheet), _ => change(sheet, ++i));
        });

        static void Scroll(string name, Func<int, PointF64> where) => Benchmark.Run(name, 500, s_size, () =>
        {
            var (grid, i) = (new CellGrid(new Sheet()), 0);
            return (grid, _ => grid.ScrollPart.ScrollTo(where(++i), Motion.None));
        });
    }

    private sealed class Sheet() : CellSource(new CellAxis(Grids.Rows, 22), new CellAxis(Grids.Columns, 80))
    {
        public override void Show(CellPosition cell, in CellWriter writer)
        {
            Span<char> text = stackalloc char[16];
            GetValue(cell).TryFormat(text, out var length, "N0", CultureInfo.InvariantCulture);
            writer.Text(text[..length], new CellTextStyle { Kind = TextKind.Numeric, Align = TextAlign.End, Long = LongText.Hashes });
        }

        public override string GetText(CellPosition cell) => GetValue(cell).ToString("N0", CultureInfo.InvariantCulture);

        public override bool IsEmpty(CellPosition cell) => false;

        // It has room in a column in each row.
        private static int GetValue(CellPosition cell) => ((cell.Row * 31) + (cell.Column * 7)) % 1_000_000;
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

    private sealed record Folder(int Key, BindableList<Person> Items);

    private sealed record Person(int Key, string Name, int Amount);
}
