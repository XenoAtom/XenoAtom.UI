// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>One command, in a button and with its keys.</summary>
internal static class CommandSample
{
    public static Visual Create()
    {
        var isStarred = new State<bool>(false);
        void Change() => isStarred.Value = !isStarred.Value;

        var star = new Command("Star", Change)
        {
            Icon = Icons.Star,
            Description = "Keep this take",
            Gesture = KeyGesture.Primary(Key.D),
            CheckedWhen = () => isStarred.Value,
        };

        // The same command in a button and in a menu, with its icon, its keys and its state
        var menu = new Menu(new MenuItem(star));
        var more = new Button("More");
        return new HStack(
            new Button(star),
            more.Click(() => menu.Open(more)),
            new TextBlock(() => isStarred.Value ? "Kept" : "Not kept")).Spacing(8);
    }
}
