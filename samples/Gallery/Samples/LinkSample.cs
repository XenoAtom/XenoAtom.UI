// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A link to the web, one to a mail, and one to another place of the app.</summary>
internal static class LinkSample
{
    public static Visual Create()
    {
        var isShown = new State<bool>(false);
        return new VStack(
            new Link("The project", new Uri("https://github.com/XenoAtom/XenoAtom.UI")),
            new Link("Write to us", new Uri("mailto:somebody@example.com")),
            new Link("Show more").Text(() => isShown.Value ? "Show less" : "Show more").Click(() => isShown.Value = !isShown.Value),
            new If(() => isShown.Value, static () => "A link can lead to a place in the app.")) { Spacing = 8 };
    }
}
