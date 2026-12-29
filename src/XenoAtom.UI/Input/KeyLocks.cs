// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>
/// The keys that stay on. They are not in <see cref="KeyModifiers"/>, so a shortcut also works while Caps Lock is on.
/// </summary>
[Flags]
public enum KeyLocks
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Caps Lock.</summary>
    Caps = 1,

    /// <summary>Num Lock.</summary>
    Num = 2,

    /// <summary>Scroll Lock.</summary>
    Scroll = 4,
}
