// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What somebody does with the cells of a <see cref="CellGrid"/>, see <see cref="CellChange"/>.</summary>
public enum CellChangeKind
{
    /// <summary>Somebody has written in a cell. With Ctrl+Enter it goes into all selected ones.</summary>
    Edit,

    /// <summary>The cells become empty.</summary>
    Clear,

    /// <summary>The clipboard goes into the cells.</summary>
    Paste,

    /// <summary>What is in some cells goes on in those beside them.</summary>
    Fill,

    /// <summary>What is in some cells goes to others, or a copy of it.</summary>
    Move,

    /// <summary>A <see cref="CellHistory"/> takes a change back, or does it again.</summary>
    Restore,
}
