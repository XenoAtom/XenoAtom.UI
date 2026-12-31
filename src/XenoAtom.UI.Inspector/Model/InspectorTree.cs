// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>The part of the tree of an app that somebody has opened. All of it belongs to the UI thread.</summary>
internal sealed class InspectorTree(Func<TreeNode, CancellationToken, Task<IReadOnlyList<TreeNode>>> load)
{
    /// <summary>Gets the windows.</summary>
    public BindableList<TreeNode> Roots { get; } = [];

    /// <summary>Gets the keys of the open nodes.</summary>
    public ItemSelection<string> Expanded { get; } = new();

    /// <summary>Gets the key of the selected node.</summary>
    public ItemSelection<string> Selection { get; } = new();

    /// <summary>Gets the numbers of the nodes that are open and here.</summary>
    public List<int> GetOpen()
    {
        var open = new List<int>();
        Add(Roots);
        return open;

        void Add(BindableList<TreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                if (open.Count < TreeQuery.MaxOpen && node.Children is { } children && Expanded.Contains(node.Key))
                {
                    open.Add(node.Number);
                    Add(children.Items);
                }
            }
        }
    }

    /// <summary>Gets all nodes that are here, each one before those in it.</summary>
    public List<NodeInfo> GetAll()
    {
        var all = new List<NodeInfo>();
        Add(Roots);
        return all;

        void Add(BindableList<TreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                all.Add(node.Info);
                if (node.Children is { } children)
                {
                    Add(children.Items);
                }
            }
        }
    }

    /// <summary>Finds a node that is here.</summary>
    public TreeNode? Find(string key) => Find(Roots, key);

    /// <summary>Gets a node that is here and all around it, the window first. It is empty when the node is not here.</summary>
    public List<TreeNode> GetWay(string key)
    {
        var way = new List<TreeNode>();
        Find(Roots);
        way.Reverse();
        return way;

        bool Find(BindableList<TreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                if (node.Key == key || (node.Children is { } children && Find(children.Items)))
                {
                    way.Add(node);
                    return true;
                }
            }

            return false;
        }
    }

    private static TreeNode? Find(BindableList<TreeNode> nodes, string key)
    {
        foreach (var node in nodes)
        {
            if (node.Key == key)
            {
                return node;
            }

            if (node.Children is { } children && Find(children.Items, key) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Forgets all of an app.</summary>
    public void Clear()
    {
        Selection.Clear();
        Expanded.Clear();
        Roots.Clear();
    }

    /// <summary>Creates the nodes that are in one, from the answer of a call.</summary>
    /// <param name="nodes">The nodes of the answer.</param>
    /// <param name="parent">The number of the node around them, or 0 for the windows.</param>
    public IReadOnlyList<TreeNode> Create(IReadOnlyList<NodeInfo> nodes, int parent)
    {
        var parents = nodes.Select(static node => node.Parent).ToHashSet();
        return [.. nodes.Where(node => node.Parent == parent).Select(node => Create(node, node.IsCut || parents.Contains(node.Number)))];
    }

    /// <summary>Brings the tree to what the app has told. What stays the same stays as it is, so the rows, the selection and the open nodes stay too.</summary>
    /// <param name="nodes">The windows, and what is in each node of <paramref name="open"/>.</param>
    /// <param name="open">The numbers of the nodes that were open when the app was asked. Of another one that is open now, the answer does not say what is in it.</param>
    public void Update(IReadOnlyList<NodeInfo> nodes, IReadOnlyList<int> open)
    {
        var told = open.ToHashSet();
        var levels = nodes.ToLookup(static node => node.Parent);
        Update(Roots, 0);

        void Update(BindableList<TreeNode> list, int parent)
        {
            var wanted = levels[parent].ToArray();
            var keys = wanted.Select(static node => node.Node).ToHashSet();
            for (var i = list.Count - 1; i >= 0; i--)
            {
                if (!keys.Contains(list[i].Key))
                {
                    list.RemoveAt(i);
                }
            }

            for (var i = 0; i < wanted.Length; i++)
            {
                var (info, hasChildren) = (wanted[i], wanted[i].IsCut || levels.Contains(wanted[i].Number));
                var index = IndexOf(list, info.Node, i);
                if (index < 0)
                {
                    list.Insert(i, Create(info, hasChildren));
                    continue;
                }

                if (index != i)
                {
                    list.Move(index, i);
                }

                var node = list[i];
                var isOpen = Expanded.Contains(node.Key);
                if (hasChildren != node.Children is not null || (!isOpen && node.Children is { IsLoaded: true }))
                {
                    // What is in a closed node is not told any more, so it is read again when somebody opens it.
                    list[i] = Create(info, hasChildren);
                    continue;
                }

                if (node.Info != info)
                {
                    node.Info = info;
                }

                if (isOpen && node.Children is { IsLoaded: true } children && told.Contains(node.Number))
                {
                    Update(children.Items, node.Number);
                }
            }
        }
    }

    private static int IndexOf(BindableList<TreeNode> list, string key, int start)
    {
        for (var i = start; i < list.Count; i++)
        {
            if (list[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    private TreeNode Create(NodeInfo info, bool hasChildren) => new(info, hasChildren ? load : null);
}
