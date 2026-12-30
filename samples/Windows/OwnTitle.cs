// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace WindowsSample;

/// <summary>A window whose title the application draws, with a menu on it.</summary>
internal static class OwnTitle
{
    public static Window CreateWindow()
    {
        var last = new State<string>("Drag the title, and click it twice.");
        var menu = Popups.CreateMenu(last);
        var menuButton = new Button("Menu").Kind(ButtonKind.Quiet);
        menuButton.Click(() => menu.Open(menuButton));
        return new Window("With its own title")
        {
            Width = 520,
            Height = 160,
            FrameKind = WindowFrameKind.Content,
            Content = new VStack(
                new TitleBar { Icon = new Icon(Icons.Star), Subtitle = "Sample", Content = menuButton },
                new Plate(new TextBlock(() => last.Value)).Padding(16).HorizontalAlignment(HorizontalAlignment.Stretch)) { Spacing = 3 }.HorizontalAlignment(HorizontalAlignment.Stretch),
        };
    }
}
