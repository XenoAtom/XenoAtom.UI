// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>The buttons of a pointer that are down.</summary>
[Flags]
public enum PointerButtons
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary><see cref="PointerButton.Left"/>.</summary>
    Left = 1,

    /// <summary><see cref="PointerButton.Middle"/>.</summary>
    Middle = 2,

    /// <summary><see cref="PointerButton.Right"/>.</summary>
    Right = 4,

    /// <summary><see cref="PointerButton.Back"/>.</summary>
    Back = 8,

    /// <summary><see cref="PointerButton.Forward"/>.</summary>
    Forward = 16,
}
