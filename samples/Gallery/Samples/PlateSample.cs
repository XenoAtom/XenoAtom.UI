// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Two plates with the seam of the window between them.</summary>
internal static class PlateSample
{
    public static Visual Create() => new HStack(
        new Plate(new TextBlock("The list")).IsQuiet(true),
        new Plate(new TextBlock("What the list has chosen"))).Spacing(3);
}
