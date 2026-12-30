// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Icons beside a text and alone.</summary>
internal static class IconSample
{
    public static Visual Create() => new HStack(
        new Icon(Icons.Ok).Color(ThemeColor.OkInk),
        new TextBlock("14 of 14 services run"),
        new Icon(Icons.Warning)
        {
            Name = "Warning",
            Width = 24,
            Height = 24,
        }.Color(ThemeColor.CautionInk)).Spacing(8);
}
