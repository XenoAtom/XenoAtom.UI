// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The edges of a cell that get a line, see <see cref="CellWriter.Border(CellEdges, ThemeColor, CellLine)"/>.</summary>
[Flags]
public enum CellEdges
{
    /// <summary>No edge.</summary>
    None = 0,

    /// <summary>The edge where the text begins: the left one, or the right one in a language that goes from right to left.</summary>
    Start = 1,

    /// <summary>The edge above.</summary>
    Top = 2,

    /// <summary>The edge where the text ends.</summary>
    End = 4,

    /// <summary>The edge below.</summary>
    Bottom = 8,

    /// <summary>All four.</summary>
    All = Start | Top | End | Bottom,
}
