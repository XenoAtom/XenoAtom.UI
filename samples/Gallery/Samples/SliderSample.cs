// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The value follows the hand, and what takes long waits until it has let go.</summary>
internal static class SliderSample
{
    public static Visual Create()
    {
        var (gain, saved) = (new State<double>(-6), new State<double>(-6));
        var fader = new Slider(gain)
        {
            Name = "Gain",
            Minimum = -60,
            Maximum = 12,
            Step = .5,
            DefaultValue = 0,
            Width = 240,
            Format = static value => $"{value:0.0} dB",
        };
        fader.ValueCommitted += (_, _) => saved.Value = gain.Value;
        return new VStack(
            new HStack(fader, new TextBlock(() => $"{gain.Value:0.0} dB").Kind(TextKind.Numeric)).Spacing(12),
            new TextBlock(() => $"Saved: {saved.Value:0.0} dB").Color(ThemeColor.InkSoft)) { Spacing = 12 };
    }
}
