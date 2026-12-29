// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>A button of a mouse. A finger and a pen are the left one.</summary>
public enum PointerButton
{
    /// <summary>None: the pointer only moves.</summary>
    None,

    /// <summary>The main button.</summary>
    Left,

    /// <summary>The wheel, or the button in the middle.</summary>
    Middle,

    /// <summary>The button for a menu.</summary>
    Right,

    /// <summary>The button that goes back.</summary>
    Back,

    /// <summary>The button that goes forward.</summary>
    Forward,
}
