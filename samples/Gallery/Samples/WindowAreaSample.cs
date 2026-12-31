// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Windows inside of a window. Each of them could stand on the screen too.</summary>
internal static class WindowAreaSample
{
    public static Visual Create()
    {
        var count = 0;
        var area = new WindowArea { Height = 260, HorizontalAlignment = HorizontalAlignment.Stretch };
        area.PlaceChanged += (_, e) => e.Window.Title = $"Sheet at {area.GetPlace(e.Window).Left:0}, {area.GetPlace(e.Window).Top:0}";
        Add();
        Add();
        return new VStack(
            new WrapStack(
                new Button("Add").Click(Add),
                new Button("Side by side").Click(area.Tile),
                new Button("In steps").Click(area.Cascade)) { Spacing = 8, LineSpacing = 8 },
            area) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };

        void Add() => area.Show(new Window($"Sheet {++count}") { Width = 220, Height = 130, Content = new TextBlock("Drag my title.").Margin(12) });
    }
}
