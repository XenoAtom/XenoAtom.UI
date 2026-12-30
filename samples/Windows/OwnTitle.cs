// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace WindowsSample;

/// <summary>A window with more on its title bar: an icon, a second text and a menu.</summary>
internal static class OwnTitle
{
    public static Window CreateWindow()
    {
        var last = new State<string>("Drag the title, and click it twice.");
        var menu = Popups.CreateMenu(last);
        var menuButton = new Button("Menu").Kind(ButtonKind.Quiet);
        menuButton.Click(() => menu.Open(menuButton));
        return new Window("With a menu")
        {
            Width = 520,
            Height = 160,
            TitleBar = new TitleBar { Icon = new Icon(Icons.Star), Subtitle = "Sample", Content = menuButton },
            Content = new Plate(new TextBlock(() => last.Value)).Padding(16),
        };
    }
}
