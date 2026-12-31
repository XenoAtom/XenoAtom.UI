// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>The texts of an <see cref="ITextRegion"/> in the order in which they are read, and which of them stand together.</summary>
/// <remarks>
/// The groups are for the pointer and for the keys that go up and down: beside a gap in one column stands a text of the next column, and it is not the nearest one. The memory is used again.
/// </remarks>
internal sealed class TextOrder
{
    private readonly List<Entry> _texts = [];

    // The groups and the texts in them, each group before what is in it.
    private readonly List<Node> _nodes = [];
    private bool _isMeasured;

    /// <summary>Gets the number of texts.</summary>
    public int Count => _texts.Count;

    /// <summary>Gets a text.</summary>
    public ISelectableText this[int index] => _texts[index].Text;

    /// <summary>Forgets all texts.</summary>
    public void Clear()
    {
        _texts.Clear();
        _nodes.Clear();
        _isMeasured = false;
    }

    /// <summary>Adds a text after the others.</summary>
    public void Add(ISelectableText text)
    {
        _nodes.Add(new Node { Text = _texts.Count, End = _nodes.Count + 1 });
        _texts.Add(new Entry(text, false, 0));
    }

    /// <summary>Begins a group of texts that stand together.</summary>
    /// <param name="view">What shows only a part of them, or <see langword="null"/>.</param>
    /// <returns>The number for <see cref="EndGroup"/>.</returns>
    public int BeginGroup(ScrollViewer? view)
    {
        _nodes.Add(new Node { Text = -1, View = view });
        return _nodes.Count - 1;
    }

    /// <summary>Ends a group. All in it have ended before.</summary>
    /// <param name="group">What <see cref="BeginGroup"/> has returned.</param>
    public void EndGroup(int group)
    {
        if (group == _nodes.Count - 1)
        {
            // Nobody finds a text in it.
            _nodes.RemoveAt(group);
            return;
        }

        CollectionsMarshal.AsSpan(_nodes)[group].End = _nodes.Count;
    }

    /// <summary>Says where a text stands in a row of a table.</summary>
    /// <param name="index">The place of the text in the order.</param>
    /// <param name="isInRow">Whether the one before stands in the same row.</param>
    /// <param name="columnCount">How many columns it stands behind the one before, or behind the start of the row.</param>
    public void SetCell(int index, bool isInRow, int columnCount) => _texts[index] = _texts[index] with { IsInRow = isInRow, ColumnCount = _texts[index].ColumnCount + columnCount };

    /// <summary>Gets how many columns a text of a table stands behind the one before, or behind the start of the row.</summary>
    public int GetColumnCount(int index) => _texts[index].ColumnCount;

    /// <summary>Gets whether a text stands in one row of a table with the one before.</summary>
    public bool IsInRow(int index) => _texts[index].IsInRow;

    /// <summary>Gets the place of a text in the order, or -1 when it is not here.</summary>
    public int IndexOf(ISelectableText? text)
    {
        var texts = CollectionsMarshal.AsSpan(_texts);
        for (var i = 0; i < texts.Length; i++)
        {
            if (ReferenceEquals(texts[i].Text, text))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets whether a text is here that a visual draws.</summary>
    public bool HasHost(Visual host)
    {
        foreach (ref readonly var entry in CollectionsMarshal.AsSpan(_texts))
        {
            if (ReferenceEquals(entry.Text.Host, host))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets where a text is seen in the window, when each scroll has arrived. The pointer comes to it there.</summary>
    public static RectF64 GetBounds(ISelectableText text) => text.Host.GetSeenBounds(isScrolled: true) is var host ? text.Place.Offset(new SizeF64(host.Left, host.Top)) : default;

    /// <summary>Finds the text that is nearest to a point.</summary>
    /// <param name="point">The point in the window.</param>
    /// <param name="inText">The point from the corner of the text. Beyond the view of what scrolls the text, it is at the edge of this view.</param>
    /// <returns>The place of the text in the order, or -1 when there is none.</returns>
    public int Find(PointF64 point, out PointF64 inText)
    {
        Measure();
        return Find(0, _nodes.Count, point, out inText);
    }

    /// <summary>Finds the text that is nearest to a point among those that scroll together with another one, also those that are scrolled away.</summary>
    /// <param name="index">The place of the other text in the order.</param>
    /// <param name="point">The point in the window.</param>
    /// <param name="inText">The point from the corner of the text.</param>
    /// <returns>The place of the text in the order, or -1 when nothing here scrolls the other text.</returns>
    public int FindInView(int index, PointF64 point, out PointF64 inText)
    {
        Measure();
        inText = default;
        var nodes = CollectionsMarshal.AsSpan(_nodes);
        var text = 0;
        while (nodes[text].Text != index)
        {
            text++;
        }

        // What begins before the text and ends behind it is around it.
        var view = text;
        while (view >= 0 && !(nodes[view].View is not null && nodes[view].End > text))
        {
            view--;
        }

        return view < 0 ? -1 : Find(view + 1, nodes[view].End, point, out inText);
    }

    /// <summary>Finds the text above or below another one, for a key.</summary>
    /// <param name="index">The place of the text in the order.</param>
    /// <param name="x">Where the caret is in the window.</param>
    /// <param name="isUp">Whether the key goes up.</param>
    /// <returns>The place of the text in the order, or -1 when there is none.</returns>
    public int FindBeyond(int index, double x, bool isUp)
    {
        Measure();
        var nodes = CollectionsMarshal.AsSpan(_nodes);
        for (var i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Text == index)
            {
                return FindBeyond(0, nodes.Length, i, x, isUp);
            }
        }

        return -1;
    }

    private int Find(int start, int end, PointF64 point, out PointF64 inText)
    {
        var nodes = CollectionsMarshal.AsSpan(_nodes);
        while (start < end)
        {
            var best = start;
            for (var i = nodes[start].End; i < end; i = nodes[i].End)
            {
                if (IsNearer(nodes[i].Bounds, nodes[best].Bounds, GetDistance(nodes[i].Bounds, point), GetDistance(nodes[best].Bounds, point)))
                {
                    best = i;
                }
            }

            ref readonly var node = ref nodes[best];
            if (node.Text >= 0)
            {
                inText = new PointF64(point.X - node.Bounds.Left, point.Y - node.Bounds.Top);
                return node.Text;
            }

            if (node.View is not null)
            {
                // What is scrolled away lies below what is around the view, and nobody means it.
                point = new PointF64(Math.Clamp(point.X, node.Bounds.Left, node.Bounds.Right), Math.Clamp(point.Y, node.Bounds.Top, node.Bounds.Bottom));
            }

            (start, end) = (best + 1, node.End);
        }

        inText = default;
        return -1;
    }

    private int FindBeyond(int start, int end, int from, double x, bool isUp)
    {
        var nodes = CollectionsMarshal.AsSpan(_nodes);
        var around = start;
        while (nodes[around].End <= from)
        {
            around = nodes[around].End;
        }

        if (around != from && FindBeyond(around + 1, nodes[around].End, from, x, isUp) is >= 0 and var inner)
        {
            return inner;
        }

        // What stands beside it is no way up or down.
        var (best, bestDistance) = (-1, default(SizeF64));
        for (var i = start; i < end; i = nodes[i].End)
        {
            var bounds = nodes[i].Bounds;
            var way = isUp ? nodes[around].Bounds.Top - bounds.Bottom : bounds.Top - nodes[around].Bounds.Bottom;
            var distance = new SizeF64(GetDistance(bounds, new PointF64(x, 0)).Width, way);
            if (i != around && way > -.5 && (best < 0 || IsNearer(bounds, nodes[best].Bounds, distance, bestDistance)))
            {
                (best, bestDistance) = (i, distance);
            }
        }

        return best < 0 ? -1 : Find(best, nodes[best].End, new PointF64(x, isUp ? nodes[best].Bounds.Bottom - 1 : nodes[best].Bounds.Top + 1), out _);
    }

    /// <summary>Of what stands side by side, the nearer one is that to the side. Of all else it is the one above or below.</summary>
    private static bool IsNearer(RectF64 bounds, RectF64 best, SizeF64 distance, SizeF64 bestDistance)
    {
        var isBeside = bounds.Top < best.Bottom - .5 && best.Top < bounds.Bottom - .5;
        var (first, bestFirst, second, bestSecond) = isBeside
            ? (distance.Width, bestDistance.Width, distance.Height, bestDistance.Height)
            : (distance.Height, bestDistance.Height, distance.Width, bestDistance.Width);
        return first < bestFirst || (first == bestFirst && second < bestSecond);
    }

    private static SizeF64 GetDistance(RectF64 bounds, PointF64 point)
        => new(Math.Max(0, Math.Max(bounds.Left - point.X, point.X - bounds.Right)), Math.Max(0, Math.Max(bounds.Top - point.Y, point.Y - bounds.Bottom)));

    /// <summary>Asks where everything is. A group is around its texts.</summary>
    private void Measure()
    {
        if (_isMeasured)
        {
            return;
        }

        _isMeasured = true;
        var nodes = CollectionsMarshal.AsSpan(_nodes);
        for (var i = nodes.Length - 1; i >= 0; i--)
        {
            ref var node = ref nodes[i];
            if (node.Text >= 0)
            {
                node.Bounds = GetBounds(_texts[node.Text].Text);
                continue;
            }

            var bounds = nodes[i + 1].Bounds;
            for (var child = nodes[i + 1].End; child < node.End; child = nodes[child].End)
            {
                var other = nodes[child].Bounds;
                bounds = new RectF64(Math.Min(bounds.Left, other.Left), Math.Min(bounds.Top, other.Top), Math.Max(bounds.Right, other.Right), Math.Max(bounds.Bottom, other.Bottom));
            }

            if (node.View is { } viewer)
            {
                var origin = viewer.GetSeenBounds(isScrolled: true);
                var view = viewer.Bind.Viewport.Peek().Offset(new SizeF64(origin.Left, origin.Top));
                bounds = new RectF64(
                    Math.Clamp(bounds.Left, view.Left, view.Right),
                    Math.Clamp(bounds.Top, view.Top, view.Bottom),
                    Math.Clamp(bounds.Right, view.Left, view.Right),
                    Math.Clamp(bounds.Bottom, view.Top, view.Bottom));
            }

            node.Bounds = bounds;
        }
    }

    private readonly record struct Entry(ISelectableText Text, bool IsInRow, int ColumnCount);

    /// <summary>A text, or a group around those that follow it.</summary>
    private struct Node
    {
        /// <summary>The place of the text in the order, or -1 for a group.</summary>
        public int Text;

        /// <summary>The first node behind it that is not in it.</summary>
        public int End;

        public ScrollViewer? View;

        public RectF64 Bounds;
    }
}
