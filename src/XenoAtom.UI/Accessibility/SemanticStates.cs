// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>In which state a visual is.</summary>
[Flags]
public enum SemanticStates
{
    /// <summary>In no special one.</summary>
    None = 0,

    /// <summary>It cannot be used now.</summary>
    Disabled = 1,

    /// <summary>It has the keyboard.</summary>
    Focused = 2,

    /// <summary>It is down, such as a button under the pointer.</summary>
    Pressed = 4,
}
