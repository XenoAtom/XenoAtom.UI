// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using Gallery.Samples;
using Gallery.Shell;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Pages;

/// <summary>Values as pictures.</summary>
internal static class ChartPages
{
    private const string Group = "Show";
    private const string Doc = "doc/charts.md";

    public static GalleryPage[] All { get; } =
    [
        new("Line chart", Group, Icons.ChartLine, "How values change, and against others. It takes a few points or some millions, stands still or goes on with the time.")
        {
            Stage = static () =>
            {
                var chart = new LineChart
                {
                    Name = "Memory",
                    XAxis = new TimeAxis(),
                    ValueAxis = { Unit = "MiB" },
                    Height = 320,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Limits = { new ChartLimit("Limit", 460) },
                    Series =
                    {
                        new LineSeries("database", CreateMemory(3, 310, 90)),
                        new LineSeries("web server", CreateMemory(5, 190, 60)),
                        new LineSeries("mail", CreateMemory(9, 96, 22)),
                        new LineSeries("backup", CreateMemory(12, 34, 12)),
                    },
                };
                return new Stage(
                    chart,
                    Knob.Choice("Legend", chart.Bind.Legend),
                    Knob.Switch("IsFilled", chart.Series[0].Bind.IsFilled),
                    Knob.Switch("ShowsTable", chart.Bind.ShowsTable),
                    Knob.Choice("VisibleRange", chart.Bind.VisibleRange, ("All", null), ("Last hour", ChartRange.Last(TimeSpan.FromHours(1))), ("Last ten minutes", ChartRange.Last(TimeSpan.FromMinutes(10)))),
                    Knob.Choice("Minimum", chart.ValueAxis.Bind.Minimum, ("Automatic", double.NaN), ("-100", -100))) { FillsWidth = true };
            },
            Examples =
            [
                new("A million points", "Each pixel shows the least and the most of its points, so no peak is lost. The wheel with Ctrl goes into it, down to each point.", static () => new LineChart
                {
                    Name = "Sound",
                    Height = 220,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ValueAxis = { Minimum = -1, Maximum = 1 },
                    Series = { new LineSeries("sound", CreateSound()) { Color = ThemeColor.Chart5 } },
                }),
                new("Live", "Five times in a second there is a new value. It goes on while the end is seen, and stands still when somebody looks at something older.", CreateLive),
            ],
            Keys =
            [
                ("Left, Right", "The next point"),
                ("Up, Down", "Another series"),
                ("Home, End", "The first and the last point"),
                ("+, -", "Closer, and further away"),
                ("Shift+Left, Shift+Right", "Earlier, and later"),
                ("0", "All points"),
                ("T", "The values as a table"),
            ],
            Sample = ("LineChartSample.cs", LineChartSample.Create),
            Doc = Doc,
        },
    ];

    /// <summary>The memory of a service for six hours, which nobody has measured: it grows, and is freed again.</summary>
    private static ChartData CreateMemory(int seed, double usual, double growth)
    {
        var (random, data, value) = (new Random(seed), new ChartData(), 0d);
        var start = new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);
        for (var i = 0; i < 6 * 60 * 2; i++)
        {
            value += growth * .02 * random.NextDouble();
            value = value > growth * (.75 + (.25 * random.NextDouble())) ? growth * .1 : value;
            data.Add(start.AddSeconds(30 * i), Math.Round(usual + value + (growth * .5 * Math.Sin((i / 90d) + seed)) + (growth * .05 * random.NextDouble()), 1));
        }

        return data;
    }

    /// <summary>Some notes, each louder at its start, with a crack that is a few points long.</summary>
    private static ChartData CreateSound()
    {
        const int rate = 48_000;
        var samples = new double[1_000_000];
        for (var i = 0; i < samples.Length; i++)
        {
            var time = i / (double)rate;
            var note = (int)(time * 2);
            var tone = 110 * Math.Pow(2, (note * 7 % 12) / 12d);
            var age = time - (note / 2d);
            samples[i] = .78 * Math.Exp(-3.2 * age) * Math.Min(1, age * 120) * ((.7 * Math.Sin(2 * Math.PI * tone * time)) + (.3 * Math.Sin(4 * Math.PI * tone * time)));
        }

        samples[610_000] = .97;
        samples[610_001] = -.94;
        var data = new ChartData();
        data.Fill(0, 1d / rate, samples);
        return data;
    }

    private static Visual CreateLive()
    {
        var (down, up) = (new ChartData(capacity: 300), new ChartData(capacity: 300));
        var time = Application.Current.TimeProvider.GetUtcNow();
        var step = 0;
        for (; step < 300; step++)
        {
            Add();
        }

        return new Measuring(TimeSpan.FromMilliseconds(200), Add, new LineChart
        {
            Name = "Network",
            Height = 220,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            XAxis = new TimeAxis(),
            ValueAxis = { Unit = "MB/s", Minimum = 0 },
            Series = { new LineSeries("down", down) { IsFilled = true, Color = ThemeColor.Chart6 }, new LineSeries("up", up) { Color = ThemeColor.Chart3 } },
        });

        void Add()
        {
            var at = time.AddSeconds((step - 300) * .2);
            down.Add(at, 42 + (24 * Math.Sin(step / 21d)) + (9 * Math.Sin(step * .63)) + (4 * Math.Sin(step * 1.7)));
            up.Add(at, 12 + (6 * Math.Sin(step / 13d)) + (3 * Math.Sin(step * .9)));
            step++;
        }
    }
}
