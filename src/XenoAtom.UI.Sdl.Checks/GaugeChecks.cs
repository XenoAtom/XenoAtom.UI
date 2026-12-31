// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A dial that a hand turns, and gauges that follow it: sectors, needles and colors that turn, on the real GPU.</summary>
internal static class GaugeChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("dial", TurnsADial)];

    private static void TurnsADial(CheckOptions options)
    {
        var level = new State<double>(20);
        var dial = new Dial(level) { Name = "Level", Maximum = 100, Step = 1, Width = 96, ShowsValue = true, Colors = ColorScale.Blend((0, ThemeColor.Chart1), (100, ThemeColor.Chart5)) };
        var heat = ColorScale.Blend((0, ThemeColor.Chart1), (60, ThemeColor.Caution), (100, ThemeColor.Fault));
        var gauges = new[]
        {
            new Gauge { Name = "Marks", Maximum = 100, CautionFrom = 60, FaultFrom = 85, Width = 120 },
            new Gauge { Name = "Band", Maximum = 100, Kind = GaugeKind.Band, Arc = GaugeArc.Ring, Colors = heat, Width = 120 },
            new Gauge { Name = "Needle", Maximum = 100, Kind = GaugeKind.Needle, Arc = GaugeArc.Flat, FaultFrom = 80, MarkDistance = 20, Width = 160 },
        };
        foreach (var gauge in gauges)
        {
            gauge.Value(() => level.Value);
        }

        var meter = new Meter { Name = "Meter", Maximum = 100, IsVertical = true, Colors = heat, Height = 120 }.Value(() => level.Value);
        var content = new HStack([dial, .. gauges, meter]) { Spacing = 16, Padding = new InsetsF64(16) };
        CheckRun.Start(options, () => new Window("Dial") { Width = 640, Height = 180, Content = content }, async (run, window) =>
        {
            await run.ShowsItsScene(window);
            if (!run.User.CanActivate)
            {
                throw new CheckSkippedException($"No program can play the user with {run.Platform.Driver}.");
            }

            window.Activate();
            await run.Until(() => window.IsActive);
            var from = RealUser.GetCenter(dial);
            run.User.Move(window, from);
            run.User.Press(PointerButton.Left);
            await run.Until(() => dial.IsPressed);
            CheckRun.AreEqual(20d, level.Value);

            // Up is more, and 200 units are the whole range. The hand leaves the dial on its way.
            for (var i = 1; i <= 10; i++)
            {
                run.User.Move(window, new PointF64(from.X, from.Y - (6 * i)));
                await Task.Delay(10);
            }

            await run.Until(() => Math.Abs(level.Value - 50) <= 1, "The dial follows the pointer.");
            run.User.Release(PointerButton.Left);
            await run.Until(() => !dial.IsPressed);

            // The gauges are at their new places after an eighth.
            await run.Settle();
            await run.ShowsItsScene(window);

            run.User.Type(Key.End);
            await run.Until(() => level.Value == 100);
            await run.Settle();
            await run.ShowsItsScene(window);
        });
    }
}
