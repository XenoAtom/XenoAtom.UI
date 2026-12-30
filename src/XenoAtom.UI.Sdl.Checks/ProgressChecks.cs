// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;

namespace XenoAtom.UI.Sdl.Checks;

/// <summary>A progress bar runs on the window thread alone, and the GPU cuts off its leaning ends as the CPU does.</summary>
internal static class ProgressChecks
{
    public static (string Name, Action<CheckOptions> Run)[] All { get; } = [("progress", Runs)];

    private static void Runs(CheckOptions options)
    {
        var (first, second) = (new ProgressBar { Name = "Copying", Value = 0 }, new ProgressBar { Name = "Back", Value = 0, FlowDirection = FlowDirection.RightToLeft });
        var content = new VStack(first, second, new ProgressBar { Name = "Stopped", Value = .3, IsFailed = true }) { Spacing = 10, Padding = new InsetsF64(10) };
        CheckRun.Start(options, () => new Window("Progress") { Width = 220, Height = 80, Content = content }, async (run, window) =>
        {
            var frames = AppInspector.Get(window.Application!).Frames;
            using (frames.Listen())
            {
                first.Value = null;
                await run.Until(() => frames.GetStatistics(window, TimeSpan.FromMinutes(1)).Frames > 2);
                var scenes = frames.GetStatistics(window, TimeSpan.FromMinutes(1)).AllScenes;
                await run.Until(() => frames.GetStatistics(window, TimeSpan.FromMinutes(1)).Frames > 40, "The piece runs.");
                if (frames.GetStatistics(window, TimeSpan.FromMinutes(1)).AllScenes != scenes)
                {
                    throw new CheckFailedException("The app has made another scene for a bar that runs.");
                }
            }

            foreach (var value in new[] { .463, .81, 0, 1 })
            {
                (first.Value, second.Value) = (value, 1 - value);
                await run.ShowsItsScene(window);
            }
        });
    }
}
