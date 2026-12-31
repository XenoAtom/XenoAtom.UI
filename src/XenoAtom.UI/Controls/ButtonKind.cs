// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>How much a button matters among those beside it, and whether it destroys something. The renderer gives each kind its look.</summary>
public enum ButtonKind
{
    /// <summary>One of several actions.</summary>
    Normal,

    /// <summary>The main action. A window or a dialog has one.</summary>
    Primary,

    /// <summary>An action that stays in the background, such as those of a toolbar or the places of a side bar. When the pointer leaves it, its light ends at once: in a row of them there is no trail.</summary>
    Quiet,

    /// <summary>An action that destroys something.</summary>
    Danger,
}
