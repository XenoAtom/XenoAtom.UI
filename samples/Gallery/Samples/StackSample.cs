// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A row whose middle takes the room that is left.</summary>
internal static class StackSample
{
    public static Visual Create() => new HStack(
        new Icon(Icons.Folder),
        new TextBlock("Recordings") { Wrapping = TextWrapping.NoWrap },
        new ZStack().Grow(1),
        new Button("Open"),
        new Button("Remove…").Kind(ButtonKind.Danger))
    {
        Spacing = 8,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };
}
