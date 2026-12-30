// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A menu at a button, and the same one with the right button.</summary>
internal static class MenuSample
{
    public static Visual Create()
    {
        var last = new State<string>("Nothing yet");
        var menu = new Menu(
            new MenuItem("Copy", () => last.Value = "Copy").Icon(Icons.Copy),
            new MenuItem("Paste", () => last.Value = "Paste").Icon(Icons.Paste),
            new MenuSeparator(),
            new MenuItem(
                "Send to",
                new MenuItem("Mail", () => last.Value = "Mail"),
                new MenuItem("Printer", () => last.Value = "Printer")),
            new MenuItem("Remove", () => last.Value = "Remove")
            {
                IsDanger = true,
                Icon = Icons.Trash,
            });

        var button = new Button("Edit");
        return new HStack(
            button.Click(() => menu.Open(button)),
            new TextBlock(() => last.Value)).Spacing(8).ContextMenu(menu);
    }
}
