// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using XenoAtom.CommandLine;
using XenoAtom.UI;
using XenoAtom.UI.Benchmarks;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using CliCommand = XenoAtom.CommandLine.Command;

// Measures what a change costs, with both threads of an app on one. "Update" is the time in which the UI thread measures, arranges and records. "Frame" is the time of the window
// thread, which draws into a recorder here and not into a window. "All" has both, and the write of the value and the scene between them.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var heapKind = 0;

var commandApp = new CommandApp("XenoAtom.UI.Benchmarks", "Measure what changes cost")
{
    new CommandUsage("Usage: {NAME} [options] [<command>]"),
    "Without a command it runs memory and form, and measures changes in a window with 10,000 visuals.",
    "",
    "Options:",
    new HelpOption(),
    "",
    "Commands:",
    new CliCommand("heap", "Fill a window with one kind of visual and wait, for a tool that looks at the heap")
    {
        new CommandUsage(),
        new HelpOption(),
        { "<kind>", "Number of the kind, in the order of the command memory", (int v) => heapKind = v, Validate.Range(0, Memory.KindCount - 1) },
        (_, _) => RunHeader(() => Memory.Wait(heapKind))
    },
    new CliCommand("memory", "Measure memory usage") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Memory.Run) },
    new CliCommand("form", "Measure form opening time") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Opening.Run) },
    new CliCommand("log", "Measure change-log overhead") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Log.Run) },
    new CliCommand("lists", "Measure virtualized list scrolling")
    {
        new CommandUsage(),
        new HelpOption(),
        new CliCommand("pixels", "Measure list scrolling with pixel rendering") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Lists.RunPixels) },
        (_, _) => RunHeader(Lists.Run)
    },
    new CliCommand("grids", "Measure a grid with a million rows and a thousand columns") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Grids.Run) },
    new CliCommand("cell-grid", "Measure a sheet with a million rows and a thousand columns") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Grids.RunCellGrid) },
    new CliCommand("cell-axes", "Measure the rows of a sheet: finding, inserting, and merged cells") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(CellAxes.Run) },
    new CliCommand("arranging", "Measure a grid that sorts and filters a million rows, and changes of sorted rows") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Grids.RunArranging) },
    new CliCommand("open-trees", "Measure a tree with up to a million open rows") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(OpenTrees.Run) },
    new CliCommand("texts", "Measure text layout and rendering") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Texts.Run) },
    new CliCommand("highlighting", "Measure code coloring and edits with Tint") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Highlighting.Run) },
    new CliCommand("editor", "Measure document editor operations") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Editors.Run) },
    new CliCommand("trees", "Measure tree view operations") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Trees.Run) },
    new CliCommand("colors", "Measure color panel operations") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(ColorPanels.Run) },
    new CliCommand("charts", "Measure chart operations") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Charts.Run) },
    new CliCommand("docks", "Measure dock layout operations")
    {
        new CommandUsage(),
        new HelpOption(),
        new CliCommand("drag", "Measure dock dragging") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Docks.RunDrag) },
        (_, _) => RunHeader(Docks.Run)
    },
    new CliCommand("pages", "Measure page switching") { new CommandUsage(), new HelpOption(), (_, _) => RunHeader(Pages.Run) },
    (_, _) => RunHeader(RunDefaultSuite)
};

return await commandApp.RunAsync(args).ConfigureAwait(false);

static ValueTask<int> RunHeader(Action run)
{
    Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}");
    Console.WriteLine();
    run();
    return ValueTask.FromResult(0);
}

static void RunDefaultSuite()
{
    Memory.Run();
    Console.WriteLine();
    Opening.Run();
    Console.WriteLine();
    Console.WriteLine($"| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
    Console.WriteLine($"| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");

    Benchmark.Run("One text of 10,000 visuals, same size", 5000, static () =>
    {
        var value = new State<int>(100);
        var rows = Enumerable.Range(0, 1000).Select(row => new HStack([.. Enumerable.Range(0, 9).Select(column => row == 500 && column == 4
            ? new TextBlock(() => $"{value.Value}") { Width = 40 }
            : new TextBlock($"{(row * column) % 900}") { Width = 40 })]));
        return (new VStack([.. rows]), _ => value.Value = 100 + ((value.Value + 1) % 800));
    });

    Benchmark.Run("One text of 10,000 visuals, another height", 1000, static () =>
    {
        var probe = new TextBlock("1");
        var rows = Enumerable.Range(0, 1000).Select(row => new HStack([.. Enumerable.Range(0, 9).Select(column => row == 500 && column == 4
            ? probe
            : new TextBlock($"{(row * column) % 900}") { Width = 40 })]));
        var i = 0;
        return (new VStack([.. rows]), _ => probe.MinHeight = 20 + (++i % 2));
    });

    Benchmark.Run("Another width of the window, 10,000 visuals", 200, static () => CreateRows(static (app, i) => app.Resize(new SizeF64(700 + (i % 50), 600))));

    Benchmark.Run("Another theme, 10,000 visuals", 100, static () => CreateRows(static (app, i) => app.Application.Use(i % 2 == 0 ? Theme.Aubade : Theme.Nocturne)));

    Benchmark.Run("1,000 rows come and go", 50, static () =>
    {
        var rows = new BindableList<int>();
        return (new ForEach<int, int>(rows, static item => item, static item => new HStack(new TextBlock($"{item.Value}"), new Button("Stop")).Spacing(8)), app =>
        {
            // Two frames, so "Update" and "Frame" are for one of them.
            rows.AddRange(Enumerable.Range(0, 1000));
            app.Turn();
            rows.Clear();
        });
    });

    Benchmark.Run("One row of 1,000 moves", 1000, static () =>
    {
        var rows = new BindableList<int>(Enumerable.Range(0, 1000));
        return (new ForEach<int, int>(rows, static item => item, static item => new HStack(new TextBlock($"{item.Value}"), new Button("Stop")).Spacing(8)), _ => rows.Move(0, 999));
    });

    // What it costs to look: the same two changes without and with the change log.
    foreach (var listens in new[] { false, true })
    {
        var with = listens ? ", with the change log" : "";
        Benchmark.Run($"Another color of one text{with}", 10000, () =>
        {
            var text = new TextBlock("Save");
            var i = 0;
            return (new VStack(text, new Button("Go")), Listen(listens, _ => text.Color = ++i % 2 == 0 ? ThemeColor.Ink : ThemeColor.InkSoft));
        });
        Benchmark.Run($"Another number in one text{with}", 10000, () =>
        {
            var value = new State<int>(100);
            return (new VStack(new TextBlock(() => $"{value.Value}"), new Button("Go")), Listen(listens, _ => value.Value = 100 + ((value.Value + 1) % 800)));
        });
    }

    Benchmark.Run("200 rows change their order, 1 + 20 frames", 200, static () =>
    {
        // All of them are in the window. "Update" is once, and "Frame" is each of the frames.
        var rows = new BindableList<int>(Enumerable.Range(0, 200));
        return (new ForEach<int, int>(rows, static item => item, static item => new TextBlock($"{item.Value}") { Height = 3 }.Animate(Motion.Quarter)), app =>
        {
            for (var i = 0; i < 199; i++)
            {
                rows.Move(199, i);
            }

            app.Turn();
            app.Tick(20);
        });
    });

    Benchmark.Run("A value in a scope", 10000, static () =>
    {
        var (history, step) = (new LiveHistory(TimeSpan.FromMilliseconds(200), 60), 0);
        history.Fill([.. Enumerable.Range(-60, 60).Select(GetLoad)]);
        return (new VStack(CreateScope(history)), app =>
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(200));
            history.Add(GetLoad(step++));
        });
    });

    Benchmark.Run("A value in a scope, 1 + 12 frames", 10000, static () =>
    {
        // "Update" is once, and "Frame" is each of the frames in which the curve moves.
        var (history, step) = (new LiveHistory(TimeSpan.FromMilliseconds(200), 60), 0);
        history.Fill([.. Enumerable.Range(-60, 60).Select(GetLoad)]);
        return (new VStack(CreateScope(history)), app =>
        {
            history.Add(GetLoad(step++));
            app.Turn();
            for (var i = 0; i < 12; i++)
            {
                app.Clock.Advance(TimeSpan.FromMilliseconds(200 / 12d));
                app.Tick(1);
            }
        });
    });

    Benchmark.Run("A value in each of 50 sparklines", 1000, static () =>
    {
        var histories = Enumerable.Range(0, 50).Select(static _ => new LiveHistory(TimeSpan.FromSeconds(1), 40)).ToArray();
        var step = 0;
        for (var i = 0; i < histories.Length; i++)
        {
            histories[i].Fill([.. Enumerable.Range(-40, 40).Select(value => GetLoad(value + (i * 7)))]);
        }

        return (new WrapStack([.. histories.Select(static history => new Sparkline { Minimum = 0, Maximum = 100, Width = 96, History = history })]) { Spacing = 4 }, app =>
        {
            app.Clock.Advance(TimeSpan.FromSeconds(1));
            step++;
            for (var i = 0; i < histories.Length; i++)
            {
                histories[i].Add(GetLoad(step + (i * 7)));
            }
        });
    });
}

static Action<BenchmarkApplication> Listen(bool listens, Action<BenchmarkApplication> change)
{
    IDisposable? listening = null;
    return app =>
    {
        listening ??= listens ? AppInspector.Get(app.Application).Changes.Listen() : null;
        change(app);
    };
}

static Scope CreateScope(LiveHistory history) => new() { Maximum = 100, History = history, Width = 360, Height = 96 };

static double GetLoad(int step) => 48 + (26 * Math.Sin(step / 9d)) + (12 * Math.Sin(step * .7)) + (6 * Math.Sin(step * 1.9));

static (Visual, Action<BenchmarkApplication>) CreateRows(Action<BenchmarkApplication, int> change)
{
    var rows = Enumerable.Range(0, 1000).Select(static row => new HStack([.. Enumerable.Range(0, 7).Select(column => new TextBlock($"{row * column}")), new Button("Stop")]).Spacing(4));
    var i = 0;
    return (new VStack([.. rows]), app => change(app, i++));
}

namespace XenoAtom.UI.Benchmarks
{
    /// <summary>An application with one window, whose two threads take turns on this one.</summary>
    internal sealed class BenchmarkApplication : IDisposable
    {
        private readonly BenchmarkPlatform _platform;
        private readonly ApplicationRunner _runner;

        public BenchmarkApplication(Window window, bool drawsPixels = false, PlatformFeatures features = default)
        {
            _platform = new BenchmarkPlatform(drawsPixels, features);
            Window = window;
            _runner = new ApplicationRunner(_platform, new ApplicationInfo { TimeProvider = Clock }, () => window);
            Application = Application.Current;
            Turn();
        }

        public Application Application { get; }

        public BenchmarkClock Clock { get; } = new();

        public Window Window { get; }

        public void Resize(SizeF64 size) => _platform.Resize(size);

        public void Input(in InputEvent input) => _platform.Input(input);

        /// <summary>Shows more frames of what moves, one directly after the other.</summary>
        public void Tick(int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (!_platform.Tick())
                {
                    throw new InvalidOperationException("Nothing moves.");
                }

                Turn();
            }
        }

        /// <summary>Shows a value that another thread has written. It can wait for the next frame.</summary>
        public void Show()
        {
            Turn();
            if (_platform.Tick())
            {
                Turn();
            }
        }

        /// <summary>Gets whether there is something to do now.</summary>
        public bool HasWork => _platform.HasWork;

        public void Turn()
        {
            do
            {
                _runner.Turn();
            }
            while (_platform.HasWork);
        }

        /// <summary>One turn of the app, also when another thread wants the next one already.</summary>
        public void TurnOnce() => _runner.Turn();

        public void Dispose() => _runner.Dispose();
    }

    /// <summary>The clock of the system, for which somebody does not have to wait.</summary>
    internal sealed class BenchmarkClock : TimeProvider
    {
        private long _skipped;

        public override long GetTimestamp() => base.GetTimestamp() + _skipped;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Stopwatch.GetElapsedTime(0, _skipped);

        public void Advance(TimeSpan time) => _skipped += (long)(time.TotalSeconds * TimestampFrequency);
    }

    /// <summary>Does the same change again and again.</summary>
    internal static class Benchmark
    {
        public static void Run(string name, int count, Func<(Visual Content, Action<BenchmarkApplication> Change)> create) => Run(name, count, new SizeF64(800, 600), create);

        /// <param name="name">What changes.</param>
        /// <param name="count">How often.</param>
        /// <param name="size">The size of the window.</param>
        /// <param name="create">Makes the content and the change.</param>
        /// <param name="drawsPixels">Whether each frame is drawn with the CPU.</param>
        /// <param name="features">What the window system can do.</param>
        public static void Run(string name, int count, SizeF64 size, Func<(Visual Content, Action<BenchmarkApplication> Change)> create, bool drawsPixels = false, PlatformFeatures features = default)
        {
            var (content, change) = create();
            using var app = new BenchmarkApplication(new Window("Benchmark") { Width = size.Width, Height = size.Height, Content = content }, drawsPixels, features);
            var times = new double[count];
            for (var i = 0; i < (count / 5) + 10; i++)
            {
                change(app);
                app.Turn();
            }

            GC.Collect();
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < count; i++)
            {
                var start = Stopwatch.GetTimestamp();
                change(app);
                app.Turn();
                times[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            }

            allocated = (GC.GetAllocatedBytesForCurrentThread() - allocated) / count;
            Array.Sort(times);

            // In a pass of its own, because who listens costs something too.
            var log = AppInspector.Get(app.Application).Frames;
            using var listener = log.Listen();
            for (var i = 0; i < Math.Min(count, 900); i++)
            {
                change(app);
                app.Turn();
            }

            var statistics = log.GetStatistics(app.Window, TimeSpan.FromHours(1));
            var (layout, frame) = (statistics.UpdateTime, statistics.FrameTime);
            Console.WriteLine($"| {name} | {layout.P50.TotalMicroseconds:N1} µs | {layout.P99.TotalMicroseconds:N1} µs | {frame.P50.TotalMicroseconds:N1} µs | {times[count / 2]:N1} µs | {times[count * 99 / 100]:N1} µs | {allocated:N0} bytes | {count:N0} |");
        }
    }
}
