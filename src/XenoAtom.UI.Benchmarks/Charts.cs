// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a chart costs when it gets a point or another value, when somebody looks at a moment or an item, and when somebody zooms.</summary>
internal static class Charts
{
    public static void Run()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var (name, count) in new[] { ("1,000 points", 1_000), ("a million points", 1_000_000) })
        {
            Benchmark.Run($"A new point, {name}", 500, () =>
            {
                var (chart, data, step) = Create(count);
                return (chart, app =>
                {
                    app.Clock.Advance(TimeSpan.FromMilliseconds(17));
                    data.Add(count + step, GetValue(count + step++));
                });
            });
            Benchmark.Run($"Another moment, {name}", 1000, () =>
            {
                var (chart, _, step) = Create(count);
                return (chart, _ => chart.CurrentX = count / 4 * (1 + (step++ % 3)));
            });
            Benchmark.Run($"A zoom, {name}", 500, () =>
            {
                var (chart, _, step) = Create(count);
                return (chart, _ => chart.VisibleRange = ChartRange.Between(count * .1, count * (.5 + (.01 * (step++ % 40)))));
            });
            Benchmark.Run($"A zoom drawn by the CPU, {name}", 200, new SizeF64(920, 320), () =>
            {
                var (chart, _, step) = Create(count);
                return (chart, _ => chart.VisibleRange = ChartRange.Between(count * .1, count * (.5 + (.01 * (step++ % 40)))));
            }, drawsPixels: true);
        }

        foreach (var (name, count) in new[] { ("20 bars", 20), ("10,000 bars", 10_000) })
        {
            Benchmark.Run($"Another value, {name}", 500, () =>
            {
                var (chart, values, step) = CreateBars(count);
                return (chart, _ => values[3] = GetValue(step++ % 40));
            });
            Benchmark.Run($"Another item, {name}", 1000, () =>
            {
                var (chart, _, step) = CreateBars(count);
                return (chart, _ => chart.CurrentIndex = step++ % 8);
            });
        }
    }

    private static (BarChart<int> Chart, BindableList<double> Values, int Step) CreateBars(int count)
    {
        var values = new BindableList<double>(Enumerable.Range(0, count).Select(GetValue));
        var names = Enumerable.Range(0, count).Select(static i => $"Item {i}").ToArray();
        return (new BarChart<int>([.. Enumerable.Range(0, count)], i => names[i]) { Name = "Load", Width = 900, Height = 520, IsHorizontal = true, Series = { new BarSeries<int>("load", i => values[i]) } }, values, 0);
    }

    private static (LineChart Chart, ChartData Data, int Step) Create(int count)
    {
        var (data, values) = (new ChartData(count), new double[count]);
        for (var i = 0; i < count; i++)
        {
            values[i] = GetValue(i);
        }

        data.Fill(0, 1, values);
        return (new LineChart { Name = "Load", Width = 900, Height = 300, Series = { new LineSeries("load", data) } }, data, 0);
    }

    // A slow wave with noise that is the same each time.
    private static double GetValue(int index) => 50 + (30 * Math.Sin(index / 90d)) + ((index * 7919L % 101) / 10d);
}
