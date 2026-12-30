// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using XenoAtom.UI.Accessibility;

namespace XenoAtom.UI.Inspection;

/// <summary>The semantic tree of a window as the readers know it.</summary>
internal sealed class SemanticWindow(SemanticUpdates updates, Window window)
{
    private readonly SnapshotBuilder _builder = new(updates);
    private readonly Dictionary<int, SemanticRun> _runs = [];
    private readonly HashSet<int> _changedParents = [];

    // The layers are no children, and nobody notifies a run of them.
    private readonly List<(Layer Layer, RectF64? Place)> _layers = [];
    private Tree _tree = new();
    private Tree _next = new();
    private SnapshotWindow _state;
    private ImmutableArray<SemanticAnnouncement> _announcements = [];
    private int _version;
    private bool _isInvalid = true;

    public Window Window => window;

    /// <summary>Gets the number of visuals that are described.</summary>
    public int RunCount => _runs.Count;

    /// <summary>Something that the tree is made from is another one.</summary>
    public void Invalidate()
    {
        _isInvalid = true;
        updates.OnInvalidated();
    }

    /// <summary>The next update has something to say.</summary>
    public void Announce(in SemanticAnnouncement announcement)
    {
        _announcements = _announcements.Add(announcement);
        updates.OnInvalidated();
    }

    /// <summary>Gets what a visual says.</summary>
    public ref readonly Semantics Get(Visual visual)
    {
        ref var run = ref CollectionsMarshal.GetValueRefOrAddDefault(_runs, visual.Number, out _);
        run ??= new SemanticRun(this, visual);

        // To describe it can end another run, but not add one.
        return ref run.Semantics;
    }

    /// <summary>A visual leaves the window.</summary>
    public void Forget(Visual visual)
    {
        if (_runs.Remove(visual.Number, out var run))
        {
            run.Dispose();
            Invalidate();
        }
    }

    public void Dispose()
    {
        foreach (var run in _runs.Values)
        {
            run.Dispose();
        }

        _runs.Clear();
    }

    /// <summary>Brings the tree up to date.</summary>
    /// <returns>What has changed and what is to say, or <see langword="null"/>.</returns>
    public SemanticUpdate? Update()
    {
        var update = UpdateTree();
        if (!_announcements.IsEmpty)
        {
            (update ??= new SemanticUpdate(_state)).Announcements = _announcements;
            _announcements = [];
        }

        return update;
    }

    private SemanticUpdate? UpdateTree()
    {
        if (!HasOtherLayers() && !_isInvalid)
        {
            return null;
        }

        // A run that is invalid from here on counts for the next time.
        _isInvalid = false;
        var isWhole = _tree.Entries.Count == 0 || _version != window.NodeVersion;
        _version = window.NodeVersion;
        _next.Fill(_builder.Describe(window));
        (_tree, _next) = (_next, _tree);
        var state = CreateState();

        // Another scene alone is no news.
        var isOther = state with { Scene = _state.Scene } != _state;
        _state = state;
        if (isWhole)
        {
            return CreateWhole();
        }

        var update = Compare(_next, _tree);
        return isOther || update is not null ? update ?? new SemanticUpdate(state) : null;
    }

    /// <summary>Gets the whole tree as the other readers know it.</summary>
    public SemanticUpdate CreateWhole()
    {
        _changedParents.Clear();
        var nodes = ImmutableArray.CreateBuilder<UINode>(_tree.Entries.Count);
        foreach (ref readonly var entry in CollectionsMarshal.AsSpan(_tree.Entries))
        {
            nodes.Add(entry.Node);
            _changedParents.Add(entry.Node.Parent);
        }

        return new SemanticUpdate(_state) { IsWhole = true, Nodes = nodes.MoveToImmutable(), Children = GetChildren(_tree) };
    }

    public SemanticUpdate CreateClosed() => SemanticUpdate.CreateClosed(_state);

    private bool HasOtherLayers()
    {
        var layers = window.Layers;
        var isOther = layers.Count != _layers.Count;
        for (var i = 0; i < layers.Count && !isOther; i++)
        {
            isOther = !ReferenceEquals(_layers[i].Layer, layers[i]) || _layers[i].Place != layers[i].WindowPlace;
        }

        if (isOther)
        {
            _layers.Clear();
            for (var i = 0; i < layers.Count; i++)
            {
                _layers.Add((layers[i], layers[i].WindowPlace));
            }
        }

        return isOther;
    }

    private SnapshotWindow CreateState()
    {
        // The keyboard can be in a part that says nothing.
        var focused = window.Bind.FocusedVisual.Peek();
        while (focused is not null && !_tree.Indices.ContainsKey(focused.Number))
        {
            focused = focused.Parent;
        }

        return new SnapshotWindow(window.GetNodeRef(), window.SceneNumber, window.Bind.Size.Peek(), window.Bind.Scale.Peek(), window.IsActive, (focused ?? window).GetNodeRef());
    }

    private SemanticUpdate? Compare(Tree before, Tree after)
    {
        _changedParents.Clear();
        ImmutableArray<UINode>.Builder? nodes = null;
        foreach (ref readonly var entry in CollectionsMarshal.AsSpan(after.Entries))
        {
            var isNew = !before.Indices.TryGetValue(entry.Node.Number, out var index);
            var old = isNew ? default : before.Entries[index];
            if (isNew || old.Node != entry.Node)
            {
                (nodes ??= ImmutableArray.CreateBuilder<UINode>()).Add(entry.Node);
            }

            if (isNew || old.Node.Parent != entry.Node.Parent || old.Previous != entry.Previous)
            {
                _changedParents.Add(entry.Node.Parent);
                _changedParents.Add(old.Node.Parent);
            }
        }

        ImmutableArray<NodeRef>.Builder? removed = null;
        foreach (ref readonly var entry in CollectionsMarshal.AsSpan(before.Entries))
        {
            if (!after.Indices.ContainsKey(entry.Node.Number))
            {
                (removed ??= ImmutableArray.CreateBuilder<NodeRef>()).Add(entry.Node.Target);

                // It can have been the last one in its parent, so that no other one has a new neighbor.
                _changedParents.Add(entry.Node.Parent);
            }
        }

        return nodes is null && removed is null && _changedParents.Count == 0
            ? null
            : new SemanticUpdate(_state) { Nodes = nodes?.DrainToImmutable() ?? [], Removed = removed?.DrainToImmutable() ?? [], Children = GetChildren(after) };
    }

    /// <summary>Gets what is in each of the changed parents that are in a tree, in the order of the tree.</summary>
    private ImmutableArray<SemanticChildren> GetChildren(Tree tree)
    {
        if (_changedParents.Count == 0)
        {
            return [];
        }

        var all = ImmutableArray.CreateBuilder<SemanticChildren>();
        foreach (ref readonly var entry in CollectionsMarshal.AsSpan(tree.Entries))
        {
            if (!_changedParents.Contains(entry.Node.Number))
            {
                continue;
            }

            var count = 0;
            for (var child = entry.LastChild; child != 0; child = tree.Entries[tree.Indices[child]].Previous)
            {
                count++;
            }

            var children = new int[count];
            for (var child = entry.LastChild; child != 0; child = tree.Entries[tree.Indices[child]].Previous)
            {
                children[--count] = child;
            }

            all.Add(new SemanticChildren(entry.Node.Number, ImmutableCollectionsMarshal.AsImmutableArray(children)));
        }

        return all.DrainToImmutable();
    }

    /// <summary>A node with the numbers of the one before it in its parent, and of the last one in it, or 0.</summary>
    private record struct Entry(UINode Node, int Previous, int LastChild);

    /// <summary>The nodes in the order of a snapshot. Two of them take turns, so nothing is allocated when nothing has changed.</summary>
    private sealed class Tree
    {
        public List<Entry> Entries { get; } = [];

        public Dictionary<int, int> Indices { get; } = [];

        public void Fill(ReadOnlySpan<UINode> nodes)
        {
            Entries.Clear();
            Indices.Clear();
            foreach (ref readonly var node in nodes)
            {
                var previous = 0;
                if (Indices.TryGetValue(node.Parent, out var parent))
                {
                    ref var around = ref CollectionsMarshal.AsSpan(Entries)[parent];
                    (previous, around.LastChild) = (around.LastChild, node.Number);
                }

                Indices.Add(node.Number, Entries.Count);
                Entries.Add(new Entry(node, previous, LastChild: 0));
            }
        }
    }
}
