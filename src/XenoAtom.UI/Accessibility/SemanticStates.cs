// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Accessibility;

/// <summary>What a screen reader, a test and an agent know of a visual beside its name and value: whether it is disabled, selected, open, and so on.</summary>
[Flags]
public enum SemanticStates
{
    /// <summary>In no special one.</summary>
    None = 0,

    /// <summary>It cannot be used now.</summary>
    Disabled = 1 << 0,

    /// <summary>It has the keyboard.</summary>
    Focused = 1 << 1,

    /// <summary>It is down, such as a button under the pointer.</summary>
    Pressed = 1 << 2,

    /// <summary>It is chosen, such as an item of a list.</summary>
    Selected = 1 << 3,

    /// <summary>What is in it can be seen.</summary>
    Expanded = 1 << 4,

    /// <summary>What is in it is hidden, and can be shown.</summary>
    Collapsed = 1 << 5,

    /// <summary>Its value is wrong. <see cref="Semantics.Error"/> says why.</summary>
    Invalid = 1 << 6,

    /// <summary>It needs a value.</summary>
    Required = 1 << 7,

    /// <summary>Its value can be read, and not changed.</summary>
    ReadOnly = 1 << 8,

    /// <summary>It works on something, and changes soon.</summary>
    Busy = 1 << 9,

    /// <summary>What lies behind it cannot be used now.</summary>
    Modal = 1 << 10,

    /// <summary>
    /// A screen reader says it when it comes and when its name changes, although nobody has gone there, such as a <see cref="Toast"/>. Only for what a person must not miss:
    /// <see cref="Role.Alert"/> also interrupts what the reader says now.
    /// </summary>
    Live = 1 << 11,
}
