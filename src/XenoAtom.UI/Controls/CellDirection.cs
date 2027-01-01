// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>A way from one cell to the next one.</summary>
public enum CellDirection
{
    /// <summary>To the row above.</summary>
    Up,

    /// <summary>To the row below.</summary>
    Down,

    /// <summary>To the column before: to the left, or to the right in a language that goes from right to left.</summary>
    Start,

    /// <summary>To the next column.</summary>
    End,
}
