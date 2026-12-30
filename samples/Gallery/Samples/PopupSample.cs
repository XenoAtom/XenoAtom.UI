// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Something that opens beside a button.</summary>
internal static class PopupSample
{
    public static Visual Create()
    {
        var volume = new State<int>(60);
        var button = new Button(new TextBlock(() => $"Volume {volume.Value} %"));
        var popup = new Popup(new HStack(
            new Button("Lower") { IsRepeating = true }
                .Click(() => volume.Value = Math.Max(0, volume.Value - 5)),
            new Button("Higher") { IsRepeating = true }
                .Click(() => volume.Value = Math.Min(100, volume.Value + 5))).Spacing(8));
        return button.Click(() => popup.Open(button));
    }
}
