// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a press in a <see cref="CellGrid"/> does.</summary>
internal enum CellHand
{
    /// <summary>It selects cells.</summary>
    Selects,

    /// <summary>It holds the handle at the corner of the selected range, and goes on with its cells.</summary>
    Fills,

    /// <summary>It holds the frame of the selected range, and moves its cells.</summary>
    Moves,

    /// <summary>It holds the titles of the selected rows or columns, and moves these.</summary>
    MovesLines,

    /// <summary>It gives cells to a formula in work.</summary>
    Points,
}
