// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>The tools at one side of a <see cref="DockLayout"/>.</summary>
/// <param name="Content">The groups there. Several can stand above each other.</param>
/// <param name="Length">How wide the side is, and at the top and at the bottom how high, in units. The window can be too small for it.</param>
public sealed record DockTools(DockNode Content, double Length);

/// <summary>A window beside the main one that belongs to a <see cref="DockLayout"/>.</summary>
/// <param name="Content">What is in it.</param>
/// <param name="Size">The size with which it opens for the first time. Afterwards the window system knows its size and its place.</param>
public sealed record DockWindow(DockNode Content, SizeF64 Size)
{
    /// <summary>Gets the name under which the window system knows its size and its place, or an empty text until it is in a layout.</summary>
    public string Id { get; init; } = "";

    /// <summary>
    /// Gets where it floats inside of the main window, from the corner of the docking area, or <see langword="null"/> for a window of the system. Where only one window is
    /// possible, all of them float.
    /// </summary>
    public PointF64? Place { get; init; }
}
