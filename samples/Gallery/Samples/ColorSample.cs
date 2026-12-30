// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The color of a text, which follows each move of a fader.</summary>
internal static class ColorSample
{
    public static Visual Create()
    {
        var accent = new State<Color>(Color.FromSrgb(0x4B, 0xB6, 0xFF));
        return new HStack(
            new ColorPicker(accent) { Name = "Accent" },
            new TextBlock("Melody") { Kind = TextKind.Heading }.Color(() => accent.Value)).Spacing(12);
    }
}
