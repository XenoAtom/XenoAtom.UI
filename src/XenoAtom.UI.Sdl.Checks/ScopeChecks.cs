// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>The curve of a scope moves on the window thread while another thread adds the values, and the GPU draws its pieces as the CPU does.</summary>
internal static class ScopeChecks
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(100);

    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("scope", Runs)];

    private static void Runs(CheckOptions options)
    {
        var history = new LiveHistory(s_interval, 60);
        var scope = new Scope { Name = "Processor", Maximum = 100, History = history, Height = 96 };
        var content = new VStack(scope, new Sparkline { Name = "Small", History = history, IsLive = true }, new Meter { Name = "Level", Maximum = 100, FaultFrom = 80 }.Value(() => history.Value)) { Spacing = 10, Padding = new InsetsF64(10) };
        CheckRun.Start(options, () => new Window("Scope") { Width = 400, Height = 180, Content = content }, async (run, window) =>
        {
            var frames = AppInspector.Get(window.Application!).Frames;
            var step = 0;

            // Not before: the check begins when the window rests, and a curve goes out first.
            history.Fill([.. Enumerable.Range(-60, 60).Select(GetLoad)]);
            using (frames.Listen())
            using (new Timer(_ => history.Add(GetLoad(Interlocked.Increment(ref step))), null, TimeSpan.Zero, s_interval))
            {
                await run.Until(() => Volatile.Read(ref step) > 30, "The values come.");

                // More frames than values: the curve moves between two of them. A busy computer without a GPU can miss it for a moment.
                FrameStatistics statistics;
                for (var attempt = 1; (statistics = frames.GetStatistics(window, TimeSpan.FromSeconds(2))).Frames < 40; attempt++)
                {
                    if (attempt == 5)
                    {
                        throw new CheckFailedException($"In two seconds with 20 values there were only {statistics.Frames} frames, also in try {attempt}.");
                    }

                    await Task.Delay(TimeSpan.FromSeconds(2));
                }

                if (statistics.AllScenes > 60)
                {
                    throw new CheckFailedException($"In two seconds with 20 values there were {statistics.Frames} frames and {statistics.AllScenes} scenes.");
                }
            }

            scope.IsPaused = true;
            await run.ShowsItsScene(window);
        });
    }

    private static double GetLoad(int step) => 48 + (26 * Math.Sin(step / 9d)) + (12 * Math.Sin(step * .7)) + (6 * Math.Sin(step * 1.9));
}
