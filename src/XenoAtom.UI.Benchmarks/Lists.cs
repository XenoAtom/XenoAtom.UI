// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a list and a grid with 100,000 items cost in a window of 1920 x 1080.</summary>
internal static class Lists
{
    private const int Count = 100_000;
    private const double RowHeight = 28;
    private static readonly SizeF64 s_size = new(1920, 1080);

    public static void Run()
    {
        WriteTitles();
        foreach (var isGrid in new[] { false, true })
        {
            var name = isGrid ? "Grid" : "List";
            RunScroll($"{name}: one row further", isGrid, RowHeight);
            RunScroll($"{name}: ten rows further", isGrid, 10 * RowHeight);
            RunScroll($"{name}: a page further, so all rows are other ones", isGrid, 1080);
            RunScroll($"{name}: somewhere else", isGrid, 777_777);
            Benchmark.Run($"{name}: another selected row", 2000, s_size, () =>
            {
                var (view, _) = Create(isGrid);
                var i = 0;
                return (view, _ => view.Selection.Set(++i % 20));
            });
            Benchmark.Run($"{name}: 50 values change, 38 of them are seen", 1000, s_size, () =>
            {
                var (view, items) = Create(isGrid);
                return (view, _ =>
                {
                    for (var i = 0; i < 50; i++)
                    {
                        items[i].Memory.Value = (items[i].Memory.Value + 17) % 1000;
                    }
                });
            });
        }

        foreach (var isWall in new[] { false, true })
        {
            var name = isWall ? "Wall" : "Tiles";
            RunTiles($"{name}: a line further", isWall, static (tiles, i) => tiles.ScrollPart.ScrollTo(new PointF64(0, i % 10_000 * 130), Motion.None));
            RunTiles($"{name}: a page further, so all tiles are other ones", isWall, static (tiles, i) => tiles.ScrollPart.ScrollTo(new PointF64(0, i % 800 * 1080), Motion.None));
            RunTiles($"{name}: another size of all tiles", isWall, static (tiles, i) => (tiles.TileWidth, tiles.RowHeight) = (120 + (i % 100), 120 + (i % 100)));
        }

        Benchmark.Run("Grid: ten rows further and to the side", 1000, s_size, static () =>
        {
            var (view, _) = Create(isGrid: true, columns: 40);
            var i = 0;
            return (view, _ => view.ScrollPart.ScrollTo(new PointF64(++i % 200 * 10, i % 3000 * 10 * RowHeight), Motion.None));
        });
        Benchmark.Run("Grid: sorted by another number", 30, s_size, static () =>
        {
            var grid = (DataGrid<Service, int>)Create(isGrid: true).View;
            grid.Sorts.Add(new DataGridSort(grid.Columns[1], false));
            return (grid, _ => grid.Sorts[0] = grid.Sorts[0] with { IsDescending = !grid.Sorts[0].IsDescending });
        });
        Benchmark.Run("Grid: sorted by its text", 30, s_size, static () =>
        {
            var grid = (DataGrid<Service, int>)Create(isGrid: true).View;
            grid.Sorts.Add(new DataGridSort(grid.Columns[0], false));
            return (grid, _ => grid.Sorts[0] = grid.Sorts[0] with { IsDescending = !grid.Sorts[0].IsDescending });
        });
        Benchmark.Run("Grid: another filter", 60, s_size, static () =>
        {
            var grid = (DataGrid<Service, int>)Create(isGrid: true).View;
            var i = 0;
            return (grid, _ => grid.Columns[0].Filter = (++i % 3) switch { 0 => "", 1 => "service 1", _ => "service 12" });
        });
    }

    /// <summary>The same scrolls when each frame is drawn with the CPU, as in a window without a GPU.</summary>
    public static void RunPixels()
    {
        WriteTitles();
        foreach (var isGrid in new[] { false, true })
        {
            var name = isGrid ? "Grid" : "List";
            RunScroll($"{name}: one row further", isGrid, RowHeight, drawsPixels: true);
            RunScroll($"{name}: ten rows further", isGrid, 10 * RowHeight, drawsPixels: true);
            RunScroll($"{name}: somewhere else", isGrid, 777_777, drawsPixels: true);
        }
    }

    private static void WriteTitles()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
    }

    private static void RunScroll(string name, bool isGrid, double step, bool drawsPixels = false) => Benchmark.Run(name, drawsPixels ? 500 : 1000, s_size, () =>
    {
        var (view, _) = Create(isGrid);
        var offset = 0.0;
        return (view, _ =>
        {
            offset = (offset + step) % ((Count * RowHeight) - 2000);
            view.ScrollPart.ScrollTo(new PointF64(0, offset), Motion.None);
        });
    }, drawsPixels);

    private static void RunTiles(string name, bool isWall, Action<TileView<Service, int>, int> change) => Benchmark.Run(name, 500, s_size, () =>
    {
        var items = new BindableList<Service>(Enumerable.Range(0, Count).Select(static i => new Service(i, string.Create(CultureInfo.InvariantCulture, $"service {i}"), new State<int>(i), i % 5 == 0)));
        var tiles = new TileView<Service, int>(items, static item => item.Key) { ItemContent = static (item, _) => new TextBlock(() => item.Value.Name), TileWidth = 120, RowHeight = 120, ItemShape = isWall ? static item => .6 + (item.Key % 7 * .2) : null };
        var i = 0;
        return (tiles, _ => change(tiles, ++i));
    });

    private static (ItemsView<Service, int> View, BindableList<Service> Items) Create(bool isGrid, int columns = 0)
    {
        var items = new BindableList<Service>(Enumerable.Range(0, Count).Select(static i => new Service(i, string.Create(CultureInfo.InvariantCulture, $"service {i}"), new State<int>(i * 37 % 1000), i % 5 == 0)));
        if (!isGrid)
        {
            return (new ListView<Service, int>(items, static item => item.Key) { ItemContent = static (item, _) => new HStack(
                new Lamp { State = LampState.Ok },
                new TextBlock(() => item.Value.Name) { Width = 200 },
                new TextBlock(() => $"{item.Value.Memory.Value} MiB") { Width = 100 },
                new TextBlock(() => item.Value.IsOn ? "Automatic" : "Manual")) { Spacing = 8 }, RowHeight = RowHeight }, items);
        }

        var grid = new DataGrid<Service, int>(items, static item => item.Key)
        {
            RowHeight = RowHeight,
            Columns =
            {
                new TextColumn<Service>("Name", static item => item.Name) { Width = Track.Share(1) },
                new NumberColumn<Service, int>("Memory", static item => item.Memory.Value) { Unit = "MiB" },
                new LampColumn<Service>("State", static item => item.IsOn ? LampState.Ok : LampState.Off, static item => item.IsOn ? "Running" : "Stopped"),
                new CheckColumn<Service>("Automatic", static item => item.IsOn),
                new TextColumn<Service>("Start", static item => item.IsOn ? "Automatic" : "Manual"),
            },
        };
        for (var i = 0; i < columns; i++)
        {
            grid.Columns.Add(new NumberColumn<Service, int>(string.Create(CultureInfo.InvariantCulture, $"Value {i}"), item => item.Key % (i + 7)) { Width = Track.Fixed(90) });
        }

        return (grid, items);
    }

    private sealed record Service(int Key, string Name, State<int> Memory, bool IsOn);
}
