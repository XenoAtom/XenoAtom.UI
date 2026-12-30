// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>A node in the tree of the window. When something comes into it for the first time, another object with the same key takes its place.</summary>
internal sealed class TreeNode
{
    private readonly State<NodeInfo> _info;

    public TreeNode(NodeInfo info, Func<TreeNode, CancellationToken, Task<IReadOnlyList<TreeNode>>>? load)
    {
        (Key, Number, _info) = (info.Node, info.Number, new State<NodeInfo>(info));
        Children = load is null ? null : new LazyItems<TreeNode>(token => load(this, token));
    }

    /// <summary>Gets the node as a call names it.</summary>
    public string Key { get; }

    public int Number { get; }

    /// <summary>Gets or sets what the app has told last. A row follows it.</summary>
    public NodeInfo Info
    {
        get => _info.Value;
        set => _info.Value = value;
    }

    /// <summary>Gets what is in it, or <see langword="null"/> when nothing is.</summary>
    public LazyItems<TreeNode>? Children { get; }
}
