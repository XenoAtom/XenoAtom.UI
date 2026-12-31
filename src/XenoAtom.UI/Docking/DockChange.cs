// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

/// <summary>What has happened to a pane, for <see cref="DockView.Changed"/>.</summary>
/// <param name="Pane">The pane.</param>
/// <param name="Kind">What has happened.</param>
public readonly record struct DockChange(DockPane Pane, DockChangeKind Kind);

/// <summary>What can happen to a pane.</summary>
public enum DockChangeKind
{
    /// <summary>It was opened.</summary>
    Opened,

    /// <summary>It was closed.</summary>
    Closed,

    /// <summary>It has gone to another group, another side or another window.</summary>
    Moved,
}
