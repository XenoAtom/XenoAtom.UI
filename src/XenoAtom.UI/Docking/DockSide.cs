// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>A side of something that is docked. From right to left everything is mirrored, and <see cref="Left"/> is where a line begins.</summary>
public enum DockSide
{
    /// <summary>Where a line begins.</summary>
    Left,

    /// <summary>Above.</summary>
    Top,

    /// <summary>Where a line ends.</summary>
    Right,

    /// <summary>Below.</summary>
    Bottom,
}

/// <summary>Which corners belong to the tools above and below. The others belong to the tools at the left and at the right.</summary>
[Flags]
public enum DockCorners
{
    /// <summary>The tools at the left and at the right go from the top to the bottom, and those above and below are only as wide as the documents.</summary>
    None = 0,

    /// <summary>The tools above begin at the left edge.</summary>
    TopLeft = 1,

    /// <summary>The tools above end at the right edge.</summary>
    TopRight = 2,

    /// <summary>The tools below begin at the left edge.</summary>
    BottomLeft = 4,

    /// <summary>The tools below end at the right edge.</summary>
    BottomRight = 8,

    /// <summary>The tools above go over the whole width.</summary>
    Top = TopLeft | TopRight,

    /// <summary>The tools below go over the whole width.</summary>
    Bottom = BottomLeft | BottomRight,
}
