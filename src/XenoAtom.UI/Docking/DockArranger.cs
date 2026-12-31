// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Immutable;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Docking;

/// <summary>What the arranger asks of the panes.</summary>
internal interface IDockRoom
{
    /// <summary>Gets whether the app has a pane now.</summary>
    bool IsThere(DockKey key);

    /// <summary>Gets the smallest size of a group, with its row of tabs.</summary>
    SizeF64 GetMinSize(DockGroup group);
}

/// <summary>A group that is seen, and its place.</summary>
/// <param name="Group">The group.</param>
/// <param name="Bounds">Its place.</param>
internal readonly record struct DockPlaced(DockGroup Group, RectF64 Bounds);

/// <summary>A seam that the user can move.</summary>
/// <param name="Split">The split whose shares it changes, or <see langword="null"/> for the length of a side.</param>
/// <param name="First">The part before it, or the side.</param>
/// <param name="Second">The part behind it.</param>
/// <param name="Bounds">Its place.</param>
/// <param name="IsVertical">Whether it goes up and down.</param>
/// <param name="Length">How long the part before it is, or the side.</param>
/// <param name="Min">The shortest length.</param>
/// <param name="Max">The longest length.</param>
/// <param name="Total">How long both parts are together.</param>
/// <param name="IsWhole">Whether the length is that of the whole side, also with the groups of it that are not seen: a folded one above the others uses all of it.</param>
internal readonly record struct DockSeam(DockSplit? Split, int First, int Second, RectF64 Bounds, bool IsVertical, double Length, double Min, double Max, double Total, bool IsWhole = false);

/// <summary>Gives each group of a layout its place in a room. It knows no visual, so it also says where all would be after a change that nobody has made yet.</summary>
/// <remarks>It keeps its lists, so a window that gets another size makes nothing new.</remarks>
internal sealed class DockArranger(IDockRoom room)
{
    /// <summary>The smallest place of the documents, also when there are none.</summary>
    private static readonly SizeF64 s_minDocuments = new(120, 80);

    /// <summary>Gets the groups that are seen.</summary>
    public List<DockPlaced> Groups { get; } = [];

    /// <summary>Gets the seams between them.</summary>
    public List<DockSeam> Seams { get; } = [];

    /// <summary>Gets the place of all documents.</summary>
    public RectF64 Documents { get; private set; }

    /// <summary>Gets whether no document is there.</summary>
    public bool IsEmpty { get; private set; }

    /// <summary>Gives out the room of the main window.</summary>
    /// <param name="layout">The layout.</param>
    /// <param name="bounds">The room.</param>
    /// <param name="seam">The thickness of a seam.</param>
    /// <param name="scale">The pixels of a unit. All edges are at whole pixels.</param>
    public void Arrange(DockLayout layout, RectF64 bounds, double seam, double scale)
    {
        Groups.Clear();
        Seams.Clear();
        if (layout.Maximized is { } key && layout.GroupOf(key) is { } large && IsSeen(large))
        {
            (Documents, IsEmpty) = (bounds, false);
            Groups.Add(new DockPlaced(large, bounds));
            return;
        }

        IsEmpty = !IsSeen(layout.Documents);
        var least = SizeF64.Max(GetMinSize(layout.Documents, seam), s_minDocuments);
        var (left, right) = GetSides(layout, DockSide.Left, bounds.Width, least.Width, seam, scale);
        var (top, bottom) = GetSides(layout, DockSide.Top, bounds.Height, least.Height, seam, scale);

        // The four edges of the middle. A side that is not there has no seam.
        var x0 = bounds.Left + left.Length + (left.IsThere ? seam : 0);
        var x1 = bounds.Right - right.Length - (right.IsThere ? seam : 0);
        var y0 = bounds.Top + top.Length + (top.IsThere ? seam : 0);
        var y1 = bounds.Bottom - bottom.Length - (bottom.IsThere ? seam : 0);
        (x1, y1) = (Math.Max(x0, x1), Math.Max(y0, y1));

        var corners = layout.Corners;
        AddSide(layout, DockSide.Top, top, new RectF64(Has(DockCorners.TopLeft) ? bounds.Left : x0, bounds.Top, Has(DockCorners.TopRight) ? bounds.Right : x1, bounds.Top + top.Length), seam, scale);
        AddSide(layout, DockSide.Left, left, new RectF64(bounds.Left, Has(DockCorners.TopLeft) ? y0 : bounds.Top, bounds.Left + left.Length, Has(DockCorners.BottomLeft) ? y1 : bounds.Bottom), seam, scale);
        Documents = new RectF64(x0, y0, x1, y1);
        if (!IsEmpty)
        {
            Add(layout.Documents, Documents, seam, scale);
        }

        AddSide(layout, DockSide.Right, right, new RectF64(bounds.Right - right.Length, Has(DockCorners.TopRight) ? y0 : bounds.Top, bounds.Right, Has(DockCorners.BottomRight) ? y1 : bounds.Bottom), seam, scale);
        AddSide(layout, DockSide.Bottom, bottom, new RectF64(Has(DockCorners.BottomLeft) ? bounds.Left : x0, bounds.Bottom - bottom.Length, Has(DockCorners.BottomRight) ? bounds.Right : x1, bounds.Bottom), seam, scale);

        bool Has(DockCorners corner) => (corners & corner) != 0;
    }

    /// <summary>Gives out the room of another window.</summary>
    /// <param name="content">What is in it, or <see langword="null"/> for nothing.</param>
    /// <param name="bounds">The room.</param>
    /// <param name="seam">The thickness of a seam.</param>
    /// <param name="scale">The pixels of a unit.</param>
    public void Arrange(DockNode? content, RectF64 bounds, double seam, double scale)
    {
        Groups.Clear();
        Seams.Clear();
        (Documents, IsEmpty) = (bounds, content is null || !IsSeen(content));
        if (!IsEmpty)
        {
            Add(content!, bounds, seam, scale);
        }
    }

    /// <summary>Gets whether something of a part has room in the layout: a pane that is open and that the app has, in a group that is not folded.</summary>
    public bool IsSeen(DockNode node)
    {
        if (node is DockGroup group)
        {
            return !group.IsFolded && HasPanes(group);
        }

        foreach (var child in ((DockSplit)node).Children)
        {
            if (IsSeen(child))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether a group has a pane that is open and that the app has.</summary>
    public bool HasPanes(DockGroup group)
    {
        foreach (var item in group.Items)
        {
            if (!item.IsClosed && room.IsThere(item.Key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds the group at a point.</summary>
    public DockPlaced? FindAt(PointF64 point)
    {
        foreach (var placed in Groups)
        {
            if (placed.Bounds.Contains(point))
            {
                return placed;
            }
        }

        return null;
    }

    /// <summary>Finds the place of a group by its number.</summary>
    public RectF64? FindPlace(int id)
    {
        foreach (var placed in Groups)
        {
            if (placed.Group.Id == id)
            {
                return placed.Bounds;
            }
        }

        return null;
    }

    /// <summary>Finds the group of a pane that is seen.</summary>
    public DockPlaced? Find(DockKey key)
    {
        foreach (var placed in Groups)
        {
            if (placed.Group.IndexOf(key) >= 0)
            {
                return placed;
            }
        }

        return null;
    }

    /// <summary>Makes a layout in which a seam is at another place.</summary>
    /// <param name="layout">The layout that was arranged last.</param>
    /// <param name="seam">The seam.</param>
    /// <param name="length">How long the part before it is then, or the side.</param>
    public DockLayout Move(DockLayout layout, in DockSeam seam, double length)
    {
        length = Math.Clamp(length, seam.Min, seam.Max);
        if (seam.Split is not { } split)
        {
            var side = (DockSide)seam.First;
            var tools = layout[side]!;
            var share = seam.IsWhole ? 1 : GetSeenShare(tools.Content, side);
            return layout.WithTools(side, tools.Content, share > 0 ? length / share : length);
        }

        // Only the two parts beside the seam change. What is not seen keeps its share.
        var both = split.Shares[seam.First] + split.Shares[seam.Second];
        var first = seam.Total > 0 ? both * length / seam.Total : both / 2;
        return layout.WithShares(split, split.Shares.SetItem(seam.First, first).SetItem(seam.Second, both - first));
    }

    private (double Length, double Min, double Max, bool IsThere) GetSide(DockLayout layout, DockSide side, double seam)
    {
        if (layout[side] is not { } tools || !IsSeen(tools.Content))
        {
            return default;
        }

        var size = GetMinSize(tools.Content, seam);
        var least = side is DockSide.Left or DockSide.Right ? size.Width : size.Height;
        return (Math.Max(least, tools.Length * GetSeenShare(tools.Content, side)), least, 0, true);
    }

    /// <summary>Gets the lengths of two sides that face each other. In a small window they give up what they do not need, and then the same part of what they need.</summary>
    private ((double Length, double Min, double Max, bool IsThere) First, (double Length, double Min, double Max, bool IsThere) Second) GetSides(DockLayout layout, DockSide side, double all, double documents, double seam, double scale)
    {
        var first = GetSide(layout, side, seam);
        var second = GetSide(layout, DockLayout.Opposite(side), seam);
        var free = Math.Max(0, all - documents - (first.IsThere ? seam : 0) - (second.IsThere ? seam : 0));
        if (first.Length + second.Length > free)
        {
            var (more, least) = (first.Length + second.Length - first.Min - second.Min, first.Min + second.Min);
            var part = more > 0 ? Math.Clamp((free - least) / more, 0, 1) : 0;
            first.Length = first.Min + ((first.Length - first.Min) * part);
            second.Length = second.Min + ((second.Length - second.Min) * part);
            if (least > free)
            {
                // Nothing fits any more. The documents keep their place, because they are why the window is there.
                (first.Length, second.Length) = (first.Min * free / least, second.Min * free / least);
            }
        }

        (first.Length, second.Length) = (Round(first.Length, scale), Round(second.Length, scale));
        first.Max = Math.Max(first.Length, free - second.Length);
        second.Max = Math.Max(second.Length, free - first.Length);
        (first.Min, second.Min) = (Math.Min(first.Min, first.Length), Math.Min(second.Min, second.Length));
        return (first, second);
    }

    private void AddSide(DockLayout layout, DockSide side, (double Length, double Min, double Max, bool IsThere) place, RectF64 bounds, double seam, double scale)
    {
        if (!place.IsThere)
        {
            return;
        }

        Add(layout[side]!.Content, bounds, seam, scale);
        var line = side switch
        {
            DockSide.Left => new RectF64(bounds.Right, bounds.Top, bounds.Right + seam, bounds.Bottom),
            DockSide.Right => new RectF64(bounds.Left - seam, bounds.Top, bounds.Left, bounds.Bottom),
            DockSide.Top => new RectF64(bounds.Left, bounds.Bottom, bounds.Right, bounds.Bottom + seam),
            _ => new RectF64(bounds.Left, bounds.Top - seam, bounds.Right, bounds.Top),
        };
        Seams.Add(new DockSeam(null, (int)side, -1, line, side is DockSide.Left or DockSide.Right, place.Length, place.Min, place.Max, place.Max));
    }

    private void Add(DockNode node, RectF64 bounds, double seam, double scale)
    {
        if (node is DockGroup group)
        {
            Groups.Add(new DockPlaced(group, bounds));
            return;
        }

        var split = (DockSplit)node;
        var isVertical = split.IsVertical;
        using var rented = new PooledBuffer<double>(split.Children.Length * 2);
        var lengths = rented.Span[..split.Children.Length];
        var mins = rented.Span.Slice(split.Children.Length, split.Children.Length);
        var count = 0;
        for (var i = 0; i < lengths.Length; i++)
        {
            // A part that is not seen has no length.
            var isSeen = IsSeen(split.Children[i]);
            var min = isSeen ? GetMinSize(split.Children[i], seam) : default;
            mins[i] = isSeen ? isVertical ? min.Height : min.Width : double.NaN;
            count += isSeen ? 1 : 0;
        }

        Divide(split.Shares, mins, lengths, Math.Max(0, (isVertical ? bounds.Height : bounds.Width) - (seam * (count - 1))));

        // Each edge is rounded by itself, so the last one is where the room ends.
        var (start, exact, last) = (isVertical ? bounds.Top : bounds.Left, 0d, -1);
        var from = start;
        for (var i = 0; i < lengths.Length; i++)
        {
            if (double.IsNaN(mins[i]))
            {
                continue;
            }

            exact += lengths[i];
            var before = from;
            if (last >= 0)
            {
                from += seam;
                exact += seam;
            }

            var end = --count == 0 ? (isVertical ? bounds.Bottom : bounds.Right) : start + Round(exact, scale);
            end = Math.Max(from, end);
            if (last >= 0)
            {
                // What the part before the seam has got is known since the last turn.
                ref var length = ref lengths[last];
                var total = length + end - from;
                var line = isVertical ? new RectF64(bounds.Left, before, bounds.Right, from) : new RectF64(before, bounds.Top, from, bounds.Bottom);
                var least = Math.Min(mins[last], length);
                Seams.Add(new DockSeam(split, last, i, line, !isVertical, length, least, Math.Max(length, total - mins[i]), total));
            }

            lengths[i] = end - from;
            Add(split.Children[i], isVertical ? new RectF64(bounds.Left, from, bounds.Right, end) : new RectF64(from, bounds.Top, end, bounds.Bottom), seam, scale);
            (from, last) = (end, i);
        }
    }

    /// <summary>Divides a length by shares, so that each part has at least what it needs.</summary>
    /// <param name="shares">The shares.</param>
    /// <param name="mins">What each part needs, or NaN for one that gets nothing.</param>
    /// <param name="lengths">Gets the lengths.</param>
    /// <param name="all">The length.</param>
    private static void Divide(ImmutableArray<double> shares, ReadOnlySpan<double> mins, Span<double> lengths, double all)
    {
        lengths.Clear();
        var needed = 0d;
        foreach (var min in mins)
        {
            needed += double.IsNaN(min) ? 0 : min;
        }

        if (needed >= all)
        {
            // All of them give up the same part.
            for (var i = 0; i < mins.Length; i++)
            {
                lengths[i] = double.IsNaN(mins[i]) ? 0 : needed > 0 ? mins[i] * all / needed : 0;
            }

            return;
        }

        // A part that would get less than it needs gets that, and the others share the rest. Each turn finds one more at least, or ends.
        while (true)
        {
            var (free, sum) = (all, 0d);
            for (var i = 0; i < mins.Length; i++)
            {
                if (!double.IsNaN(mins[i]))
                {
                    (free, sum) = lengths[i] > 0 ? (free - lengths[i], sum) : (free, sum + shares[i]);
                }
            }

            var found = false;
            for (var i = 0; i < mins.Length && sum > 0; i++)
            {
                if (lengths[i] == 0 && shares[i] / sum * free < mins[i])
                {
                    lengths[i] = mins[i];
                    found = true;
                }
            }

            if (!found)
            {
                for (var i = 0; i < mins.Length; i++)
                {
                    if (lengths[i] == 0 && !double.IsNaN(mins[i]))
                    {
                        lengths[i] = shares[i] / sum * free;
                    }
                }

                return;
            }
        }
    }

    private SizeF64 GetMinSize(DockNode node, double seam)
    {
        if (node is DockGroup group)
        {
            return IsSeen(group) ? room.GetMinSize(group) : default;
        }

        var split = (DockSplit)node;
        var (along, across, count) = (0d, 0d, 0);
        foreach (var child in split.Children)
        {
            if (IsSeen(child))
            {
                var size = GetMinSize(child, seam);
                along += split.IsVertical ? size.Height : size.Width;
                across = Math.Max(across, split.IsVertical ? size.Width : size.Height);
                count++;
            }
        }

        along += Math.Max(0, count - 1) * seam;
        return split.IsVertical ? new SizeF64(across, along) : new SizeF64(along, across);
    }

    /// <summary>Gets how much of the length of a side is seen, when its groups stand beside each other in it.</summary>
    private double GetSeenShare(DockNode content, DockSide side)
    {
        if (content is not DockSplit split || split.IsVertical != (side is DockSide.Top or DockSide.Bottom))
        {
            return 1;
        }

        var seen = 0d;
        for (var i = 0; i < split.Children.Length; i++)
        {
            seen += IsSeen(split.Children[i]) ? split.Shares[i] : 0;
        }

        return seen;
    }

    private static double Round(double value, double scale) => Math.Round(value * scale) / scale;
}
