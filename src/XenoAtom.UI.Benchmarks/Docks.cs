// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Benchmarks;

/// <summary>
/// What an IDE with many panes costs against one with a few: until its first frame, when another document opens, when a pane goes somewhere else as the preview of a drag does it, and when a
/// seam moves. The panes have one text there, so this is the docking alone. A drag is measured with ten panes that have an editor, once with small texts and once with 100 MB in the largest.
/// </summary>
internal static class Docks
{
    private static readonly SizeF64 s_size = new(1500, 900);

    private static readonly (string Name, int Documents, int Tools, int Windows)[] s_kinds =
    [
        ("1 document", 1, 0, 0),
        ("4 documents, 4 tools", 4, 4, 0),
        ("300 documents, 40 tools", 300, 40, 0),
        ("300 documents, 40 tools, 6 windows", 300, 40, 5),
    ];

    public static void Run()
    {
        Console.WriteLine("| An app with a layout starts | The first time | Later, median | Panes made |");
        Console.WriteLine("| :--- | ---: | ---: | ---: |");

        // The first start of a process also has what every app needs once.
        Start("1 document, the first in the process", 1, 0, 0);
        foreach (var (name, documents, tools, windows) in s_kinds)
        {
            Start(name, documents, tools, windows);
        }

        Console.WriteLine();
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var (name, documents, tools, windows) in s_kinds[1..])
        {
            Change($"{name}: another document opens", documents, tools, windows, static (dock, step) => dock.Layout = dock.Layout.Activate(step % 2 == 0 ? "0.cs" : "1.cs"));
            Change($"{name}: a pane goes to another group", documents, tools, windows, static (dock, step) => dock.Layout = dock.Layout.Move("tool 0", DockPlace.With(step % 2 == 0 ? "tool 1" : "0.cs")));
            Change($"{name}: a pane goes beside another group", documents, tools, windows, static (dock, step) => dock.Layout = step % 2 == 0 ? dock.Layout.Move("tool 0", DockPlace.Beside("0.cs", DockSide.Right)) : dock.Layout.Move("tool 0", DockPlace.With("tool 1")));
            Change($"{name}: the width of a side", documents, tools, windows, static (dock, step) => dock.Layout = dock.Layout.WithTools(DockSide.Left, dock.Layout[DockSide.Left]!.Content, 240 + (step % 60)));
        }
    }

    /// <summary>What a move of the pointer costs while it holds a tool, until all is ready for the window.</summary>
    public static void RunDrag() => Texts.WithFile(static path =>
    {
        var large = Texts.ReadAsync(path).GetAwaiter().GetResult();
        var small = new TextContent(new TextSnapshot(string.Concat(Enumerable.Repeat("    var total = items.Sum(item => item.Price * item.Count);\n", 200))), large.Format);
        Console.WriteLine("| A drag with ten panes | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var (name, content) in new[] { ("small texts", small), ("100 MB in one", large) })
        {
            // The middle of the group stays the place, and then it is the one side of the group and the other one.
            Drag($"{name}: the pointer moves over one place", content, small, 2000, static step => new PointF64(700 + (step % 40), 400 + (step % 30)));
            Drag($"{name}: the place changes with each move", content, small, 500, static step => new PointF64(step % 2 == 0 ? 300 : 1180, 400));
        }
    });

    private static void Drag(string name, TextContent first, TextContent others, int count, Func<int, PointF64> move) => Benchmark.Run(name, count, s_size, () =>
    {
        var step = 0;
        var dock = new DockView(key => new DockPane(key.Name, () => new CodeEditor(new TextDocument(key.Name == "0.cs" ? first : others)) { WrapsLines = true }) { IsDocument = key.Name.EndsWith(".cs", StringComparison.Ordinal) })
        {
            Layout = CreateLayout(1, 9, 0),
        };
        return (dock, app =>
        {
            if (step == 0)
            {
                // A drop first, or nobody would see that the pointer holds nothing.
                var before = dock.Layout;
                Lift();
                Send(InputEventKind.PointerMoved, move(0), PointerButtons.Left);
                Send(InputEventKind.PointerReleased, move(0), PointerButtons.None);
                if (dock.Layout.Equals(before))
                {
                    throw new InvalidOperationException("The pointer holds no tab.");
                }

                dock.Layout = before;
                app.Turn();
                Lift();
            }

            app.Input(new InputEvent { Kind = InputEventKind.PointerMoved, Position = move(step++), HeldButtons = PointerButtons.Left });

            void Lift()
            {
                // The first tab of the tools at the left. This window system draws the title itself.
                var tab = new PointF64(30, 14);
                Send(InputEventKind.PointerMoved, tab, PointerButtons.None);
                Send(InputEventKind.PointerPressed, tab, PointerButtons.Left);
                Send(InputEventKind.PointerMoved, tab + new SizeF64(8, 40), PointerButtons.Left);
            }

            void Send(InputEventKind kind, PointF64 position, PointerButtons held)
            {
                app.Input(new InputEvent { Kind = kind, Position = position, HeldButtons = held, Button = PointerButton.Left });
                app.Turn();
            }
        });
    });

    private static void Start(string name, int documents, int tools, int windows)
    {
        const int Times = 30;
        var (all, made) = (new double[Times], 0);
        for (var i = 0; i < Times; i++)
        {
            made = 0;
            var layout = CreateLayout(documents, tools, windows);
            GC.Collect();
            var start = Stopwatch.GetTimestamp();
            using var app = new BenchmarkApplication(new Window("Benchmark") { Width = s_size.Width, Height = s_size.Height, Content = CreateDock(layout, () => made++) }, features: PlatformFeatures.SeveralWindows);
            all[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        var first = all[0];
        Array.Sort(all);
        Console.WriteLine($"| {name} | {first:N1} ms | {all[Times / 2]:N1} ms | {made} |");
    }

    private static void Change(string name, int documents, int tools, int windows, Action<DockView, int> change) => Benchmark.Run(name, 500, s_size, () =>
    {
        var (dock, step) = (CreateDock(CreateLayout(documents, tools, windows), static () => { }), 0);
        return (dock, _ => change(dock, step++));
    }, features: PlatformFeatures.SeveralWindows);

    private static DockView CreateDock(DockLayout layout, Action made) => new(key => new DockPane(key.Name, () =>
    {
        made();
        return new TextBlock(key.Name);
    })
    {
        IsDocument = key.Name.EndsWith(".cs", StringComparison.Ordinal),
    })
    {
        Layout = layout,
    };

    /// <summary>Documents in two groups beside each other, tools in two groups at three sides, and the last documents in windows with 10 for each.</summary>
    private static DockLayout CreateLayout(int documents, int tools, int windows)
    {
        var inside = documents - (windows * 10);
        var layout = new DockLayout(inside < 2 ? Group(0, inside) : DockSplit.Row(Group(0, inside / 2), Group(inside / 2, inside)));
        if (tools > 0)
        {
            var part = tools / 4;
            layout = layout
                .WithTools(DockSide.Left, DockSplit.Column(Tools(0, Math.Max(2, part)), Tools(Math.Max(2, part), 2 * part)), 260)
                .WithTools(DockSide.Bottom, Tools(2 * part, 3 * part), 200)
                .WithTools(DockSide.Right, Tools(3 * part, tools), 260);
        }

        for (var i = 0; i < windows; i++)
        {
            layout = layout.WithWindow(new DockWindow(Group(inside + (i * 10), inside + (i * 10) + 10), new SizeF64(700, 500)));
        }

        return layout;

        static DockGroup Group(int from, int to) => new([.. Enumerable.Range(from, to - from).Select(static i => new DockItem($"{i}.cs"))]);

        static DockGroup Tools(int from, int to) => new([.. Enumerable.Range(from, Math.Max(0, to - from)).Select(static i => new DockItem($"tool {i}"))]);
    }
}
