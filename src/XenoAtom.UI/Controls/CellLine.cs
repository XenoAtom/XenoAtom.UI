// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>What a line at the edge of a cell looks like, see <see cref="CellWriter.Border(CellEdges, ThemeColor, CellLine)"/>.</summary>
public enum CellLine
{
    /// <summary>A thin line.</summary>
    Thin,

    /// <summary>A line of twice the width.</summary>
    Medium,

    /// <summary>A line of three times the width.</summary>
    Thick,

    /// <summary>Two thin lines, as below the total of a bill.</summary>
    Double,

    /// <summary>A thin line of dashes.</summary>
    Dashed,
}
