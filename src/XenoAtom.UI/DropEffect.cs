// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// Whether a drop copies, moves or links what was dragged. <see cref="DragData.Allowed"/> has what the source allows, and <see cref="DropEvent.Effect"/> what the target makes
/// of it.
/// </summary>
[Flags]
public enum DropEffect
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>It is there twice.</summary>
    Copy = 1,

    /// <summary>It goes from where it was to where it is dropped.</summary>
    Move = 2,

    /// <summary>It stays where it was, and the other place knows it.</summary>
    Link = 4,
}
