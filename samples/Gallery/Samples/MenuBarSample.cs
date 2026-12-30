// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Samples;

/// <summary>A bar with menus that show commands.</summary>
internal static class MenuBarSample
{
    public static Visual Create()
    {
        var last = new State<string>("Nothing yet");
        var hasDetails = new State<bool>(true);
        var save = new Command("Save", () => last.Value = "Saved")
        {
            Gesture = KeyGesture.Primary(Key.S),
        };
        var details = new Command("Details", () => hasDetails.Value = !hasDetails.Value)
        {
            CheckedWhen = () => hasDetails.Value,
        };

        var bar = new MenuBar(
            new MenuBarItem(
                "File",
                new MenuItem(save),
                new MenuItem("Export", new MenuItem("Picture", () => last.Value = "A picture"))),
            new MenuBarItem("View", new MenuItem(details)));

        // The menus of a window are in the menu bar of macOS. These belong to a page.
        bar.UsesSystemMenu = false;

        var view = new VStack(bar, new TextBlock(() => last.Value)).Spacing(8);
        view.Commands.Add(save);
        return view;
    }
}
