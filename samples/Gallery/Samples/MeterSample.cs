// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The memory of a program, with the number beside it.</summary>
internal static class MeterSample
{
    public static Visual Create()
    {
        var memory = new State<double>(12.4);
        return new VStack(
            new HStack(
                new TextBlock("Memory").Grow(1),
                new TextBlock(() => $"{memory.Value:0.0} of 32 GiB").Color(ThemeColor.InkSoft)) { Spacing = 12 },
            new Meter { Name = "Memory", Maximum = 32, Unit = "GiB", CautionFrom = 24, FaultFrom = 29 }.Value(() => memory.Value),
            new WrapStack(
                new Button("Open a file").IsEnabled(() => memory.Value < 30).Click(() => memory.Value += 4.2),
                new Button("Close all").Click(() => memory.Value = 3.1)) { Spacing = 8, LineSpacing = 8 }) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
    }
}
