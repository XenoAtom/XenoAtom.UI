// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What can be selected in a <see cref="CellGrid"/>.</summary>
public enum CellSelectionMode
{
    /// <summary>Nothing. The keys scroll.</summary>
    None,

    /// <summary>One cell.</summary>
    One,

    /// <summary>One range of cells, or whole rows or columns.</summary>
    Range,

    /// <summary>Several ranges, with Ctrl, or with Command on a Mac.</summary>
    Ranges,

    /// <summary>Whole rows, also several ranges of them.</summary>
    Rows,
}
