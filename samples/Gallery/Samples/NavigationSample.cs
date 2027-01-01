// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The folders of a mailbox beside the open one. When there is little room, only the icons stay.</summary>
internal static class NavigationSample
{
    private sealed record Folder(string Name, string Group, IconData Icon);

    public static Visual Create()
    {
        var inbox = new Folder("Inbox", "Mail", Icons.Inbox);
        var unread = new State<int>(3);
        var open = new State<Folder>(inbox);
        var hasRoom = new State<bool>(true);
        var folders = new NavigationList<Folder>(open, inbox, new Folder("Sent", "Mail", Icons.Send), new Folder("Trash", "Mail", Icons.Trash), new Folder("Work", "Tags", Icons.Tag))
        {
            Name = "Folders",
            ItemText = static folder => folder.Name,
            ItemIcon = static folder => folder.Icon,
            ItemGroup = static folder => folder.Group,
            ItemNumber = folder => folder == inbox && unread.Value > 0 ? unread.Value : null,
            UrgentWhen = static _ => true,
        }.ShowsNames(hasRoom);
        return new EdgeLayout()
            .Left(new Plate(folders) { IsQuiet = true, Padding = default, Margin = new InsetsF64(0, 0, 8, 0) }.Width(() => hasRoom.Value ? 160 : 44))
            .Center(new VStack(
                new TextBlock(() => open.Value.Name).Kind(TextKind.Title),
                new Switch("Names").IsOn(hasRoom),
                new Button("Read one").IsEnabled(() => unread.Value > 0).Click(() => unread.Value--)) { Spacing = 8 });
    }
}
