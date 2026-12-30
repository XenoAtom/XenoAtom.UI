// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.AccessKit;

/// <summary>What goes to AccessKit at once.</summary>
/// <param name="Root">The window.</param>
/// <param name="Focus">The node with the keyboard. It is always in the tree.</param>
/// <param name="IsWhole">Whether it is the whole tree.</param>
/// <param name="Nodes">The nodes that are new or another one. AccessKit forgets the ones that are in no other node any more.</param>
internal sealed record AccessUpdate(ulong Root, ulong Focus, bool IsWhole, List<AccessNode> Nodes)
{
    /// <summary>Gets a window with nothing in it.</summary>
    public static AccessUpdate Empty { get; } = new(1, 1, IsWhole: true, [new AccessNode { Id = 1, Role = Interop.accesskit.accesskit_role.ACCESSKIT_ROLE_WINDOW }]);
}
