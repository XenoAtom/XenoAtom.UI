// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>What <see cref="AppInspector.ShowOverlay(Window, OverlayContent)"/> shows. Several can be shown together.</summary>
[Flags]
public enum OverlayContent
{
    /// <summary>The statistics of the window.</summary>
    Statistics = 1,

    /// <summary>The visual under the pointer: its type, id and number, its place and size, its margin and padding, and what it reads.</summary>
    Visual = 2,

    /// <summary>
    /// A frame around each group that was recorded since the app was last at rest, with how many times. The frame has a strong color when the group was
    /// recorded since the last picture. So work that nobody needs is seen without a number. The pixels that the last frame of the app has changed have a color, when the window system
    /// tells them.
    /// </summary>
    Redraws = 4,
}
