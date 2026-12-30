// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Tests;

namespace XenoAtom.UI.Benchmarks;

/// <summary>
/// Measures how long a large form needs to open in an app that runs: its visuals are made, come into the window, and are measured, arranged and recorded, and the window thread
/// draws the frame into a recorder. The first time is the one that a person waits for, and later ones find their texts in the caches.
/// </summary>
internal static class Opening
{
    public static void Run()
    {
        Console.WriteLine("| A form opens | Its visuals are made | The first time | Later, median | Slowest of these |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: |");
        foreach (var count in new[] { 200, 1000 })
        {
            Measure(count);
        }
    }

    private static void Measure(int count)
    {
        const int Times = 50;
        using var app = new BenchmarkApplication(new Window("Benchmark") { Width = 800, Height = 600, Content = new Button("Open") });
        var (all, made) = (new double[Times], 0.0);
        for (var i = 0; i < Times; i++)
        {
            var start = Stopwatch.GetTimestamp();
            var form = new LargeForm(count).Content;
            var isMade = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            app.Window.Content = form;
            app.Turn();
            all[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            made = i == 0 ? isMade : made;
            app.Window.Content = new Button("Open");
            app.Turn();
        }

        var first = all[0];
        var later = all[1..];
        Array.Sort(later);
        Console.WriteLine($"| {count:N0} fields | {made:N1} ms | {first:N1} ms | {later[later.Length / 2]:N1} ms | {later[^1]:N1} ms |");
    }
}
