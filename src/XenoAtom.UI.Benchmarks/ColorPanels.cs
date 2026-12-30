// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a color panel costs for each move of a fader. All tracks have other colors then, one for each pixel.</summary>
internal static class ColorPanels
{
    public static void Run()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var chroma in new[] { .05, .3 })
        {
            Benchmark.Run(chroma < .1 ? "Another hue of a color that each screen shows" : "Another hue of one that no screen shows", 1000, () =>
            {
                var (panel, hue) = (new ColorPanel { HasAlpha = true, Width = 256 }, 0);
                panel.Value = Color.FromOklch(.75, chroma, 0);
                return (panel, _ => panel.Value = Color.FromOklch(.75, chroma, ++hue % 360));
            });
        }
    }
}
