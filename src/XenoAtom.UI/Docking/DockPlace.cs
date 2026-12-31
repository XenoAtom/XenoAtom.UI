// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>Where a pane goes in a <see cref="DockLayout"/>. It names other panes, and never a number, so it is also right when some of them are not shown.</summary>
public readonly record struct DockPlace
{
    internal enum PlaceKind : byte
    {
        Documents,
        Group,
        Before,
        Beside,
        Tools,
        Edge,
        DocumentsEdge,
        Window,
    }

    internal PlaceKind Kind { get; private init; }

    internal DockKey Key { get; private init; }

    internal DockSide Side { get; private init; }

    internal double Length { get; private init; }

    internal SizeF64 Size { get; private init; }

    internal PointF64? Position { get; private init; }

    /// <summary>Gets whether tools at an edge stand next to the documents, and not next to the edge of the window.</summary>
    internal bool IsInner { get; init; }

    /// <summary>Gets the group of the document that was used last in the main window. This is the default value.</summary>
    public static DockPlace Documents => default;

    /// <summary>Behind the last tab of a group.</summary>
    /// <param name="key">A pane of the group.</param>
    /// <returns>The place.</returns>
    public static DockPlace With(DockKey key) => new() { Kind = PlaceKind.Group, Key = key };

    /// <summary>Before the tab of another pane.</summary>
    /// <param name="key">The other pane.</param>
    /// <returns>The place.</returns>
    public static DockPlace Before(DockKey key) => new() { Kind = PlaceKind.Before, Key = key };

    /// <summary>In a group of its own beside another one, which gives it the half of its room.</summary>
    /// <param name="key">A pane of the other group.</param>
    /// <param name="side">On which side of it.</param>
    /// <returns>The place.</returns>
    public static DockPlace Beside(DockKey key, DockSide side) => new() { Kind = PlaceKind.Beside, Key = key, Side = side };

    /// <summary>With the tools at a side of the main window, in the first group there. Without one it is a new side.</summary>
    /// <param name="side">The side.</param>
    /// <returns>The place.</returns>
    public static DockPlace Tools(DockSide side) => new() { Kind = PlaceKind.Tools, Side = side };

    /// <summary>In a group of its own at an edge of the main window, outside of the tools that are there.</summary>
    /// <param name="side">The edge.</param>
    /// <returns>The place.</returns>
    public static DockPlace Edge(DockSide side) => new() { Kind = PlaceKind.Edge, Side = side };

    /// <summary>In a group of its own at an edge of the main window.</summary>
    /// <param name="side">The edge.</param>
    /// <param name="length">How wide it is, or how high at the top and at the bottom, in units.</param>
    /// <returns>The place.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is not a positive number.</exception>
    public static DockPlace Edge(DockSide side, double length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        return new() { Kind = PlaceKind.Edge, Side = side, Length = double.IsFinite(length) ? length : throw new ArgumentOutOfRangeException(nameof(length)) };
    }

    /// <summary>In a group of its own beside all documents of the main window.</summary>
    /// <param name="side">On which side of them.</param>
    /// <returns>The place.</returns>
    public static DockPlace DocumentsEdge(DockSide side) => new() { Kind = PlaceKind.DocumentsEdge, Side = side };

    /// <summary>In a window of its own.</summary>
    /// <param name="size">The size of the window.</param>
    /// <returns>The place.</returns>
    public static DockPlace Window(SizeF64 size) => new() { Kind = PlaceKind.Window, Size = size };

    /// <summary>In a window that floats inside of the main one.</summary>
    /// <param name="place">Its corner and its size, from the corner of the docking area.</param>
    /// <returns>The place.</returns>
    public static DockPlace Floating(RectF64 place) => new() { Kind = PlaceKind.Window, Size = place.Size, Position = new PointF64(place.Left, place.Top) };
}
