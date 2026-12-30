// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>In which directions a <see cref="ScrollViewer"/> scrolls.</summary>
[Flags]
public enum ScrollDirections
{
    /// <summary>In none. What has no room is cut off.</summary>
    None = 0,

    /// <summary>To the left and to the right.</summary>
    Horizontal = 1,

    /// <summary>Up and down.</summary>
    Vertical = 2,

    /// <summary>In both.</summary>
    Both = Horizontal | Vertical,
}
