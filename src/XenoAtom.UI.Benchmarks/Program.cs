// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using XenoAtom.UI;
using XenoAtom.UI.Benchmarks;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

// Measures what a change costs from the write of a value to the scene. The time has both threads of an app on one, so it is a little more than the
// UI thread alone.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.WriteLine($"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}");
Console.WriteLine();
Console.WriteLine($"| Change | Median | p99 | Allocated | Times |");
Console.WriteLine($"| :--- | ---: | ---: | ---: | ---: |");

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
    var i = 0;
    return (new ForEach<int, int>(rows, static item => item, static item => new HStack(new TextBlock($"{item.Value}"), new Button("Stop")).Spacing(8)), _ =>
    {
        if (i++ % 2 == 0)
        {
            rows.AddRange(Enumerable.Range(0, 1000));
        }
        else
        {
            rows.Clear();
        }
    });
});

Benchmark.Run("One row of 1,000 moves", 1000, static () =>
{
    var rows = new BindableList<int>(Enumerable.Range(0, 1000));
    return (new ForEach<int, int>(rows, static item => item, static item => new HStack(new TextBlock($"{item.Value}"), new Button("Stop")).Spacing(8)), _ => rows.Move(0, 999));
});

static (Visual, Action<TestApplication>) CreateRows(Action<TestApplication, int> change)
{
    var rows = Enumerable.Range(0, 1000).Select(static row => new HStack([.. Enumerable.Range(0, 7).Select(column => new TextBlock($"{row * column}")), new Button("Stop")]).Spacing(4));
    var i = 0;
    return (new VStack([.. rows]), app => change(app, i++));
}

namespace XenoAtom.UI.Benchmarks
{
    /// <summary>Does the same change again and again.</summary>
    internal static class Benchmark
    {
        public static void Run(string name, int count, Func<(Visual Content, Action<TestApplication> Change)> create)
        {
            var (content, change) = create();
            using var app = new TestApplication(() => new Window("Benchmark") { Width = 800, Height = 600, Content = content });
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
            Console.WriteLine($"| {name} | {times[count / 2]:N1} µs | {times[count * 99 / 100]:N1} µs | {allocated:N0} bytes | {count:N0} |");
        }
    }
}
