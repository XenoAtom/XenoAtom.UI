// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>What is directly in a node, in the order in which it is drawn.</summary>
/// <param name="Parent">The <see cref="UINode.Number"/> of the node.</param>
/// <param name="Nodes">The numbers of the nodes in it.</param>
public readonly record struct SemanticChildren(int Parent, ImmutableArray<int> Nodes);
