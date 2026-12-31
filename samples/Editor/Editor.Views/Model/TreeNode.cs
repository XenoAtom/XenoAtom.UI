// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Editor.Model;

/// <summary>A file or a folder in the tree. One with another name is another node.</summary>
public sealed class TreeNode
{
    internal TreeNode(WorkFolder owner, TreeNode? parent, WalkedEntry entry)
    {
        (Parent, Name, IsFolder, IsLink, IsIgnored) = (parent, entry.Entry.Name, entry.Entry.IsFolder, entry.Entry.IsLink, entry.IsIgnored);
        Way = $"{parent?.Way}{Name}{(IsFolder ? "/" : "")}";
        Kind = FileKind.Get(Name);
        Children = IsFolder ? new LazyItems<TreeNode>(token => owner.ReadAsync(this, token)) : null;
    }

    /// <summary>Gets the folder with it, or <see langword="null"/> for what is in the open one.</summary>
    public TreeNode? Parent { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its path from the open folder on, with <c>/</c> between its parts, and at the end when it is a folder.</summary>
    public string Way { get; }

    /// <summary>Gets whether it is a folder.</summary>
    public bool IsFolder { get; }

    /// <summary>Gets whether it is a link.</summary>
    public bool IsLink { get; }

    /// <summary>Gets whether a <c>.gitignore</c> leaves it out.</summary>
    public bool IsIgnored { get; }

    /// <summary>Gets the kind of a file.</summary>
    public FileKind Kind { get; }

    /// <summary>Gets what is in a folder, or <see langword="null"/> for a file.</summary>
    public LazyItems<TreeNode>? Children { get; }

    /// <summary>Gets or sets the rules that count in a folder.</summary>
    internal IgnoreRules? Rules { get; set; }

    /// <summary>Gets or sets how often the folder was read again. Only the last answer counts.</summary>
    internal int ReadCount { get; set; }

    /// <inheritdoc/>
    public override string ToString() => Way;

    internal bool IsSame(WalkedEntry entry) => Name == entry.Entry.Name && IsFolder == entry.Entry.IsFolder && IsLink == entry.Entry.IsLink && IsIgnored == entry.IsIgnored;
}
