// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>What the user drags between windows, and from another program. <c>eng/windows/drag-source.py</c> is this program.</summary>
internal static class DragChecks
{
    // Where the first window is, and the other one or the other program beside it. With Wayland, the compositor puts them there.
    private const int Left = 100, Top = 75, Beside = 800;

    public static (string Name, Action<CheckOptions> Run)[] All { get; } =
    [
        ("drag-files", static options => TakesFromAnotherProgram(options, "files", ["/tmp/a b.txt", "/tmp/é.txt"])),
        ("drag-text", static options => TakesFromAnotherProgram(options, "text", ["First line", "Second line"])),
        ("drag-windows", DragsBetweenWindows),
        ("drag-rows", MovesARow),
        ("drag-tree", MovesAnItemIntoAnother),
        ("drag-box", SelectsWithARectangle),
        ("window-on-top", FindsTheWindowOnTop),
    ];

    private static void TakesFromAnotherProgram(CheckOptions options, string kind, string[] values)
    {
        var said = new List<string>();
        CheckRun.Start(options, () => Create("Target", CreateTarget(said)), async (run, window) =>
        {
            RequireLinux(run);
            await Place(run, window, Left);
            using var other = await Source.Start(run, Left + Beside, kind, values);
            var from = new PointF64(Beside + 50, 50);
            var target = RealUser.GetCenter(window.Content!);

            // It goes over the window, and out again. This is no drop.
            await Drag(run, window, from, target);
            await run.Until(() => said.Count > 0);
            await Move(run, window, target, from);
            run.User.Release(PointerButton.Left);
            await run.Until(() => other.Ends == 1);
            await run.Settle();
            CheckRun.IsTrue(said.TrueForAll(static text => text == "over"), string.Join(", ", said));

            // Two presses that are too close are a double click for the other program, and no drag.
            await Task.Delay(500);
            said.Clear();
            await Drag(run, window, from, target);
            await run.Until(() => said.Count > 0);
            run.User.Release(PointerButton.Left);
            await run.Until(() => said.Exists(static text => text != "over"));
            await run.Until(() => other.Ends == 2);
            await run.Settle();
            CheckRun.AreEqual(1, said.Count(static text => text != "over"));
            CheckRun.AreEqual(kind == "files" ? "files a b.txt|é.txt" : "text First line|Second line", said.Single(static text => text != "over"));
            await run.ShowsItsScene(window);
        });
    }

    private static void DragsBetweenWindows(CheckOptions options)
    {
        var said = new List<string>();
        CheckRun.Start(options, () => Create("Source", new Plate(new TextBlock("Source")) { Width = 200, Height = 100 }.Drag(() => new DragData("text") { Ended = effect => said.Add($"ended {effect}") })), async (run, window) =>
        {
            RequireLinux(run);
            if (run.Platform.Driver == "wayland")
            {
                throw new CheckSkippedException("With Wayland a drag stays in its window.");
            }

            await Place(run, window, Left);
            var other = Create("Target", CreateTarget(said));
            window.Application!.Show(other);
            await run.UntilFirstDrawn(() => run.Platform.GetFrames(other) > 0);
            await Place(run, other, Left + 500);
            var from = RealUser.GetCenter(window.Content!);
            var to = new PointF64(500 + RealUser.GetCenter(other.Content!).X, RealUser.GetCenter(other.Content!).Y);

            await Drag(run, window, from, to);
            await run.Until(() => said.Contains("over"));
            await run.ShowsItsScene(other);
            run.User.Release(PointerButton.Left);
            await run.Until(() => said.Exists(static text => text.StartsWith("ended", StringComparison.Ordinal)));
            CheckRun.AreEqual("text text", said.Single(static text => text.StartsWith("text", StringComparison.Ordinal)));
            CheckRun.AreEqual("ended Move", said[^1]);

            // Another program covers the place, so the window below it takes nothing.
            said.Clear();
            using var cover = await Source.Start(run, Left + (int)to.X - 50, "text", ["-"], Top + (int)to.Y - 50);
            await run.Settle();
            await Drag(run, window, from, to);
            run.User.Release(PointerButton.Left);
            await run.Until(() => said.Exists(static text => text.StartsWith("ended", StringComparison.Ordinal)));
            CheckRun.AreEqual("ended None", said[^1]);
            CheckRun.IsTrue(!said.Exists(static text => text.StartsWith("text", StringComparison.Ordinal)));
        });
    }

    /// <summary>A row goes to a place that can only be seen after the list has scrolled below the pointer.</summary>
    private static void SelectsWithARectangle(CheckOptions options)
    {
        var tiles = new TileView<int, int>(new BindableList<int>(Enumerable.Range(0, 300)), static item => item)
            { ItemContent = static (item, _) => new TextBlock(() => $"Tile {item.Value}") { Height = 40 }, TileWidth = 80, Spacing = 12, Width = 300, Height = 200, SelectionMode = SelectionMode.Several }.DragItems(static items => new DragData(string.Join(' ', items)));
        CheckRun.Start(options, () => Create("Tiles", tiles), async (run, window) =>
        {
            RequireLinux(run);
            await Place(run, window, Left);
            var (origin, viewport, first) = (tiles.ScrollPart.GetPositionInWindow(), tiles.ScrollPart.Viewport, tiles.Rows.GetBounds(0));

            // From the room between the first two, down to the edge, where it scrolls, and back to the middle.
            var from = new PointF64(origin.X + first.Right + 6, origin.Y + first.Center.Y);
            var edge = new PointF64(from.X + 40, origin.Y + viewport.Bottom - 4);
            await Drag(run, window, from, edge);
            await run.Until(() => tiles.ScrollPart.Offset.Y > 400);
            await Move(run, window, edge, new PointF64(edge.X, origin.Y + (viewport.Height / 2)));
            await run.Settle();
            CheckRun.IsTrue(tiles.Rows.Frame is not null, "The user sees the rectangle.");
            await run.ShowsItsScene(window);
            run.User.Release(PointerButton.Left);
            await run.Until(() => tiles.Rows.Frame is null);
            var columns = tiles.Rows.GetLine(0).Last + 1;
            var keys = tiles.Selection.Keys.Order().ToArray();
            CheckRun.IsTrue(keys.Length > 5, $"{keys.Length}");
            CheckRun.AreEqual(string.Join(' ', Enumerable.Range(0, keys.Length).Select(line => (line * columns) + 1)), string.Join(' ', keys));

            // Escape goes back, and the button that goes up later does nothing.
            await Task.Delay(500);
            var place = tiles.ScrollPart.Offset.Y;
            var gap = new PointF64(from.X, origin.Y + (viewport.Height / 2));
            await Drag(run, window, gap, new PointF64(origin.X + 20, gap.Y + 20));
            await run.Until(() => tiles.Rows.Frame is not null);
            run.User.Type(Key.Escape);
            await run.Until(() => tiles.Rows.Frame is null);
            run.User.Release(PointerButton.Left);
            await run.Settle();
            CheckRun.AreEqual(string.Join(' ', keys), string.Join(' ', tiles.Selection.Keys.Order()));
            CheckRun.AreEqual(place, tiles.ScrollPart.Offset.Y);
        });
    }

    /// <summary>An item of a tree goes between two others on another level, and into a closed one that opens when the pointer rests over it.</summary>
    private static void MovesAnItemIntoAnother(CheckOptions options)
    {
        const double Height = 28;
        var water = new Node("Water", new Node("Front"), new Node("Back"));
        var items = new BindableList<Node> { new("Boat"), water, new("Sky", new Node("Moon")) };
        var tree = new TreeView<Node, Node>(items, static item => item, static item => item.Items) { ItemText = static item => item.Name, RowHeight = Height, Width = 220, Height = 220 }.CanMoveItems();
        tree.Expanded.Add(water);
        CheckRun.Start(options, () => Create("Tree", tree), async (run, window) =>
        {
            RequireLinux(run);
            await Place(run, window, Left);
            await Drag(run, window, At(.5), At(3.1));
            await run.Settle();
            await run.ShowsItsScene(window);
            run.User.Release(PointerButton.Left);
            await run.Until(() => Say(items) == "Water[Front Boat Back] Sky[Moon]");

            // Two presses that are too close are a double click.
            await Task.Delay(500);
            await Drag(run, window, At(2.5), At(4.5));
            await run.Until(() => tree.Expanded.Contains(items[1]));
            await Move(run, window, At(4.5), At(5.1));
            await run.Settle();
            run.User.Release(PointerButton.Left);
            await run.Until(() => Say(items) == "Water[Front Back] Sky[Boat Moon]");
            await run.ShowsItsScene(window);
        });

        PointF64 At(double row)
        {
            var origin = tree.Rows.GetPositionInWindow();
            return new PointF64(origin.X + 90, origin.Y + tree.Rows.Padding.Top + (row * Height));
        }

        static string Say(BindableList<Node> items) => string.Join(' ', items.Select(static item => item.Items.Count > 0 ? $"{item.Name}[{Say(item.Items)}]" : item.Name));
    }

    private static void MovesARow(CheckOptions options)
    {
        const double Height = 24;
        var items = new BindableList<int>(Enumerable.Range(0, 200));
        var list = new ListView<int, int>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"Item {item.Value}"), RowHeight = Height, Width = 200, Height = 144 }.CanMoveItems();
        CheckRun.Start(options, () => Create("Rows", list), async (run, window) =>
        {
            RequireLinux(run);
            await Place(run, window, Left);
            var origin = list.ScrollPart.GetPositionInWindow();
            var viewport = list.ScrollPart.Viewport;
            var from = new PointF64(origin.X + 60, origin.Y + (2.5 * Height));
            var edge = new PointF64(from.X, origin.Y + viewport.Bottom - 4);
            await Drag(run, window, from, edge);
            await run.Until(() => list.ScrollPart.Offset.Y > 20 * Height);
            await Move(run, window, edge, new PointF64(from.X, origin.Y + (viewport.Height / 2)));
            await run.Settle();
            await run.ShowsItsScene(window);
            run.User.Release(PointerButton.Left);
            await run.Until(() => items[2] != 2);
            var place = items.IndexOf(2);
            CheckRun.IsTrue(place > 20, $"{place}");
            var seen = (place * Height) - list.ScrollPart.Offset.Y;
            CheckRun.IsTrue(seen >= 0 && seen < viewport.Height, $"{seen}");
        });
    }

    /// <summary>What lies below the pointer while something is dragged. No user moves a pointer here.</summary>
    private static void FindsTheWindowOnTop(CheckOptions options)
    {
        CheckRun.Start(options, () => Create("First", new ZStack()), async (run, window) =>
        {
            if (run.Platform.Driver is not ("x11" or "cocoa"))
            {
                throw new CheckSkippedException("No application knows here where its windows are.");
            }

            var other = Create("Second", new ZStack());
            window.Application!.Show(other);
            await run.UntilFirstDrawn(() => run.Platform.GetFrames(other) > 0);
            await Place(run, window, Left);
            await Place(run, other, Left + 200);
            other.Activate();
            await run.Settle();

            // The second one covers 100 units of the first one.
            var inside = new PointF64(50, 100);
            if (await Find(window, inside) is (null, _))
            {
                throw new CheckSkippedException("The screen is locked, and nothing of the application is on top.");
            }

            CheckRun.AreEqual((window, inside), await Find(window, inside));
            CheckRun.AreEqual((other, new PointF64(50, 100)), await Find(window, new PointF64(250, 100)));
            CheckRun.AreEqual((other, new PointF64(250, 100)), await Find(window, new PointF64(450, 100)));
            CheckRun.AreEqual((window, new PointF64(150, 100)), await Find(other, new PointF64(-50, 100)));
            CheckRun.AreEqual(null, (await Find(window, new PointF64(50, 600))).Window);

            Task<(Window? Window, PointF64 Place)> Find(Window from, PointF64 position) => run.Platform.Do(() =>
            {
                var found = run.Platform.Get(from).FindWindow(position, out var place);
                return (ReferenceEquals(found, run.Platform.Get(window)) ? window : ReferenceEquals(found, run.Platform.Get(other)) ? other : null, place);
            });
        });
    }

    private static Window Create(string title, Visual content) => new(title) { Width = 300, Height = 200, Content = content };

    private static ZStack CreateTarget(List<string> said) => new ZStack { Width = 300, Height = 200 }
        .Drop((DropEvent _, FileList? _) => said.Add("over"), (DropEvent _, FileList files) => said.Add($"files {string.Join('|', files.Select(static file => file.Name))}"))
        .Drop((DropEvent _, string? _) => said.Add("over"), (DropEvent _, string text) => said.Add($"text {text.Replace('\n', '|')}"));

    private static void RequireLinux(CheckRun run)
    {
        if (run.Platform.Driver == "wayland" ? Environment.GetEnvironmentVariable("CHECK_PLACE") is null : run.Platform.Driver != "x11")
        {
            throw new CheckSkippedException("No program can drag something here.");
        }
    }

    private static async Task Place(CheckRun run, Window window, int left)
    {
        if (run.Platform.Driver is "x11" or "cocoa")
        {
            var handle = run.Platform.Get(window).Inner.NativeWindow;
            await run.Platform.Do(() => (bool)SDL_SetWindowPosition(handle, left, Top));
            await run.Settle();
        }
    }

    private static async Task Drag(CheckRun run, Window window, PointF64 from, PointF64 to)
    {
        run.User.Move(window, from);
        run.User.Press(PointerButton.Left);
        await Move(run, window, from, to);
    }

    /// <summary>Moves as a hand does. A program begins a drag only after a few moves, and needs time to answer another one.</summary>
    private static async Task Move(CheckRun run, Window window, PointF64 from, PointF64 to)
    {
        const int steps = 12;
        for (var i = 1; i <= steps; i++)
        {
            run.User.Move(window, new PointF64(from.X + ((to.X - from.X) * i / steps), from.Y + ((to.Y - from.Y) * i / steps)));
            await Task.Delay(20);
        }
    }

    private sealed class Node(string name, params Node[] items)
    {
        public string Name => name;

        public BindableList<Node> Items { get; } = [.. items];
    }

    /// <summary>The other program.</summary>
    private sealed class Source : IDisposable
    {
        private readonly Process _process;
        private int _ends;
        private volatile bool _isShown;

        private Source(ProcessStartInfo info)
        {
            _process = Process.Start(info)!;
            _process.OutputDataReceived += (_, e) =>
            {
                _isShown |= e.Data == "shown";
                if (e.Data?.StartsWith("ended", StringComparison.Ordinal) == true)
                {
                    Interlocked.Increment(ref _ends);
                }
            };
            _process.BeginOutputReadLine();
        }

        /// <summary>Gets how many drags have ended.</summary>
        public int Ends => Volatile.Read(ref _ends);

        public static async Task<Source> Start(CheckRun run, int left, string kind, string[] values, int top = Top)
        {
            var script = FindScript("drag-source.py");
            var info = new ProcessStartInfo("python3") { RedirectStandardOutput = true };
            foreach (var argument in (string[])[script, $"{left}", $"{top}", kind, .. values])
            {
                info.ArgumentList.Add(argument);
            }

            var source = new Source(info);
            try
            {
                await run.UntilFirstDrawn(() => source._isShown);
                await run.Settle();
                return source;
            }
            catch
            {
                source.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            _process.Kill();
            _process.WaitForExit();
            _process.Dispose();
        }
    }

    /// <summary>Finds a program of <c>eng/windows</c> that plays something for a check.</summary>
    internal static string FindScript(string name)
    {
        for (var folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            var script = Path.Combine(folder, "eng", "windows", name);
            if (File.Exists(script))
            {
                return script;
            }
        }

        throw new CheckSkippedException($"The program {name} is not here.");
    }
}
