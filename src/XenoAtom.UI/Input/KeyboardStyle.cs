// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>Says which key is the main one for shortcuts, and how the keys are written.</summary>
public enum KeyboardStyle
{
    /// <summary><c>Ctrl+Shift+S</c>, and <c>Win</c> for the key of the system.</summary>
    Windows,

    /// <summary><c>⇧⌘S</c>.</summary>
    Mac,

    /// <summary><c>Ctrl+Shift+S</c>, and <c>Super</c> for the key of the system.</summary>
    Linux,
}
