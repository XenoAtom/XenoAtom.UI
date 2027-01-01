// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What the rows of a tree cost when very many items are open.</summary>
internal static class OpenTrees
{
    private static readonly SizeF64 s_size = new(1000, 900);

    public static void Run()
    {
        Console.WriteLine("| Tree | Open, median | Close, median | A child more at the start | Scroll to another place | Memory of an open row |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: |");
        Measure("One item with 10,000 children", 1, 10_000);
        Measure("One item with 100,000 children", 1, 100_000);
        Measure("One item with 1,000,000 children", 1, 1_000_000);
        Measure("1,000 items with 100 children", 1000, 100);
        Measure("1,000 items with 1,000 children", 1000, 1000);
    }

    private static void Measure(string name, int parents, int children)
    {
        const int Times = 5;
        var roots = new BindableList<Node>();
        for (var i = 0; i < parents; i++)
        {
            var node = new Node(i, []);
            var first = parents + (i * children);
            node.Children!.AddRange(Enumerable.Range(first, children).Select(static key => new Node(key, null)));
            roots.Add(node);
        }

        var tree = new TreeView<Node, int>(roots, static node => node.Key, static node => node.Children);
        using var app = new BenchmarkApplication(new Window("Tree") { Width = s_size.Width, Height = s_size.Height, Content = tree });
        app.Turn();
        var keys = roots.Select(static node => node.Key).ToArray();
        Open();
        Close();

        // The lists keep their memory after they were filled once, so this is a part of it only when the tree has just been opened.
        var before = GC.GetTotalMemory(forceFullCollection: true);
        Open();
        var bytes = GC.GetTotalMemory(forceFullCollection: true) - before;
        Close();

        var (open, close, insert, scroll) = (new double[Times], new double[Times], new double[Times], new double[Times]);
        for (var i = 0; i < Times; i++)
        {
            open[i] = Time(Open);
            insert[i] = Time(() => roots[0].Children!.Insert(0, new Node(-1 - i, null)));
            scroll[i] = Time(() => tree.ScrollPart.ScrollTo(new PointF64(0, (i + 1) * 7_777_777L % (parents * children * 20L)), Motion.None));
            close[i] = Time(Close);
        }

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"| {name} | {GetMedian(open):N1} ms | {GetMedian(close):N1} ms | {GetMedian(insert):N2} ms | {GetMedian(scroll):N2} ms | {bytes / (double)(parents * children):N0} bytes |"));

        void Open() => Change(() => tree.Expanded.Add(keys));

        void Close() => Change(tree.Expanded.Clear);

        void Change(Action change)
        {
            change();
            app.Turn();
        }

        double Time(Action change)
        {
            var start = Stopwatch.GetTimestamp();
            change();
            app.Turn();
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        static double GetMedian(double[] times)
        {
            Array.Sort(times);
            return times[times.Length / 2];
        }
    }

    private sealed record Node(int Key, BindableList<Node>? Children);
}
