// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// What has changed in the semantic tree of one window. It is a value: it can leave the UI thread, and keeps no visual alive. Get it from
/// <see cref="SemanticUpdates.Listen"/>.
/// </summary>
/// <remarks>
/// The tree before with all updates is the tree of <see cref="Window.GetSemanticTree"/>, with two differences: <see cref="UINode.Bounds"/> is the place in the
/// node around, so a panel that moves is one node and not all that is in it, and something that is on its way is at the end of its way already.
/// </remarks>
public sealed class SemanticUpdate
{
    internal SemanticUpdate(in SnapshotWindow window) => Window = window;

    /// <summary>
    /// Gets the window as it is now. Its <see cref="SnapshotWindow.Focus"/> is always a node of the tree: the one with the keyboard or the nearest one around it,
    /// and otherwise the window.
    /// </summary>
    public SnapshotWindow Window { get; }

    /// <summary>Gets whether this is the whole tree. What the reader has of this window from before does not count any more.</summary>
    public bool IsWhole { get; internal init; }

    /// <summary>Gets whether the window is closed. Then there is nothing else in the update.</summary>
    public bool IsClosed { get; internal init; }

    /// <summary>Gets the nodes that are new or another one, each one after the one around it.</summary>
    public ImmutableArray<UINode> Nodes { get; internal init; } = [];

    /// <summary>
    /// Gets what is in a node, for each node in which something has come, gone, or changed its place in the order. A new node with nothing in it is not here.
    /// </summary>
    public ImmutableArray<SemanticChildren> Children { get; internal init; } = [];

    /// <summary>Gets the nodes that are gone. What was in one of them is here too.</summary>
    public ImmutableArray<NodeRef> Removed { get; internal init; } = [];

    /// <summary>Gets what a screen reader has to say, in the order in which the application has asked for it.</summary>
    public ImmutableArray<SemanticAnnouncement> Announcements { get; internal set; } = [];

    /// <summary>Creates the last update of a window.</summary>
    /// <param name="window">The window as the reader knows it.</param>
    internal static SemanticUpdate CreateClosed(in SnapshotWindow window) => new(window with { Focus = default, IsActive = false }) { IsClosed = true };
}
