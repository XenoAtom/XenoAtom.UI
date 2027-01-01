// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a cell beside the titles of a <see cref="CellGrid"/> shows of a group, see <see cref="Rendering.CellRenderer.DrawOutline"/>.</summary>
[Flags]
public enum CellOutlineParts
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>The line of the group comes from the row above, or from the column before.</summary>
    LineBefore = 1,

    /// <summary>The line of the group goes on to the row below, or to the next column. Where a line has only one of both and no button, the group ends.</summary>
    LineAfter = 2,

    /// <summary>The button that closes the group.</summary>
    Close = 4,

    /// <summary>The button that opens the group.</summary>
    Open = 8,
}
