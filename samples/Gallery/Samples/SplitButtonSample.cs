// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>Most people want to install for themselves. The others find their way behind the arrow.</summary>
internal static class SplitButtonSample
{
    public static Visual Create()
    {
        var said = new State<string>("Nothing is installed");
        return new VStack(
            new SplitButton("Install", new Menu(
                new MenuItem("Install for all users", () => said.Value = "Installed for all users"),
                new MenuItem("Download only", () => said.Value = "Downloaded")))
            {
                Kind = ButtonKind.Primary,
                MenuName = "More ways to install",
            }.Click(() => said.Value = "Installed for you"),
            new TextBlock(() => said.Value)) { Spacing = 8 };
    }
}
