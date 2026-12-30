// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Samples;

/// <summary>A service that a person starts and stops.</summary>
internal static class LampSample
{
    public static Visual Create()
    {
        var isRunning = new State<bool>(true);
        return new HStack(
            new Button(new TextBlock(() => isRunning.Value ? "Stop" : "Start")).Click(() => isRunning.Value = !isRunning.Value),
            new Lamp().Text(() => isRunning.Value ? "Running" : "Stopped").State(() => isRunning.Value ? LampState.Ok : LampState.Off)) { Spacing = 12 };
    }
}
