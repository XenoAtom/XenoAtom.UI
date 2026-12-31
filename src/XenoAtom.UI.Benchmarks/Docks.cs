// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Benchmarks;

/// <summary>
/// What an IDE with many panes costs against one with a few: until its first frame, when another document opens, when a pane goes somewhere else as the preview of a drag does it, and when a
/// seam moves. The panes have one text, so this is the docking alone.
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
