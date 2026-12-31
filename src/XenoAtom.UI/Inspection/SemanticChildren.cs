// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>
/// Which nodes are directly in a node now, in the order in which they are drawn. A bridge to a screen reader changes its own tree with it, see
/// <see cref="SemanticUpdate.Children"/>.
/// </summary>
/// <param name="Parent">The <see cref="UINode.Number"/> of the node.</param>
/// <param name="Nodes">The numbers of the nodes in it.</param>
public readonly record struct SemanticChildren(int Parent, ImmutableArray<int> Nodes);
