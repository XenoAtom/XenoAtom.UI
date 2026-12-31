// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A gain, a balance with its zero in the middle, and an angle that goes around.</summary>
internal static class DialSample
{
    public static Visual Create()
    {
        var (gain, balance, angle) = (new State<double>(-6), new State<double>(0), new State<double>(45));
        return new HStack(
            Strip("Gain", new Dial(gain) { Minimum = -60, Maximum = 12, Step = .5, DefaultValue = 0 }, () => $"{gain.Value:0.0} dB"),
            Strip("Balance", new Dial(balance) { Minimum = -100, Maximum = 100, Step = 1, FillFrom = 0, DefaultValue = 0 }, () => balance.Value == 0 ? "Middle" : $"{Math.Abs(balance.Value):0} {(balance.Value < 0 ? "left" : "right")}"),
            Strip("Angle", new Dial(angle) { Maximum = 360, Step = 1, IsEndless = true, MarkDistance = 45 }, () => $"{angle.Value:0}°")) { Spacing = 24 };
    }

    private static VStack Strip(string name, Dial dial, Func<string> text)
        => new(
            new TextBlock(name).Color(ThemeColor.InkSoft).HorizontalAlignment(HorizontalAlignment.Center),
            dial.Name(name).HorizontalAlignment(HorizontalAlignment.Center),
            new TextBlock(() => text()).Kind(TextKind.Numeric).HorizontalAlignment(HorizontalAlignment.Center)) { Spacing = 8, MinWidth = 72 };
}
