// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The state that a <see cref="Lamp"/> shows. The theme has a color for each, so an app says what is true and names no color.</summary>
public enum LampState
{
    /// <summary>It does not run. The lamp is an empty square.</summary>
    Off,

    /// <summary>It runs, or it is good.</summary>
    Ok,

    /// <summary>It works on something now.</summary>
    Busy,

    /// <summary>Somebody should look at it.</summary>
    Caution,

    /// <summary>It has failed.</summary>
    Fault,
}
