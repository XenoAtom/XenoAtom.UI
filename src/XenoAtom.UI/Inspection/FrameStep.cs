// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>The steps of a frame, to say on which one its time was spent, see <see cref="LateFrame.Step"/>.</summary>
public enum FrameStep
{
    /// <summary>It moves what moves by itself, and puts the pictures of the scene together.</summary>
    Draw,

    /// <summary>The window system draws the frame and shows it. When it waits for the display or for the GPU, this counts too.</summary>
    Present,

    /// <summary>The GPU draws the frame, while the window thread goes on.</summary>
    Gpu,
}
