// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>A pane in a <see cref="DockGroup"/>, as the layout knows it.</summary>
/// <param name="Key">Its name.</param>
public readonly record struct DockItem(DockKey Key)
{
    /// <summary>Gets whether its tab stands before those that are not pinned, and stays when all others are closed.</summary>
    public bool IsPinned { get; init; }

    /// <summary>Gets whether the next document that is only looked at takes its place. A group has at most one.</summary>
    public bool IsPreview { get; init; }

    /// <summary>Gets whether it is not there now. The layout keeps its place, and it comes back to it.</summary>
    public bool IsClosed { get; init; }

    /// <summary>Makes an item of a name.</summary>
    /// <param name="name">The name.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public static implicit operator DockItem(string name) => new(new DockKey(name));

    /// <summary>Makes an item of a key.</summary>
    /// <param name="key">The key.</param>
    public static implicit operator DockItem(DockKey key) => new(key);
}
