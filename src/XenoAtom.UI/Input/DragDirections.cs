// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Input;

/// <summary>
/// The directions in which a finger moves something in a visual, see <see cref="Visual.TouchDrag"/>. In the others a <see cref="Controls.ScrollViewer"/> around it scrolls.
/// </summary>
[Flags]
public enum DragDirections
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>To the left and to the right.</summary>
    Horizontal = 1,

    /// <summary>Up and down.</summary>
    Vertical = 2,

    /// <summary>All.</summary>
    Both = Horizontal | Vertical,
}
