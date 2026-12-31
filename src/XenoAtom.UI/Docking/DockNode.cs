// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;

namespace XenoAtom.UI.Docking;

/// <summary>A part of a <see cref="DockLayout"/>: a <see cref="DockGroup"/>, or a <see cref="DockSplit"/> with others in it. It does not change.</summary>
public abstract class DockNode
{
    private protected DockNode(int id) => Id = id;

    /// <summary>Gets the number by which a view finds the same part again in the next layout, or 0 while it is in none.</summary>
    internal int Id { get; }

    /// <summary>Makes a group of one pane.</summary>
    /// <param name="name">The name of the pane.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    public static implicit operator DockNode(string name) => new DockGroup([name]);
}

/// <summary>Panes on top of each other, with a tab for each one.</summary>
public sealed class DockGroup : DockNode, IEquatable<DockGroup>
{
    /// <summary>Initializes a new instance of the <see cref="DockGroup"/> class. The first pane is open.</summary>
    /// <param name="items">The panes, in the order of their tabs.</param>
    public DockGroup(params ImmutableArray<DockItem> items) : this(0, items.IsDefault ? [] : items, null, isFolded: false)
    {
    }

    internal DockGroup(int id, ImmutableArray<DockItem> items, DockKey? selected, bool isFolded)
        : base(id) => (Items, Selected, IsFolded) = (items, selected, isFolded);

    /// <summary>Gets the panes, in the order of their tabs. Those that are pinned come first.</summary>
    public ImmutableArray<DockItem> Items { get; }

    /// <summary>Gets the pane whose tab is open, or <see langword="null"/> when all are closed. In a layout that was read, it can be one that the app does not know yet.</summary>
    public DockKey? Selected { get; }

    /// <summary>Gets whether tools at a side are folded to their icons.</summary>
    public bool IsFolded { get; }

    /// <summary>Gets the place of a pane, or -1.</summary>
    internal int IndexOf(DockKey key)
    {
        for (var i = 0; i < Items.Length; i++)
        {
            if (Items[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    internal DockGroup With(ImmutableArray<DockItem> items, DockKey? selected) => new(Id, items, selected, IsFolded);

    internal DockGroup Folded(bool isFolded) => isFolded == IsFolded ? this : new(Id, Items, Selected, isFolded);

    /// <inheritdoc/>
    public bool Equals(DockGroup? other) => other is not null && Selected == other.Selected && IsFolded == other.IsFolded && Items.AsSpan().SequenceEqual(other.Items.AsSpan());

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as DockGroup);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Items.Length, Selected);

    /// <inheritdoc/>
    public override string ToString() => $"[{string.Join(", ", Items.Select(item => $"{item.Key}{(item.IsClosed ? " (closed)" : item.Key == Selected ? "*" : "")}"))}]{(IsFolded ? " folded" : "")}";
}

/// <summary>Parts beside each other, or one below the other, with seams between them.</summary>
public sealed class DockSplit : DockNode, IEquatable<DockSplit>
{
    /// <summary>Initializes a new instance of the <see cref="DockSplit"/> class.</summary>
    /// <param name="isVertical">Whether the parts stand one below the other.</param>
    /// <param name="children">The parts, the first one at the start of a line or at the top.</param>
    /// <param name="shares">How much of the room each of them has. Only their proportions count. Without them all get the same.</param>
    /// <exception cref="ArgumentException">There is another number of shares than of parts.</exception>
    public DockSplit(bool isVertical, ImmutableArray<DockNode> children, ImmutableArray<double> shares = default) : this(0, isVertical, children, shares)
    {
        if (!shares.IsDefaultOrEmpty && shares.Length != children.Length)
        {
            throw new ArgumentException($"There are {children.Length} parts and {shares.Length} shares.", nameof(shares));
        }
    }

    /// <summary>Makes parts beside each other that get the same room.</summary>
    /// <param name="children">The parts, the first one where a line begins.</param>
    /// <returns>The split.</returns>
    public static DockSplit Row(params ImmutableArray<DockNode> children) => new(isVertical: false, children);

    /// <summary>Makes parts one below the other that get the same room.</summary>
    /// <param name="children">The parts, the first one at the top.</param>
    /// <returns>The split.</returns>
    public static DockSplit Column(params ImmutableArray<DockNode> children) => new(isVertical: true, children);

    internal DockSplit(int id, bool isVertical, ImmutableArray<DockNode> children, ImmutableArray<double> shares) : base(id)
    {
        (IsVertical, Children) = (isVertical, children.IsDefault ? [] : children);
        Shares = shares.IsDefaultOrEmpty ? [.. Children.Select(_ => 1d / Children.Length)] : shares;
    }

    /// <summary>Gets whether the parts stand one below the other.</summary>
    public bool IsVertical { get; }

    /// <summary>Gets the parts. In a layout there are at least two.</summary>
    public ImmutableArray<DockNode> Children { get; }

    /// <summary>Gets how much of the room each part has. In a layout they are together 1.</summary>
    public ImmutableArray<double> Shares { get; }

    /// <inheritdoc/>
    public bool Equals(DockSplit? other)
    {
        if (other is null || IsVertical != other.IsVertical || Children.Length != other.Children.Length)
        {
            return false;
        }

        for (var i = 0; i < Children.Length; i++)
        {
            // A share that was written and read again can differ in its last digit.
            if (Math.Abs(Shares[i] - other.Shares[i]) > 1e-9 || !Children[i].Equals(other.Children[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as DockSplit);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(IsVertical, Children.Length);

    /// <inheritdoc/>
    public override string ToString() => $"{(IsVertical ? "column" : "row")}({string.Join(" | ", Children)})";
}
