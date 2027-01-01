// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Lists, grids and logs, which make their rows while somebody scrolls. After each step the screen shows what the application has drawn.</summary>
internal static class ListChecks
{
    // How long a wheel or a finger moves in the check that counts.
    private const int FastTime = 1500;

    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("list-groups", ScrollsThroughGroups), ("list-pages", LoadsPages), ("list-search", Searches), ("list-fast", ScrollsFast), ("grid", UsesAGrid), ("cell-grid", UsesACellGrid), ("cell-edit", WritesInCells), ("log", FollowsALog),
    ];

    private static void ScrollsThroughGroups(CheckOptions options)
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 5_000)), static item => item)
        {
            ItemContent = static (item, _) => new TextBlock(() => $"Item {item.Value}"),
            Name = "Groups",
            RowHeight = 28,

            // At its corners a window of macOS changes its size, and a press on the end of the bar would do this.
            Margin = new InsetsF64(0, 0, 0, 24),
            ItemGroup = static item => string.Create(CultureInfo.InvariantCulture, $"Group {item / 9:0000}"),
        };
        CheckRun.Start(options, () => new Window("Groups") { Width = 300, Height = 260, Content = list }, async (run, window) =>
        {
            await HasItsHeader();
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland.
                foreach (var part in new[] { .3, .301, 1, 0 })
                {
                    list.ScrollPart.ScrollTo(new PointF64(0, Math.Round(part * list.ScrollPart.MaxOffset.Y)), Motion.None);
                    await HasItsHeader();
                }

                return;
            }

            run.User.Move(window, new PointF64(100, 150));
            for (var i = 0; i < 4; i++)
            {
                var before = list.ScrollPart.Offset.Y;
                run.User.Wheel(1 + i);
                await run.Until(() => list.ScrollPart.Offset.Y > before);
                await HasItsHeader();
            }

            run.User.Wheel(-20);
            await run.Until(() => list.ScrollPart.Offset.Y == 0);
            await HasItsHeader();
            foreach (var way in new[] { 40, 41, 120, 60, 400, -50 })
            {
                await DragBar(run, window, list.ScrollPart, way);
                await HasItsHeader();
            }

            CheckRun.AreEqual(0, list.ScrollPart.Offset.Y);

            // A row that was made while the bar was dragged is the one that a click selects.
            await DragBar(run, window, list.ScrollPart, 77);
            await run.Settle();
            var index = list.Rows.FindIndex(list.ScrollPart.Offset.Y + 150);
            index += list.Rows.Find(index) is ListHeader ? 1 : 0;
            run.User.Click(list.Rows.Find(index)!);
            await run.Until(() => list.CurrentIndex == index);
            await HasItsHeader();

            async Task HasItsHeader()
            {
                await run.ShowsItsScene(window);

                // The header of the first item that is seen lies at the top, or is pushed out by the next one. At the start of the list there is some room above it.
                var viewer = list.ScrollPart;
                var first = list.Rows.FindIndex(viewer.Offset.Y);
                var (header, _) = list.FindGroup(first)!.Value;
                var row = list.Rows.Find(header) as ListHeader ?? throw new CheckFailedException($"The header of the row {first} is not there at {viewer.Offset.Y}.");
                var top = row.GetPositionInWindow().Y - viewer.GetPositionInWindow().Y;
                CheckRun.IsTrue(top > -28 && top <= Math.Max(0, list.Rows.GetPlace(header).Top - viewer.Offset.Y) + .5, $"The header of the row {first} is at {top}.");
            }
        });
    }

    private static void LoadsPages(CheckOptions options)
    {
        var requests = 0;
        var items = new PagedItems<string>(async (request, token) =>
        {
            requests++;
            await Task.Delay(150, token);
            return new Page<string>([.. Enumerable.Range(request.Start, Math.Clamp(20_000 - request.Start, 0, request.Count)).Select(static i => string.Create(CultureInfo.InvariantCulture, $"Item {i}"))], 20_000);
        }) { PageSize = 50 };
        var list = new ListView<string, string>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = "Pages", RowHeight = 28 };
        CheckRun.Start(options, () => new Window("Pages") { Width = 300, Height = 260, Content = list }, async (run, window) =>
        {
            await run.Until(() => list.ItemCount == 20_000 && items.FindLoaded(0) == 0);
            await run.ShowsItsScene(window);
            if (run.User.CanActivate)
            {
                await DragBar(run, window, list.ScrollPart, 90);
                await IsLoaded();
                run.User.Move(window, new PointF64(100, 150));
                run.User.Wheel(10);
                await IsLoaded();
                await DragBar(run, window, list.ScrollPart, 400);
                CheckRun.AreEqual(list.ScrollPart.MaxOffset.Y, list.ScrollPart.Offset.Y);
            }
            else
            {
                list.ScrollPart.ScrollTo(new PointF64(0, 100_000), Motion.None);
                await IsLoaded();
                list.ScrollPart.ScrollTo(list.ScrollPart.MaxOffset, Motion.None);
            }

            await IsLoaded();
            CheckRun.IsTrue(items.FindLoaded(19_999) == 19_999);

            // Not each place on the way of the bar has asked.
            CheckRun.IsTrue(requests < 40, $"There were {requests} requests.");

            async Task IsLoaded()
            {
                await run.Until(() =>
                {
                    var (offset, viewport) = (list.ScrollPart.Offset.Y, list.ScrollPart.Viewport.Height);
                    var (first, last) = (list.Rows.FindIndex(offset), list.Rows.FindIndex(offset + viewport - 1));
                    return Enumerable.Range(first, last - first + 1).All(i => items.FindLoaded(i) == i);
                });
                await run.ShowsItsScene(window);
            }
        });
    }

    private static void Searches(CheckOptions options)
    {
        string[] names = [.. Enumerable.Range(0, 3_000).Select(static i => string.Create(CultureInfo.InvariantCulture, $"{(i % 3 == 0 ? "cedar" : "birch")} {i}"))];
        var search = new SearchBox { Name = "Search" };
        var list = new ListView<string, string>(new BindableList<string>(names), static name => name) { ItemContent = static (item, _) => new TextBlock(() => item.Value), Name = "Names", RowHeight = 28 };
        list.Filter(() =>
        {
            var term = search.Term;
            return name => name.Contains(term, StringComparison.OrdinalIgnoreCase);
        });
        search.ResultCount(() => list.ItemCount).TotalCount(() => names.Length).Results = list;
        list.Grow(1);
        CheckRun.Start(options, () => new Window("Search") { Width = 300, Height = 260, Content = new VStack(search, list) { Spacing = 8 }.Padding(8) }, async (run, window) =>
        {
            if (!run.User.CanActivate)
            {
                search.Text = "ced";
                await run.Until(() => list.ItemCount == 1_000);
                await run.ShowsItsScene(window);
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Click(search);
            await run.Until(() => search.IsFocused);

            foreach (var key in new[] { Key.C, Key.E, Key.D })
            {
                run.User.Type(key);
            }

            await run.Until(() => search.Text == "ced" && list.ItemCount == 1_000);
            await run.ShowsItsScene(window);

            // Down goes to the results, and letters find one there.
            run.User.Type(Key.Down);
            await run.Until(() => list.IsFocused);
            run.User.Type(Key.Down);
            await run.Until(() => list.TryGetCurrent(out var name) && name == "cedar 3");
            await run.ShowsItsScene(window);
            run.User.Click(search);
            await run.Until(() => search.IsFocused);
            run.User.Type(Key.Escape);
            await run.Until(() => search.Text.Length == 0 && list.ItemCount == 3_000);
            await run.ShowsItsScene(window);
        });
    }

    /// <summary>Counts the frames in which the rows are not there yet, and the list shows those that it has. The UI thread makes them while the window thread already goes on.</summary>
    private static void ScrollsFast(CheckOptions options)
    {
        var list = new ListView<int, int>(new BindableList<int>(Enumerable.Range(0, 100_000)), static item => item)
        {
            ItemContent = static (item, _) => new HStack(new Lamp(), new TextBlock(() => $"Item {item.Value} of the list"), new TextBlock(() => $"{item.Value * 37 % 1000} MiB")) { Spacing = 8 },
            Name = "Numbers",
            RowHeight = 28,
        };
        CheckRun.Start(options, () => new Window("Fast") { Width = 800, Height = 600, Content = list }, async (run, window) =>
        {
            foreach (var (name, source, step) in new[] { ("a wheel, 1 step each 8 ms", ScrollSource.Wheel, 1.0), ("a wheel, 3 steps each 8 ms", ScrollSource.Wheel, 3.0), ("the bar, from end to end", ScrollSource.Unknown, 0) })
            {
                list.ScrollPart.ScrollTo(default, Motion.None);
                await run.Settle();
                var log = AppInspector.Get(Application.Current).Frames;
                using var listening = log.Listen();
                var inner = run.Platform.Get(window).Inner;
                var (units, number) = (inner.UnitsPerPoint, inner.Id);
                var bar = GetBar(list.ScrollPart);
                var middle = new PointF64(100, 300);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                await Task.Run(() =>
                {
                    if (source == ScrollSource.Unknown)
                    {
                        Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, bar, 0);
                    }

                    for (var i = 1; i * 8 <= FastTime; i++)
                    {
                        if (source == ScrollSource.Unknown)
                        {
                            Send(SDL_EventType.SDL_EVENT_MOUSE_MOTION, new PointF64(bar.X, bar.Y + (520.0 * i * 8 / FastTime)), 0);
                        }
                        else
                        {
                            Send(SDL_EventType.SDL_EVENT_MOUSE_WHEEL, middle, step);
                        }

                        while (watch.Elapsed.TotalMilliseconds < i * 8)
                        {
                            Thread.Sleep(1);
                        }
                    }

                    if (source == ScrollSource.Unknown)
                    {
                        Send(SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP, new PointF64(bar.X, bar.Y + 520), 0);
                    }
                });
                var statistics = log.GetStatistics(window, watch.Elapsed);
                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"         {name}: {list.ScrollPart.Offset.Y:0} units, {statistics.Frames} frames, {statistics.FramesWithoutRows} without all rows, update {statistics.UpdateTime.P50.TotalMilliseconds:0.0}/{statistics.UpdateTime.P95.TotalMilliseconds:0.0}, draw {statistics.DrawTime.P50.TotalMilliseconds:0.0}/{statistics.DrawTime.P95.TotalMilliseconds:0.0} ms, {statistics.AllocatedByUpdates / Math.Max(1, statistics.Scenes)} B an update"));
                CheckRun.IsTrue(list.ScrollPart.Offset.Y > 0);
                await run.ShowsItsScene(window);

                void Send(SDL_EventType type, PointF64 place, double wheel)
                {
                    var (x, y) = ((float)(place.X / units), (float)(place.Y / units));
                    var e = default(SDL_Event);
                    switch (type)
                    {
                        case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                            (e.wheel.type, e.wheel.timestamp, e.wheel.windowID, e.wheel.y, e.wheel.mouse_x, e.wheel.mouse_y) = (type, SDL_GetTicksNS(), number, (float)-wheel, x, y);
                            break;
                        case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                            (e.motion.type, e.motion.timestamp, e.motion.windowID, e.motion.state, e.motion.x, e.motion.y) = (type, SDL_GetTicksNS(), number, (SDL_MouseButtonFlags)1, x, y);
                            break;
                        default:
                            (e.button.type, e.button.timestamp, e.button.windowID, e.button.button, e.button.down, e.button.clicks, e.button.x, e.button.y) = (type, SDL_GetTicksNS(), number, 1, type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN, 1, x, y);
                            break;
                    }

                    SDL_PushEvent(ref e);
                }
            }
        });
    }

    private static void UsesACellGrid(CheckOptions options)
    {
        var grid = new CellGrid(CellSource.Create(1_000_000, 1_000, static cell => string.Create(CultureInfo.InvariantCulture, $"{cell.Row}.{cell.Column}"))) { Name = "Sheet", Frozen = new CellPanes(Rows: 1, Columns: 1) };
        CheckRun.Start(options, () => new Window("Cells") { Width = 460, Height = 320, Content = grid }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                grid.GoTo(new CellPosition(500_000, 500));
                await run.ShowsItsScene(window);
                grid.ScrollTo(new CellRange(999_999, 999, 1, 1));
                await run.ShowsItsScene(window);
                CheckRun.AreEqual(grid.ScrollPart.MaxOffset, grid.ScrollPart.Offset);
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);

            // A drag selects, and goes on over the edge.
            run.User.Move(window, GetPlace(3, 2));
            run.User.Press(PointerButton.Left);
            run.User.Move(window, GetPlace(4, 2));
            run.User.Move(window, GetPlace(5, 3));
            await run.Until(() => grid.Selection.Ranges is [{ Row: 3, Column: 2, RowCount: 3, ColumnCount: 2 }]);
            await run.ShowsItsScene(window);
            run.User.Move(window, new PointF64(300, window.Size.Height - 4));
            await run.Until(() => grid.ScrollPart.Offset.Y > 300);
            run.User.Release(PointerButton.Left);
            await run.Settle();
            CheckRun.AreEqual(new CellPosition(3, 2), grid.Selection.Active!.Value);
            await run.ShowsItsScene(window);

            // The wheel, and a click there.
            run.User.Move(window, new PointF64(300, 200));
            run.User.Wheel(8);
            await run.Settle();
            var row = grid.VisibleRanges[^1].Row + 2;
            run.User.Click(window, GetPlace(row, 2));
            await run.Until(() => grid.Selection.Active == new CellPosition(row, 2) && grid.Selection.CountCells() == 1);
            await run.ShowsItsScene(window);

            // The keys, and another program that gets the copy.
            run.User.Type(Key.Right);
            run.User.Type(Key.Down);
            await run.Until(() => grid.Selection.Active == new CellPosition(row + 1, 3));
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Until(() => run.User.Clipboard == string.Create(CultureInfo.InvariantCulture, $"{row + 1}.3"));
            run.User.Type(Key.End, KeyModifiers.Control);
            await run.Until(() => grid.Selection.Active == new CellPosition(999_999, 999));
            await run.ShowsItsScene(window);
            CheckRun.AreEqual(grid.ScrollPart.MaxOffset, grid.ScrollPart.Offset);

            PointF64 GetPlace(int row, int column)
            {
                var (place, origin) = (grid.GetBounds(new CellRange(row, column, 1, 1))!.Value, grid.GetPositionInWindow());
                return new PointF64(origin.X + ((place.Left + place.Right) / 2), origin.Y + ((place.Top + place.Bottom) / 2));
            }
        });
    }

    private static void WritesInCells(CheckOptions options)
    {
        var texts = new Dictionary<CellPosition, string> { [new(0, 0)] = "1", [new(1, 0)] = "2" };
        var source = CellSource.Create(1_000, 100, cell => texts.GetValueOrDefault(cell, ""), (cell, text) =>
        {
            texts[cell] = text;
            return null;
        });
        var bar = new TextArea { Name = "Cell", MinRows = 1, MaxRows = 2 };
        var grid = new CellGrid(source) { Name = "Sheet", EditBar = bar, History = new CellHistory() };
        CheckRun.Start(options, () => new Window("Cells") { Width = 460, Height = 320, Content = new VStack(bar, grid) }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                grid.Focus();
                grid.BeginEdit();
                await run.ShowsItsScene(window);
                CheckRun.AreEqual(true, grid.EndEdit(keeps: true));
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);

            // The first letter opens the cell, and is not lost.
            run.User.Click(window, GetPlace(3, 1));
            await run.Until(() => grid.Selection.Active == new CellPosition(3, 1));
            run.User.Type(Key.D7);
            await run.Until(() => grid.Editor?.Value is "7");
            run.User.Type(Key.D5);
            await run.Until(() => grid.Editor?.Value is "75");
            CheckRun.AreEqual("75", bar.Document.ToString());
            await run.ShowsItsScene(window);
            run.User.Type(Key.Enter);
            await run.Until(() => grid.Selection.Active == new CellPosition(4, 1));
            CheckRun.AreEqual("75", texts[new(3, 1)]);

            // The handle counts on, and Ctrl+Z takes it back.
            grid.Selection.Set(new CellRange(0, 0, 2, 1));
            await run.Settle();
            var bounds = grid.GetBounds(new CellRange(0, 0, 2, 1))!.Value;
            var origin = grid.GetPositionInWindow();
            run.User.Move(window, new PointF64(origin.X + bounds.Right, origin.Y + bounds.Bottom));
            run.User.Press(PointerButton.Left);
            run.User.Move(window, GetPlace(3, 0));
            run.User.Move(window, GetPlace(5, 0));
            await run.Until(() => grid.HandTarget is { RowCount: 6 });
            await run.ShowsItsScene(window);
            run.User.Release(PointerButton.Left);
            await run.Until(() => texts.GetValueOrDefault(new(5, 0)) == "6");
            run.User.Type(Key.Z, KeyModifiers.Control);
            await run.Until(() => texts.GetValueOrDefault(new(5, 0)) == "");

            // A cut and a paste through the clipboard of the system.
            run.User.Click(window, GetPlace(0, 0));
            await run.Until(() => grid.Selection.Last.IsOneCell);
            run.User.Type(Key.X, KeyModifiers.Control);
            await run.Until(() => grid.CutMark is not null && run.User.Clipboard == "1");
            run.User.Click(window, GetPlace(0, 2));
            await run.Until(() => grid.Selection.Active == new CellPosition(0, 2));
            run.User.Type(Key.V, KeyModifiers.Control);
            await run.Until(() => texts.GetValueOrDefault(new(0, 2)) == "1" && texts[new(0, 0)].Length == 0);
            await run.ShowsItsScene(window);

            PointF64 GetPlace(int row, int column)
            {
                var (place, origin) = (grid.GetBounds(new CellRange(row, column, 1, 1))!.Value, grid.GetPositionInWindow());
                return new PointF64(origin.X + ((place.Left + place.Right) / 2), origin.Y + ((place.Top + place.Bottom) / 2));
            }
        });
    }

    private static void UsesAGrid(CheckOptions options)
    {
        var items = new BindableList<Service>(Enumerable.Range(0, 1_000).Select(static i => new Service(i, string.Create(CultureInfo.InvariantCulture, $"service {i}"), i * 37 % 1000, i % 2 == 0)));
        var grid = new DataGrid<Service, int>(items, static item => item.Key)
        {
            Name = "Services",
            FrozenColumns = 1,
            Columns =
            {
                new TextColumn<Service>("Name", static item => item.Name) { Width = Track.Fixed(130), Write = (item, text) => items[items.IndexOf(item)] = item with { Name = text } },
                new NumberColumn<Service, int>("Memory", static item => item.Memory) { Unit = "MiB", Width = Track.Fixed(110) },
                new CheckColumn<Service>("Auto", static item => item.IsOn) { Width = Track.Fixed(80), Write = (item, value) => items[items.IndexOf(item)] = item with { IsOn = value } },
                new TextColumn<Service>("Note", static item => $"What is known of {item.Name}") { Width = Track.Fixed(260) },
            },
        };
        CheckRun.Start(options, () => new Window("Grid") { Width = 420, Height = 300, Content = grid }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                grid.Sorts.Add(new DataGridSort(grid.Columns[1], true));
                grid.ScrollPart.ScrollTo(new PointF64(100, 5_000), Motion.None);
                await run.ShowsItsScene(window);
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            var titles = Find<DataGridTitle>(grid);
            run.User.Click(titles.Single(static title => title.Column.Name == "Memory"));
            await run.Until(() => grid.Sorts is [{ IsDescending: false }]);
            await run.ShowsItsScene(window);

            // The seam is the last part of the title.
            var title = titles.Single(static title => title.Column.Name == "Memory");
            var (place, width) = (title.GetPositionInWindow(), title.Size.Width);
            run.User.Move(window, new PointF64(place.X + width - 3, place.Y + 10));
            run.User.Press(PointerButton.Left);
            run.User.Move(window, new PointF64(place.X + width - 3 + 20, place.Y + 10));
            run.User.Move(window, new PointF64(place.X + width - 3 + 40, place.Y + 10));
            run.User.Release(PointerButton.Left);
            await run.Until(() => Math.Abs(title.Size.Width - width - 40) <= 2);
            await run.ShowsItsScene(window);

            // To the side with Shift and the wheel, or with the keys where the system does not do it.
            run.User.Click(grid.Rows.Find(2)!);
            await run.Until(() => grid.CurrentIndex == 2);
            for (var i = 0; i < 3; i++)
            {
                run.User.Type(Key.Right);
            }

            await run.Until(() => grid.CurrentColumn?.Name == "Note" && grid.ScrollPart.Offset.X > 0);
            await run.ShowsItsScene(window);
            run.User.Wheel(6);
            await run.Until(() => grid.ScrollPart.Offset.Y > 0);
            await run.ShowsItsScene(window);

            // Somebody writes in a cell, and pastes with its menu, which has a window of its own.
            grid.ScrollPart.ScrollTo(default, Motion.None);
            await run.Settle();
            var row = grid.Rows.Find(1)!;
            var cell = new PointF64(row.GetPositionInWindow().X + 40, RealUser.GetCenter(row).Y);
            run.User.Click(window, cell);
            await Task.Delay(100);
            run.User.Click(PointerButton.Left);
            await run.Until(() => grid.IsEditing);
            await run.ShowsItsScene(window);
            run.User.Clipboard = "a new name";
            run.User.Click(PointerButton.Right);
            await run.Until(() => window.Layers.Count == 1);
            await run.Settle();
            CheckRun.IsTrue(grid.IsEditing);
            run.User.Click(Find<MenuItem>(window.Layers[0].Content).Single(static item => item.Command?.Text == "Paste"));
            await run.Until(() => window.Layers.Count == 0);
            CheckRun.IsTrue(grid.IsEditing);

            // The text comes from another program.
            await run.Until(() => Find<TextBox>(grid).Any(static field => field.Text.Contains("a new name", StringComparison.Ordinal)));
            run.User.Type(Key.Enter);
            await run.Until(() => !grid.IsEditing);
            CheckRun.IsTrue(items.Any(static item => item.Name.Contains("a new name", StringComparison.Ordinal)));
            await run.ShowsItsScene(window);
        });
    }

    private static void FollowsALog(CheckOptions options)
    {
        var document = new LogDocument();
        var log = new LogView(document) { Name = "Log" };
        CheckRun.Start(options, () => new Window("Log") { Width = 800, Height = 600, Content = log }, async (run, window) =>
        {
            var frames = AppInspector.Get(Application.Current).Frames;
            using (frames.Listen())
            {
                // 100,000 lines in a second, from another thread.
                var watch = System.Diagnostics.Stopwatch.StartNew();
                await Task.Run(() =>
                {
                    for (var i = 0; i < 100_000; i++)
                    {
                        document.Add(i % 50 == 0 ? LogSeverity.Warning : LogSeverity.Info, "build", $"Line {i} of what a program writes, \e[32mwith a color\e[0m");
                        while (i % 100 == 0 && watch.Elapsed.TotalMilliseconds < i / 100.0)
                        {
                            Thread.Sleep(1);
                        }
                    }
                });
                var statistics = frames.GetStatistics(window, watch.Elapsed);
                Console.WriteLine(string.Create(
                    CultureInfo.InvariantCulture,
                    $"         100,000 lines in {watch.Elapsed.TotalSeconds:0.00} s: {statistics.Frames} frames, {statistics.FramesWithoutRows} without all rows, update {statistics.UpdateTime.P50.TotalMilliseconds:0.0}/{statistics.UpdateTime.P95.TotalMilliseconds:0.0}, draw {statistics.DrawTime.P50.TotalMilliseconds:0.0}/{statistics.DrawTime.P95.TotalMilliseconds:0.0} ms"));
            }

            await run.Until(() => log.ItemCount == 100_000);
            await run.ShowsItsScene(window);
            CheckRun.IsTrue(log.IsFollowing && log.ScrollPart.Offset.Y == log.ScrollPart.MaxOffset.Y);
            if (!run.User.CanActivate)
            {
                return;
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            run.User.Move(window, new PointF64(300, 300));
            run.User.Wheel(-5);
            await run.Until(() => !log.IsFollowing);
            await run.Settle();
            var offset = log.ScrollPart.Offset.Y;
            document.Add("One more");
            await run.Until(() => log.NewLineCount > 0);
            CheckRun.AreEqual(offset, log.ScrollPart.Offset.Y);
            await run.ShowsItsScene(window);

            // What somebody selects with the pointer goes into the clipboard.
            run.User.Move(window, new PointF64(300, 200));
            run.User.Press(PointerButton.Left);
            run.User.Move(window, new PointF64(320, 230));
            run.User.Move(window, new PointF64(340, 260));
            run.User.Release(PointerButton.Left);
            await run.Until(() => log.GetSelectedText().Contains('\n'));
            await run.ShowsItsScene(window);
            var text = log.GetSelectedText();
            run.User.Type(Key.C, KeyModifiers.Control);
            await run.Settle();
            CheckRun.AreEqual(text, run.User.Clipboard);
            run.User.Type(Key.End);
            await run.Until(() => log.IsFollowing && log.NewLineCount == 0);
            await run.ShowsItsScene(window);
        });
    }

    /// <summary>Drags the thumb of the bar. More than the bar has room for goes to the end.</summary>
    private static async Task DragBar(CheckRun run, Window window, ScrollViewer viewer, double way)
    {
        await run.Settle();
        var bar = viewer.VerticalBar!;
        var top = viewer.GetPositionInWindow().Y;

        // The thumb is where the content is, and is not smaller than its middle here.
        var part = viewer.MaxOffset.Y > 0 ? viewer.Offset.Y / viewer.MaxOffset.Y : 0;
        var start = new PointF64(GetBar(viewer).X, top + 12 + (part * (bar.Size.Height - 24)));
        run.User.Move(window, start);
        run.User.Press(PointerButton.Left);
        for (var i = 1; i <= 5; i++)
        {
            run.User.Move(window, new PointF64(start.X, start.Y + (way < 0 ? way * i * 2 : way * i / 5)));
            await Task.Delay(10);
        }

        run.User.Release(PointerButton.Left);
        await run.Settle();
    }

    /// <summary>Gets a place on the thumb of a viewer at its start. The last 5 units at the side of a window change its size.</summary>
    private static PointF64 GetBar(ScrollViewer viewer)
    {
        var position = viewer.GetPositionInWindow();
        return new PointF64(position.X + viewer.Size.Width - 8, position.Y + 12);
    }

    private static List<T> Find<T>(Visual visual)
        where T : Visual
    {
        var found = new List<T>();
        Add(visual);
        return found;

        void Add(Visual visual)
        {
            if (visual is T match)
            {
                found.Add(match);
            }

            foreach (var child in visual.UntrackedChildren)
            {
                Add(child);
            }
        }
    }

    private sealed record Service(int Key, string Name, int Memory, bool IsOn);
}
