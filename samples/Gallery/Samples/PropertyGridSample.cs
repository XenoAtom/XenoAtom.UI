// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

internal static class PropertyGridSample
{
    public static Visual Create()
    {
        var memory = new State<int>(80);
        var restarts = new State<bool>(true);
        var level = new State<string>("Info");
        return new PropertyGrid(
            new NumberProperty<int>("Memory", memory) { Group = "Limits", Unit = "MiB", Minimum = 16, Default = 64 },
            new SwitchProperty("Restart", restarts) { Group = "Start", Default = true },
            new ChoiceProperty<string>("Log level", level, "Error", "Info", "Debug") { Group = "Start", Default = "Info" },
            new Property<double>("Share", new State<double>(.5), static share => new Slider(share)) { Group = "Start", Default = .5 }) { Width = 300, Height = 240 };
    }
}
