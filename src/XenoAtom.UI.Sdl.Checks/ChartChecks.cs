// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>Charts with the pointer and the wheel of the system, and with points of another thread. After each step the screen shows what the application has drawn.</summary>
internal static class ChartChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("line-chart", UsesALineChart), ("bar-chart", UsesABarChart)];

    private static void UsesALineChart(CheckOptions options)
    {
        const int count = 20_000;
        var (data, live) = (new ChartData(count + 1_000), new ChartData(count + 1_000));
        for (var i = 0; i < count; i++)
        {
            data.Add(i, 50 + (40 * Math.Sin(i / 900d)));
            live.Add(i, i % 50);
        }

        var chart = new LineChart { Name = "Load", Series = { new LineSeries("load", data) { IsFilled = true }, new LineSeries("other", live) } };
        CheckRun.Start(options, () => new Window("Line chart") { Width = 560, Height = 300, Content = chart }, async (run, window) =>
        {
            await run.ShowsItsScene(window);

            // While the last point is seen, points of another thread are there without a word of the app.
            chart.VisibleRange = new ChartRange(500);
            await Task.Run(() =>
            {
                for (var i = 0; i < 1_000; i++)
                {
                    data.Add(count + i, 50);
                }
            });
            await run.Until(() => chart.Frame.Range.To == count + 999);
            chart.VisibleRange = null;
            await run.Settle();
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland.
                chart.CurrentX = 9_000;
                await run.ShowsItsScene(window);
                return;
            }

            run.User.Move(window, At(.5));
            await run.Until(() => chart.CurrentX is { } x && Math.Abs(x - GetPoint(.5)) < 100);
            await run.ShowsItsScene(window);

            // Closer, around the pointer.
            var before = chart.Frame.GetPoint(chart.Frame.Plot.Center.X);
            run.User.Wheel(-3);
            await run.Until(() => chart.VisibleRange is { Length: < 12_000 });
            CheckRun.IsTrue(Math.Abs(chart.Frame.GetPoint(chart.Frame.Plot.Center.X) - before) < 100, "The place below the pointer has moved.");
            await run.ShowsItsScene(window);

            // A drag moves what is seen, and with all of it seen it chooses a part.
            var end = chart.Frame.Range.To;
            await Drag(.6, .4);
            await run.Until(() => chart.Frame.Range.To > end + 1_000);
            run.User.Wheel(20);
            await run.Until(() => chart.VisibleRange is null);
            await Drag(.25, .5);
            await run.Until(() => chart.VisibleRange is { Length: > 4_000 and < 6_500 });
            await run.ShowsItsScene(window);

            async Task Drag(double from, double to)
            {
                run.User.Move(window, At(from));
                run.User.Press(PointerButton.Left);
                for (var i = 1; i <= 4; i++)
                {
                    run.User.Move(window, At(from + ((to - from) * i / 4)));
                    await Task.Delay(30);
                }

                run.User.Release(PointerButton.Left);
            }
        });

        double GetPoint(double part) => chart.Frame.GetPoint(chart.Frame.Plot.Left + (part * chart.Frame.Plot.Width));

        PointF64 At(double part)
        {
            var (origin, plot) = (chart.GetPositionInWindow(), chart.Frame.Plot);
            return new PointF64(origin.X + plot.Left + (part * plot.Width), origin.Y + plot.Center.Y);
        }
    }

    private static void UsesABarChart(CheckOptions options)
    {
        var values = new BindableList<int>(Enumerable.Range(0, 60).Select(static i => (i * 37 % 90) + 5));
        var chart = new BarChart<int>([.. Enumerable.Range(0, 60)], static i => string.Create(CultureInfo.InvariantCulture, $"Item {i}"))
        {
            Name = "Load",
            IsHorizontal = true,
            Series = { new BarSeries<int>("load", i => values[i]), new BarSeries<int>("less", i => values[i] / 2) },
        };
        CheckRun.Start(options, () => new Window("Bar chart") { Width = 460, Height = 320, Content = chart }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            values[2] = 200;
            await run.Until(() => chart.Frame.Values.To >= 200);
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                // Nobody plays the user with Wayland.
                chart.Scroll = 12.5;
                await run.ShowsItsScene(window);
                return;
            }

            run.User.Move(window, At(3));
            await run.Until(() => chart.CurrentIndex == 3);
            await run.ShowsItsScene(window);
            run.User.Wheel(2);
            await run.Until(() => chart.Frame.Scroll == 6);
            await run.ShowsItsScene(window);
            run.User.Wheel(40);
            await run.Until(() => chart.Frame.Scroll == chart.Frame.MaxScroll);
            run.User.Click(window, At(55));
            await run.Until(() => chart.CurrentIndex == 55 && chart.IsFocused);
            run.User.Type(Key.Home);
            await run.Until(() => chart.CurrentIndex == 0 && chart.Frame.Scroll == 0);
            await run.ShowsItsScene(window);
        });

        PointF64 At(int item)
        {
            var (origin, band) = (chart.GetPositionInWindow(), chart.Frame.GetBand(item));
            return new PointF64(origin.X + chart.Frame.Plot.Center.X, origin.Y + band.Center.Y);
        }
    }
}
