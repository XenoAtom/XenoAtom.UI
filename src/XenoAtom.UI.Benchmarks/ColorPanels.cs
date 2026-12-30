// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a color panel costs for each move of the hue. The area and all tracks have other colors then.</summary>
internal static class ColorPanels
{
    public static void Run()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var (name, model, chroma) in new[]
        {
            ("Another hue in RGB", ColorModel.Rgb, .05),
            ("Another hue in OKLCH", ColorModel.Oklch, .05),
            ("Another hue in OKLCH that no screen shows", ColorModel.Oklch, .3),
        })
        {
            Benchmark.Run(name, 1000, () =>
            {
                var (panel, hue) = (new ColorPanel { Model = model, Width = 292 }, 0);
                panel.Value = Color.FromOklch(.75, chroma, 0);
                return (panel, _ => panel.Value = Color.FromOklch(.75, chroma, ++hue % 360));
            });
        }
    }
}
