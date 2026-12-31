// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>What moves a pointer: a mouse, a finger or a pen. A finger covers what is below it and has no place while it is up, so a control can treat it in another way.</summary>
public enum PointerKind
{
    /// <summary>A mouse or a touch pad.</summary>
    Mouse,

    /// <summary>A finger.</summary>
    Touch,

    /// <summary>A pen.</summary>
    Pen,
}
