// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Inspection;

/// <summary>The semantic tree of one window on the side of a reader: the first update and all that came after it. It belongs to no thread.</summary>
internal sealed class SemanticTree
{
    private readonly Dictionary<int, UINode> _nodes = [];
    private readonly Dictionary<int, ImmutableArray<int>> _children = [];

    /// <summary>Gets the window as it was with the last update.</summary>
    public SnapshotWindow Window { get; private set; }

    /// <summary>Gets the number of nodes. There is none before the first update and after the window has closed.</summary>
    public int Count => _nodes.Count;

    /// <summary>Takes an update of the window.</summary>
    public void Apply(SemanticUpdate update)
    {
        Window = update.Window;
        if (update.IsWhole || update.IsClosed)
        {
            _nodes.Clear();
            _children.Clear();
        }

        foreach (var node in update.Removed)
        {
            _nodes.Remove(node.Number);
            _children.Remove(node.Number);
        }

        foreach (var node in update.Nodes)
        {
            _nodes[node.Number] = node;
        }

        foreach (var (parent, children) in update.Children)
        {
            _children[parent] = children;
        }
    }

    /// <summary>Finds a node by its number.</summary>
    public bool TryGet(int number, out UINode node) => _nodes.TryGetValue(number, out node);

    /// <summary>Gets what is in a node.</summary>
    public ImmutableArray<int> GetChildren(int number) => _children.TryGetValue(number, out var children) ? children : [];

    /// <summary>Gets the same as a snapshot of this moment, with the places in the window.</summary>
    public UISnapshot ToSnapshot()
    {
        var nodes = ImmutableArray.CreateBuilder<UINode>(_nodes.Count);
        if (_nodes.Count > 0)
        {
            Add(Window.Target.Number, default);
        }

        return new UISnapshot(SnapshotTree.Semantic, [Window], nodes.DrainToImmutable());

        void Add(int number, SizeF64 origin)
        {
            var node = _nodes[number];
            node = node with { Bounds = node.Bounds.Offset(origin) };
            nodes.Add(node);
            foreach (var child in GetChildren(number))
            {
                Add(child, new SizeF64(node.Bounds.Left, node.Bounds.Top));
            }
        }
    }
}
