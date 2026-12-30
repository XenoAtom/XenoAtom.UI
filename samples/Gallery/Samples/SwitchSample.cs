// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class SwitchSample
{
    public static Visual Create()
    {
        var isShared = new State<bool>(true);
        var isQuiet = new State<bool>(false);
        return new VStack(
            new Switch("Share with this network", "Others see this computer").IsOn(isShared).HorizontalAlignment(HorizontalAlignment.Stretch),
            new Switch("Do not disturb").IsOn(isQuiet).HorizontalAlignment(HorizontalAlignment.Stretch),
            new TextBlock(() => isShared.Value ? "Others see this computer now" : "Nobody sees this computer").Color(ThemeColor.InkSoft)) { Spacing = 12, Width = 320 };
    }
}
