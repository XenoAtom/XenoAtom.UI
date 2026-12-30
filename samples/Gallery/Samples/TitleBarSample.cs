// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;

namespace Gallery.Samples;

/// <summary>A window whose title belongs to the app, with a field for a search on it.</summary>
internal static class TitleBarSample
{
    public static Visual Create()
    {
        Window? window = null;
        return new Button("Open a window").Click(() =>
        {
            if (window is { Application: not null })
            {
                window.Activate();
                return;
            }

            window = new Window("Letters")
            {
                Width = 480,
                Height = 240,
                FrameKind = WindowFrameKind.Content,
                Content = new DockLayout()
                    .Top(new TitleBar
                    {
                        Icon = new Icon(Icons.Message),
                        Subtitle = "Inbox",
                        Content = new TextBox { Name = "Search", Placeholder = "Search", Width = 140 },
                    })
                    .Center(new TextBlock("Drag the window by its title.").Margin(16)),
            };
            Application.Current.Show(window);
        });
    }
}
