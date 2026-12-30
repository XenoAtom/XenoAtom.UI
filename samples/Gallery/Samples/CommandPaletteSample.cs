// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Samples;

/// <summary>All that can be done with some services, and with this window.</summary>
internal static class CommandPaletteSample
{
    public static Visual Create()
    {
        var last = new State<string>("Nothing was run");
        string[] services = ["network", "notes", "players", "sound", "updates"];

        var palette = new CommandPalette()
            .Add("Services", () => services.Select(name => CreateCommand($"Restart {name}", Icons.Sync)))
            .Add("System", () => [CreateCommand("Restart now…", Icons.Sync), CreateCommand("Lock the screen", Icons.Lock)]);

        var button = new Button(new Command("Find a command", context => palette.Open(context.Source!.Window!))
        {
            Icon = Icons.Search,
            Gesture = KeyGesture.Primary(Key.K),
        });
        return new WrapStack(button, new TextBlock(() => last.Value)) { Spacing = 12, LineSpacing = 8 };

        Command CreateCommand(string text, IconData icon)
            => new(text, () => last.Value = $"{text} was run") { Icon = icon };
    }
}
