// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>What a visual is for somebody who does not see it.</summary>
public enum Role
{
    /// <summary>Nothing that counts, such as a panel. Only what is in it does.</summary>
    None,

    /// <summary>A window.</summary>
    Window,

    /// <summary>Visuals that belong together.</summary>
    Group,

    /// <summary>A text.</summary>
    Text,

    /// <summary>A button.</summary>
    Button,
}
