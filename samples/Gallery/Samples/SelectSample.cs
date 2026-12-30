// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class SelectSample
{
    public static Visual Create()
    {
        var rate = new State<int>(48000);
        return new VStack(
            new Select<int>(rate, static rate => $"{rate / 1000.0} kHz", 44100, 48000, 96000, 192000) { Name = "Sample rate" },
            new TextBlock(() => $"{rate.Value} samples in a second").Color(ThemeColor.InkSoft)) { Spacing = 12 };
    }
}
