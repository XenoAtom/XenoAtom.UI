// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The load of a computer: three rings in each other, and a number that changes with a button.</summary>
internal static class GaugeSample
{
    public static Visual Create()
    {
        var (cpu, memory, disk) = (new State<double>(.34), new State<double>(12.4), new State<double>(.71));
        return new VStack(
            new WrapStack(
                Ring("CPU", ThemeColor.Chart2, Ring("Memory", ThemeColor.Chart1, Ring("Disk", ThemeColor.Chart5, null).Value(() => disk.Value)).Value(() => memory.Value / 32)).Value(() => cpu.Value).Width(180),
                new Gauge { Name = "Memory in use", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29, MarkDistance = 8, Width = 180 }.Value(() => memory.Value)) { Spacing = 24, LineSpacing = 16 },
            new WrapStack(
                new Button("Open a file").IsEnabled(() => memory.Value < 30).Click(() => (memory.Value, cpu.Value) = (memory.Value + 4.2, .58)),
                new Button("Close all").Click(() => (memory.Value, cpu.Value) = (3.1, .06))) { Spacing = 8, LineSpacing = 8 }) { Spacing = 12 };
    }

    private static Gauge Ring(string name, ThemeColor color, Gauge? inner)
        => new() { Name = name, Color = color, Kind = GaugeKind.Band, Arc = GaugeArc.FromTop, ShowsName = true, Content = inner };
}
