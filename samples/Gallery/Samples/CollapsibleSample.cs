// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>The settings of a service. One part is open, and the others say in a word what is in them.</summary>
internal static class CollapsibleSample
{
    public static Visual Create()
    {
        var restarts = new State<double>(3);
        var hasNetwork = new State<bool>(true);
        return new Plate(new Accordion(
            new Collapsible("Restart", new Field("Attempts", new NumberBox<double>(restarts) { Minimum = 0, Maximum = 10 })) { IsExpanded = true }
                .Summary(() => restarts.Value == 0 ? "never" : $"at most {restarts.Value} times"),
            new Collapsible("Permissions", () => new CheckBox("Use the network").IsOn(hasNetwork))
                .Summary(() => hasNetwork.Value ? "network" : "none"),
            new Collapsible("Environment", static () => new TextBlock("No variables")) { Summary = "empty" }))
        {
            Padding = new InsetsF64(12, 0),
        };
    }
}
