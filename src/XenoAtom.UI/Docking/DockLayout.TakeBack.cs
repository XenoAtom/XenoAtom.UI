// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Docking;

public sealed partial class DockLayout
{
    /// <summary>Takes a change of the user back. What was changed since then stays: only the panes of the change go back to where they were.</summary>
    /// <param name="before">The layout before the change.</param>
    /// <param name="after">The layout after it.</param>
    /// <param name="keys">The panes that were moved or closed.</param>
    /// <returns>The new layout.</returns>
    internal DockLayout TakeBack(DockLayout before, DockLayout after, IReadOnlyList<DockKey> keys)
    {
        // While all rooms are the same, those of before are exactly right. Otherwise each pane looks for its old neighbors.
        var next = HasRoomsOf(after) ? TakeBackAll(before, after) : TakeBackEach(before, after, keys);
        return Recent is [var active, ..] ? next.Activate(active) : next;
    }

    private DockLayout TakeBackAll(DockLayout before, DockLayout after)
    {
        var next = before;
        foreach (var item in before.Items)
        {
            if (Find(item.Key) is { } now)
            {
                // What was closed or shown since then stays so, and a preview in which somebody has written stays a tab of its own.
                next = next.WithItem(now with { IsClosed = after.Find(item.Key) is { } then && then.IsClosed == now.IsClosed ? item.IsClosed : now.IsClosed });
            }
            else
            {
                // The app has removed it meanwhile, or it was closed by the change. The next preview must not take the place of one that comes back.
                next = after.GroupOf(item.Key) is not null ? next.Remove(item.Key) : next.WithItem(item with { IsPreview = false });
            }
        }

        foreach (var item in Items)
        {
            if (next.GroupOf(item.Key) is null)
            {
                // A preview would take the place of another one.
                next = next.Add(item with { IsPreview = false }, GetPlaceIn(next)).WithItem(item);
            }

            DockPlace GetPlaceIn(DockLayout next)
            {
                foreach (var other in GroupOf(item.Key)!.Items)
                {
                    if (next.GroupOf(other.Key) is not null)
                    {
                        return DockPlace.With(other.Key);
                    }
                }

                return SideOf(item.Key) is { } side ? DockPlace.Tools(side) : DockPlace.Documents;
            }
        }

        return next;
    }

    private DockLayout TakeBackEach(DockLayout before, DockLayout after, IReadOnlyList<DockKey> keys)
    {
        var next = this;
        var waiting = new HashSet<DockKey>(keys);
        foreach (var item in before.Items)
        {
            if (!waiting.Contains(item.Key))
            {
                continue;
            }

            var group = before.GroupOf(item.Key)!;
            if (after.Find(item.Key) is not { } then)
            {
                if (Find(item.Key) is null)
                {
                    next = next.Add(item with { IsPreview = false }, GetPlace(group, item.Key));
                }
            }
            else if (Find(item.Key) is { } now)
            {
                if (then.IsClosed != item.IsClosed && now.IsClosed == then.IsClosed)
                {
                    next = next.WithItem(now with { IsClosed = item.IsClosed });
                }

                // One that somebody has moved again stays where it is.
                if (!HasSamePlace(before, after, item.Key) && IsInSameGroup(after, this, item.Key))
                {
                    var closed = next.Find(item.Key)!.Value.IsClosed;
                    next = next.MoveOnly(item.Key, GetPlace(group, item.Key));
                    next = closed ? next.Close(item.Key) : next;
                }
            }

            if (group.IsFolded && next.GroupOf(item.Key) is { IsFolded: false, Items.Length: 1 })
            {
                next = next.Fold(item.Key, true);
            }

            waiting.Remove(item.Key);
        }

        return next;

        DockPlace GetPlace(DockGroup group, DockKey key)
        {
            var index = group.IndexOf(key);
            for (var i = index + 1; i < group.Items.Length; i++)
            {
                if (IsAtHome(group.Items[i].Key))
                {
                    return DockPlace.Before(group.Items[i].Key);
                }
            }

            for (var i = index - 1; i >= 0; i--)
            {
                if (IsAtHome(group.Items[i].Key))
                {
                    return DockPlace.With(group.Items[i].Key);
                }
            }

            if (before.SideOf(key) is { } side)
            {
                var tools = before[side]!;
                return FindLike(tools.Content, group, IsAtHome) ?? (next[side] is null ? DockPlace.Edge(side, tools.Length) : DockPlace.Tools(side));
            }

            return before.WindowOf(key) is { } window
                ? FindLike(window.Content, group, IsAtHome) ?? (window.Place is { } place ? DockPlace.Floating(new RectF64(place, window.Size)) : DockPlace.Window(window.Size))
                : FindLike(before.Documents, group, IsAtHome) ?? DockPlace.Documents;
        }

        bool IsAtHome(DockKey key) => !waiting.Contains(key) && next.GroupOf(key) is not null;
    }

    /// <summary>Gets whether a pane is in the same group in two layouts, and the group in the same part.</summary>
    private static bool IsInSameGroup(DockLayout one, DockLayout other, DockKey key)
        => one.GroupOf(key)!.Id == other.GroupOf(key)!.Id && one.SideOf(key) == other.SideOf(key) && one.WindowOf(key)?.Id == other.WindowOf(key)?.Id;

    /// <summary>Gets whether a pane is at the same place in two layouts: in the same group, which stands beside the same ones.</summary>
    private static bool HasSamePlace(DockLayout one, DockLayout other, DockKey key)
    {
        var (first, second) = (one.GroupOf(key)!, other.GroupOf(key)!);
        return IsInSameGroup(one, other, key) && (first.IndexOf(key) == second.IndexOf(key) || first.Items.Length != second.Items.Length) && GetNeighbors(one).SequenceEqual(GetNeighbors(other));

        // The numbers of the groups of the same part, in their order.
        IEnumerable<int> GetNeighbors(DockLayout layout)
        {
            var root = layout.SideOf(key) is { } side ? layout[side]!.Content : layout.WindowOf(key)?.Content ?? layout.Documents;
            return GroupsOf(root).Select(static group => group.Id);
        }
    }

    /// <summary>Gets whether all rooms are those of another layout: the same groups, beside each other in the same way and as large, with the same panes. New ones can be among them.</summary>
    private bool HasRoomsOf(DockLayout other)
    {
        if (Corners != other.Corners || Maximized != other.Maximized || Windows.Length != other.Windows.Length || !AreSame(Documents, other.Documents))
        {
            return false;
        }

        for (var i = 0; i < _tools.Length; i++)
        {
            if (_tools[i]?.Length != other._tools[i]?.Length || (_tools[i] is { } tools && !AreSame(tools.Content, other._tools[i]!.Content)))
            {
                return false;
            }
        }

        for (var i = 0; i < Windows.Length; i++)
        {
            var (own, known) = (Windows[i], other.Windows[i]);
            if (own.Id != known.Id || own.Size != known.Size || own.Place != known.Place || !AreSame(own.Content, known.Content))
            {
                return false;
            }
        }

        foreach (var item in other.Items)
        {
            if (GroupOf(item.Key) is { } group && group.Id != other.GroupOf(item.Key)!.Id)
            {
                return false;
            }
        }

        return true;

        static bool AreSame(DockNode node, DockNode other)
        {
            if (node.Id != other.Id)
            {
                return false;
            }

            if (node is not DockSplit split || other is not DockSplit known)
            {
                return node is DockGroup group && other is DockGroup second && group.IsFolded == second.IsFolded;
            }

            if (split.IsVertical != known.IsVertical || split.Children.Length != known.Children.Length || !split.Shares.AsSpan().SequenceEqual(known.Shares.AsSpan()))
            {
                return false;
            }

            for (var i = 0; i < split.Children.Length; i++)
            {
                if (!AreSame(split.Children[i], known.Children[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
