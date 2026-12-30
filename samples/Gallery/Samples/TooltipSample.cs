// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A hint that says what a button does.</summary>
internal static class TooltipSample
{
    public static Visual Create() => new HStack(
        new Button("Sync").Tooltip("Gets what others have changed"),
        Button.IconOnly(new Command("Settings", static () => { })
        {
            Icon = Icons.Settings,
        })).Spacing(8);
}
