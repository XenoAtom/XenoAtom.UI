// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Two charts of one day. The pointer shows the same moment in both, and a zoom in one of them zooms the other.</summary>
internal static class LineChartSample
{
    public static Visual Create()
    {
        var moment = new State<double?>(null);
        var range = new State<ChartRange?>(null);
        var time = new TimeAxis();

        var requests = new LineChart
        {
            Name = "Requests",
            Header = Title("Requests", "each minute"),
            XAxis = time,
            Height = 190,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Series = { new LineSeries("requests", CreateRequests()) { IsFilled = true } },
        }.CurrentX(moment).VisibleRange(range);

        var answers = new LineChart
        {
            Name = "Time of an answer",
            Header = Title("Time of an answer", "half of all, and the slowest of a hundred"),
            XAxis = time,
            ValueAxis = { Unit = "ms" },
            Height = 220,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Limits = { new ChartLimit("Too slow", 250) },
            Series =
            {
                new LineSeries("median", CreateAnswers(24, 9)) { Color = ThemeColor.Chart6 },
                new LineSeries("slowest", CreateAnswers(96, 150)) { Color = ThemeColor.Chart2 },
            },
        }.CurrentX(moment).VisibleRange(range);

        return new VStack(requests, answers) { Spacing = 20, HorizontalAlignment = HorizontalAlignment.Stretch };
    }

    private static HStack Title(string title, string text) => new(
        new TextBlock(title) { Kind = TextKind.Subheading },
        new TextBlock(text) { Kind = TextKind.BodySmall }.Color(ThemeColor.InkFaint)) { Spacing = 8 };

    /// <summary>A day of a shop: quiet at night, a lot at noon and in the evening. For an hour and a half nobody has measured.</summary>
    private static ChartData CreateRequests()
    {
        var (random, data) = (new Random(7), new ChartData());
        for (var minute = 0; minute < Minutes; minute++)
        {
            var value = GetTraffic(minute) * (1 + (.06 * (random.NextDouble() - .5)));
            data.Add(s_midnight.AddMinutes(minute), IsMissing(minute) ? double.NaN : Math.Round(1800 * value));
        }

        return data;
    }

    private static ChartData CreateAnswers(double usual, double busy)
    {
        var (random, data) = (new Random(11), new ChartData());
        for (var minute = 0; minute < Minutes; minute++)
        {
            var burst = minute is > 1130 and < 1170 ? 1 + Math.Sin((minute - 1130) / 40d * Math.PI) : 1;
            data.Add(s_midnight.AddMinutes(minute), IsMissing(minute) ? double.NaN : (usual + (busy * GetTraffic(minute) * burst)) * (1 + (.12 * (random.NextDouble() - .5))));
        }

        return data;
    }

    private const int Minutes = 24 * 60;

    private static readonly DateTimeOffset s_midnight = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);

    private static bool IsMissing(int minute) => minute is > 500 and < 590;

    private static double GetTraffic(int minute)
    {
        var hour = minute / 60d;
        return .08 + (.55 * Bell(hour, 12.5, 3.2)) + (.7 * Bell(hour, 19.6, 1.9));

        static double Bell(double hour, double at, double width) => Math.Exp(-Math.Pow((hour - at) / width, 2));
    }
}
