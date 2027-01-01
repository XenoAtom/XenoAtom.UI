// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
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
    private static readonly WebPage s_guide = Guide.Charts;

    public static GalleryPage[] All { get; } =
    [
        new("Line chart", Group, Icons.ChartLine, "Shows how values change, and how they compare. It takes a few points or millions of them, and can move with time.")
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
            Guide = s_guide,
        },
        new("Bar chart", Group, Icons.ChartBar, "Shows which one is the largest, and by how much. Upright for a few short names, sideways for long ones, grouped or stacked for several values.")
        {
            Stage = static () =>
            {
                BindableList<Quarter> quarters = [new("Q1 2025", 412, 188, 96), new("Q2 2025", 455, 214, 118), new("Q3 2025", 438, 262, 131), new("Q4 2025", 520, 305, 164), new("Q1 2026", 498, 341, 187), new("Q2 2026", 547, 392, 209), new("Q3 2026", 561, 438, 246), new("Q4 2026", 634, 507, 291)];
                var chart = new BarChart<Quarter>(quarters, static quarter => quarter.Name)
                {
                    Name = "Revenue",
                    ValueAxis = { Unit = "k\u20ac" },
                    Height = 320,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Series =
                    {
                        new BarSeries<Quarter>("Europe", static quarter => quarter.Europe),
                        new BarSeries<Quarter>("Americas", static quarter => quarter.Americas),
                        new BarSeries<Quarter>("Asia", static quarter => quarter.Asia),
                    },
                };
                return new Stage(
                    chart,
                    Knob.Switch("IsStacked", chart.Bind.IsStacked),
                    Knob.Switch("IsHorizontal", chart.Bind.IsHorizontal),
                    Knob.Choice("Values", chart.Bind.Values),
                    Knob.Switch("HasPatterns", chart.Bind.HasPatterns),
                    Knob.Choice("Legend", chart.Bind.Legend, ("Auto", ChartLegend.Auto), ("None", ChartLegend.None)),
                    Knob.Switch("ShowsTable", chart.Bind.ShowsTable)) { FillsWidth = true };
            },
            Examples =
            [
                new("Above and below zero", "Bars always begin at zero. Those below it go the other way.", static () => new BarChart<Month>(
                    [new("Jan", -2.4), new("Feb", -.8), new("Mar", 3.1), new("Apr", 7.6), new("May", 12.4), new("Jun", 16.2), new("Jul", 18.3), new("Aug", 17.5), new("Sep", 13.2), new("Oct", 8.1), new("Nov", 2.7), new("Dec", -1.6)],
                    static month => month.Name)
                {
                    Name = "Mean temperature",
                    Height = 220,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ValueAxis = { Unit = "\u00b0C" },
                    Series = { new BarSeries<Month>("temperature", static month => month.Value) { Color = ThemeColor.Chart2 } },
                    Values = BarValues.Bars,
                }),
                new("More items than room", "A wheel, a drag and the arrows move the bars.", static () => new BarChart<Month>([.. CreateHours()], static hour => hour.Name)
                {
                    Name = "Visitors in each hour",
                    Height = 260,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    IsHorizontal = true,
                    Limits = { new ChartLimit("One guide is enough", 180) { Color = ThemeColor.InkFaint } },
                    Series = { new BarSeries<Month>("visitors", static hour => hour.Value) { Color = ThemeColor.Chart6 } },
                }),
            ],
            Keys =
            [
                ("Left, Right", "The next item. With bars to the side: up and down"),
                ("Up, Down", "Another series"),
                ("Home, End", "The first and the last item"),
                ("T", "The values as a table"),
            ],
            Sample = ("BarChartSample.cs", BarChartSample.Create),
            Guide = s_guide,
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

    /// <summary>A museum: from ten to eighteen, more in the afternoon and at the weekend.</summary>
    private static IEnumerable<Month> CreateHours()
    {
        foreach (var (day, share) in new[] { ("Thu", .8), ("Fri", 1), ("Sat", 1.7), ("Sun", 1.9) })
        {
            for (var hour = 10; hour < 18; hour++)
            {
                yield return new Month(string.Create(CultureInfo.InvariantCulture, $"{day} {hour}:00"), Math.Round(140 * share * Math.Exp(-Math.Pow((hour - 14.4) / 2.6, 2))));
            }
        }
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

    private sealed record Quarter(string Name, double Europe, double Americas, double Asia);

    private sealed record Month(string Name, double Value);
}
