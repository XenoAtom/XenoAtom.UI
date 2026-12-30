// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Looks;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The load of a processor in the last twelve seconds, which somebody can stop to look at.</summary>
internal static class ScopeSample
{
    public static Visual Create()
    {
        var load = new LiveHistory(TimeSpan.FromMilliseconds(200), 60);
        load.Fill([.. Enumerable.Range(-60, 60).Select(GetLoad)]);
        var isPaused = new State<bool>(false);
        var step = 0;

        return new Measuring(TimeSpan.FromMilliseconds(200), () => load.Add(GetLoad(step++)), new VStack(
            new HStack(
                new TextBlock("Processor").Grow(1),
                new TextBlock(() => $"{load.Value:0} %") { Width = 64, TextAlign = TextAlign.End }.Color(ThemeColor.InkSoft)) { Spacing = 12 },
            new Scope { Name = "Processor", Maximum = 100, Unit = "%", History = load, Height = 96, HorizontalAlignment = HorizontalAlignment.Stretch }.IsPaused(isPaused),
            new ToggleButton("Pause").IsOn(isPaused)) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch });
    }

    private static double GetLoad(int step) => 48 + (26 * Math.Sin(step / 9d)) + (12 * Math.Sin(step * .7)) + (6 * Math.Sin(step * 1.9));
}
