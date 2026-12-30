// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Gallery.Samples;

/// <summary>What goes on, what was measured, and what the keys do.</summary>
internal static class StatusBarSample
{
    public static Visual Create()
    {
        var failed = new State<int>(1);
        var repair = new Command("Repair", () => failed.Value = 0)
        {
            Gesture = KeyGesture.Primary(Key.R),
            Importance = CommandImportance.High,
            CanExecute = () => failed.Value > 0,
        };

        var bar = new StatusBar(
            new StatusItem("45 running") { Lamp = LampState.Ok },
            new StatusItem(repair).Text(() => $"{failed.Value} failed").Lamp(() => failed.Value > 0 ? LampState.Fault : LampState.Off))
        {
            ShowsKeys = true,
        }.End(new StatusItem("MEM") { Value = "412", Unit = "MiB" });

        var view = new VStack(new Button("Break").Click(() => failed.Value++), bar).Spacing(8);
        view.Commands.Add(repair);
        return view;
    }
}
