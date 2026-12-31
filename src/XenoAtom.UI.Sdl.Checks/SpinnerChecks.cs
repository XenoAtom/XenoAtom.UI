// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The window thread draws all looks of a spinner without the app, and the GPU draws their marks as the CPU does.</summary>
internal static class SpinnerChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("spinner", Runs)];

    private static void Runs(CheckOptions options)
    {
        SpinnerLook[] looks =
        [
            SpinnerLooks.Sweep, SpinnerLooks.Comet, SpinnerLooks.Dots, SpinnerLooks.Spokes, SpinnerLooks.Duet, SpinnerLooks.Orbit, SpinnerLooks.Segments, SpinnerLooks.Bounce,
            SpinnerLooks.Swell, SpinnerLooks.Grid, SpinnerLooks.Equalizer, SpinnerLooks.Wave, SpinnerLooks.Voice, SpinnerLooks.Fold, SpinnerLooks.Ripple, SpinnerLooks.Metronome,
        ];
        var (speed, isShown) = (new State<double>(0), new State<bool>(true));
        var content = new VStack { Spacing = 12, Padding = new InsetsF64(12) };
        foreach (var row in looks.Chunk(4))
        {
            content.Add(new HStack([.. row.Select(look => (Visual)new Spinner { Look = look, Height = 40 }.Speed(speed)), .. row.Select(look => (Visual)new Spinner { Look = look }.Speed(speed))]) { Spacing = 16 });
        }

        CheckRun.Start(options, () => new Window("Spinners") { Width = 520, Height = 260, Content = content.IsVisible(isShown) }, async (run, window) =>
        {
            // Without speed each look stands still, so the window rests.
            await run.ShowsItsScene(window);

            var frames = AppInspector.Get(window.Application!).Frames;
            using (frames.Listen())
            {
                speed.Value = 1;
                await Task.Delay(TimeSpan.FromSeconds(2.5));
                var statistics = frames.GetStatistics(window, TimeSpan.FromSeconds(2));
                if (statistics.Frames < 40 || statistics.AllScenes > 3)
                {
                    throw new CheckFailedException($"In two seconds there were {statistics.Frames} frames and {statistics.AllScenes} scenes.");
                }

                isShown.Value = false;
                await run.Settle();
                await Task.Delay(TimeSpan.FromSeconds(1));
                statistics = frames.GetStatistics(window, TimeSpan.FromSeconds(.8));
                if (statistics.Frames > 0)
                {
                    throw new CheckFailedException($"While nobody can see them there were {statistics.Frames} frames.");
                }
            }
        });
    }
}
