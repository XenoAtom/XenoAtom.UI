// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>The keys that change the meaning of another key or of a pointer.</summary>
[Flags]
public enum KeyModifiers
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Shift.</summary>
    Shift = 1,

    /// <summary>Control.</summary>
    Control = 2,

    /// <summary>Alt, which is Option on a Mac.</summary>
    Alt = 4,

    /// <summary>The key of the system: the Windows key, Command on a Mac, or Super.</summary>
    System = 8,

    /// <summary>The right Alt key where it writes other characters. Then <see cref="Control"/> and <see cref="Alt"/> are not set because of it.</summary>
    AltGr = 16,
}
