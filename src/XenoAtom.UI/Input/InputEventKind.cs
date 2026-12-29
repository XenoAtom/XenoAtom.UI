// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>What an <see cref="InputEvent"/> says.</summary>
public enum InputEventKind
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>The pointer is at another place.</summary>
    PointerMoved,

    /// <summary>A button of the pointer went down.</summary>
    PointerPressed,

    /// <summary>A button of the pointer went up.</summary>
    PointerReleased,

    /// <summary>The pointer is not over the window any more.</summary>
    PointerLeft,

    /// <summary>The system took the pointer away, so no <see cref="PointerReleased"/> will come.</summary>
    PointerCanceled,

    /// <summary>A key went down, or is held down.</summary>
    KeyDown,

    /// <summary>A key went up.</summary>
    KeyUp,

    /// <summary>The window has got the keyboard.</summary>
    Activated,

    /// <summary>The window has lost the keyboard.</summary>
    Deactivated,
}
