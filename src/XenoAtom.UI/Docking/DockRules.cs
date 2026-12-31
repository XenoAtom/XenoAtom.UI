// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace XenoAtom.UI.Docking;

/// <summary>What is always true of a <see cref="DockLayout"/>. Its constructor sends all parts through this, so no function that makes a layout has to think of it.</summary>
/// <param name="recent">The panes in the order in which they were used.</param>
/// <param name="paneCount">About how many panes there are.</param>
/// <remarks>A part that is right already stays the same object, so a view sees at once what has not changed.</remarks>
internal sealed class DockRules(ImmutableArray<DockKey> recent, int paneCount)
{
    /// <summary>The smallest share. It is only there so that a part never gets lost: what a part needs at least is decided with the size of the view.</summary>
    private const double SmallestShare = 1e-6;

    // What is smaller or larger comes from a file that is broken. Sums and products of these are still numbers, and none of them is 0.
    private const double TiniestShare = 1e-30;
    private const double LargestShare = 1e9;
    private const double SmallestLength = 1;
    private const double LargestLength = 1e6;

    private static int s_lastId;

    // Each pane that was seen, and whether it is open. A pane is only in the first group that has it.
    private readonly Dictionary<DockKey, bool> _panes = new(paneCount);

    // Two parts can come from one, such as the documents and the tools of a window. A view finds a row by the number of its group, so each has its own.
    private readonly HashSet<int> _ids = [];

    public static double GetDefaultLength(DockSide side) => side is DockSide.Left or DockSide.Right ? 280 : 220;

    public int PaneCount => _panes.Count;

    public bool IsOpen(DockKey key) => _panes.GetValueOrDefault(key);

    /// <summary>Makes the middle right. It stays when it is empty.</summary>
    public DockNode ApplyToDocuments(DockNode node)
    {
        if (Apply(node, canFold: false, out _) is { } content)
        {
            return content;
        }

        var group = DockLayout.GroupsOf(node).FirstOrDefault() ?? new DockGroup();
        var id = GetId(group);
        return group is { Items.Length: 0, Selected: null, IsFolded: false } && group.Id == id ? group : new DockGroup(id, [], null, isFolded: false);
    }

    public DockTools? ApplyToTools(DockSide side, DockTools tools)
    {
        if (Apply(tools.Content, canFold: true, out var kept) is not { } content)
        {
            return null;
        }

        var length = IsLength(tools.Length) ? Math.Max(SmallestLength, tools.Length) : GetDefaultLength(side);
        if (tools.Content is DockSplit split && split.IsVertical == (side is DockSide.Top or DockSide.Bottom))
        {
            // The groups stand beside each other in the width of the side: one that goes takes its width with it.
            length = Math.Max(SmallestLength, length * kept);
        }

        return ReferenceEquals(content, tools.Content) && length == tools.Length ? tools : new DockTools(content, length);
    }

    public ImmutableArray<DockWindow> ApplyToWindows(ImmutableArray<DockWindow> windows, SizeF64 defaultSize)
    {
        var result = ImmutableArray.CreateBuilder<DockWindow>(windows.Length);
        var ids = new HashSet<string>(windows.Select(window => window.Id)) { "" };
        var used = new HashSet<string>();
        foreach (var window in windows)
        {
            if (Apply(window.Content, canFold: false, out _) is not { } content)
            {
                continue;
            }

            var id = window.Id;
            for (var number = 1; string.IsNullOrEmpty(id) || !used.Add(id); number++)
            {
                var next = string.Create(CultureInfo.InvariantCulture, $"window-{number}");
                id = ids.Add(next) ? next : "";
            }

            var size = IsLength(window.Size.Width) && IsLength(window.Size.Height) ? window.Size : defaultSize;
            var place = window.Place is { } point && Math.Abs(point.X) <= LargestLength && Math.Abs(point.Y) <= LargestLength ? window.Place : null;
            var isSame = ReferenceEquals(content, window.Content) && id == window.Id && size == window.Size && place == window.Place;
            result.Add(isSame ? window : new DockWindow(content, size) { Id = id, Place = place });
        }

        return result.DrainToImmutable();
    }

    public ImmutableArray<DockKey> ApplyToRecent()
    {
        var seen = new HashSet<DockKey>();
        var rest = recent.RemoveAll(key => !IsOpen(key) || !seen.Add(key));
        return rest.Length == recent.Length ? recent : rest;
    }

    private DockNode? Apply(DockNode node, bool canFold, out double kept)
    {
        if (node is DockSplit split)
        {
            return Apply(split, canFold, out kept);
        }

        kept = 1;
        return Apply((DockGroup)node, canFold);
    }

    private DockGroup? Apply(DockGroup group, bool canFold)
    {
        ImmutableArray<DockItem>.Builder? changed = null;
        var hasPreview = false;
        var hasUnpinned = false;
        var isSorted = true;
        for (var i = 0; i < group.Items.Length; i++)
        {
            var item = group.Items[i];
            var isKept = !item.Key.IsEmpty && _panes.TryAdd(item.Key, !item.IsClosed);
            if (item.IsPreview && (item.IsPinned || item.IsClosed || hasPreview))
            {
                item = item with { IsPreview = false };
            }

            if (changed is null && (!isKept || item != group.Items[i]))
            {
                changed = ImmutableArray.CreateBuilder<DockItem>(group.Items.Length);
                changed.AddRange(group.Items, i);
            }

            if (isKept)
            {
                changed?.Add(item);
                hasPreview |= item.IsPreview;
                isSorted &= !item.IsPinned || !hasUnpinned;
                hasUnpinned |= !item.IsPinned;
            }
        }

        var items = changed?.DrainToImmutable() ?? group.Items;
        if (items.IsEmpty)
        {
            return null;
        }

        if (!isSorted)
        {
            items = [.. items.Where(item => item.IsPinned), .. items.Where(item => !item.IsPinned)];
        }

        var selected = GetSelected(group.Selected, items);
        var isFolded = canFold && group.IsFolded;
        var id = GetId(group);
        return items == group.Items && selected == group.Selected && isFolded == group.IsFolded && group.Id == id ? group : new DockGroup(id, items, selected, isFolded);
    }

    private DockKey? GetSelected(DockKey? selected, ImmutableArray<DockItem> items)
    {
        if (selected is { } key && HasOpen(items, key))
        {
            return selected;
        }

        foreach (var used in recent)
        {
            if (HasOpen(items, used))
            {
                return used;
            }
        }

        foreach (var item in items)
        {
            if (!item.IsClosed)
            {
                return item.Key;
            }
        }

        return null;

        static bool HasOpen(ImmutableArray<DockItem> items, DockKey key)
        {
            foreach (var item in items)
            {
                if (item.Key == key)
                {
                    return !item.IsClosed;
                }
            }

            return false;
        }
    }

    /// <summary>Makes a split right.</summary>
    /// <param name="split">The split.</param>
    /// <param name="canFold">Whether its groups can be folded.</param>
    /// <param name="kept">How much of its room the parts have that are still there.</param>
    private DockNode? Apply(DockSplit split, bool canFold, out double kept)
    {
        var children = ImmutableArray.CreateBuilder<DockNode>(split.Children.Length);
        var shares = ImmutableArray.CreateBuilder<double>(split.Children.Length);
        var isSame = true;
        var all = 0d;
        for (var i = 0; i < split.Children.Length; i++)
        {
            var share = split.Shares[i];
            if (!(share is >= TiniestShare and <= LargestShare))
            {
                share = share > 0 ? Math.Clamp(share, TiniestShare, LargestShare) : 2 * SmallestShare;
                isSame = false;
            }

            all += share;
            var child = Apply(split.Children[i], canFold, out _);
            if (child is DockSplit inner && inner.IsVertical == split.IsVertical)
            {
                children.AddRange(inner.Children);
                shares.AddRange(inner.Shares.Select(part => part * share));
                isSame = false;
            }
            else if (child is not null)
            {
                children.Add(child);
                shares.Add(share);
                isSame &= ReferenceEquals(child, split.Children[i]);
            }
            else
            {
                isSame = false;
            }
        }

        var sum = shares.Sum();
        kept = all > 0 ? sum / all : 1;
        if (children.Count < 2)
        {
            return children.Count == 0 ? null : children[0];
        }

        var id = GetId(split);
        if (isSame && id == split.Id && Math.Abs(sum - 1) < 1e-9 && !shares.Any(share => share < SmallestShare))
        {
            return split;
        }

        Divide(shares, sum);
        if (shares.Any(share => share < SmallestShare))
        {
            // Twice the smallest one, so that it is still large enough after all are divided again.
            for (var i = 0; i < shares.Count; i++)
            {
                shares[i] = Math.Max(shares[i], 2 * SmallestShare);
            }

            Divide(shares, shares.Sum());
        }

        return new DockSplit(id, split.IsVertical, children.DrainToImmutable(), shares.DrainToImmutable());
    }

    private static void Divide(ImmutableArray<double>.Builder shares, double sum)
    {
        for (var i = 0; i < shares.Count; i++)
        {
            shares[i] /= sum;
        }
    }

    private static bool IsLength(double value) => value is > 0 and <= LargestLength;

    private int GetId(DockNode node)
    {
        var id = node.Id != 0 && !_ids.Contains(node.Id) ? node.Id : Interlocked.Increment(ref s_lastId);
        _ids.Add(id);
        return id;
    }
}
