// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Layout;

/// <summary>Puts visuals one after another into lines, for rows and columns.</summary>
/// <remarks>
/// Each visual is asked without a limit along the line, which says where the lines end. Then it is asked with the length that it gets, which says how
/// thick the line is. The answer also counts for a panel that gets exactly the longest line, because the lines end at the same visuals then.
/// </remarks>
internal static class WrapLayout
{
    // Lengths are whole pixels. This is less than one, and more than what calculations with double lose.
    private const double Epsilon = 1e-3;

    public static SizeHints Measure(MeasureContext context, ReadOnlySpan<Visual> children, double spacing, double lineSpacing, bool isVertical)
    {
        var sizes = new ChildSizes(context);
        (spacing, lineSpacing) = (sizes.Round(spacing), sizes.Round(lineSpacing));
        var room = isVertical ? context.Constraints.MaxHeight : context.Constraints.MaxWidth;
        double min = 0, longest = 0, grow = 0;
        foreach (var child in children)
        {
            var item = GetItem(sizes, child, isVertical);
            min = Math.Max(min, item.Shrink > 0 ? item.Min : item.Natural);
            grow = Math.Max(grow, item.Grow);
        }

        for (var start = 0; start < children.Length;)
        {
            var line = FindLine(sizes, children, start, room, spacing, isVertical);
            longest = Math.Max(longest, line.IsTooLong ? GetSize(sizes, children[line.First], GetTooLong(GetItem(sizes, children[line.First], isVertical), room), isVertical).Along : line.Length);
            start = line.End;
        }

        // The places are for the panel that gets what it asks for, and not for all the room.
        room = Math.Min(room, Math.Max(longest, min));
        double across = 0;
        var count = 0;
        using var buffer = new FlexBuffer(children.Length);
        for (var start = 0; start < children.Length;)
        {
            var line = FindLine(sizes, children, start, room, spacing, isVertical);
            across += line.Count > 0 && count++ > 0 ? lineSpacing : 0;
            across += GetLengths(sizes, children, line, room, spacing, isVertical, buffer);
            start = line.End;
        }

        // Negative spacing can take more than there is.
        across = Math.Max(0, across);
        var shrink = min < longest ? 1 : 0;
        return new SizeHints
        {
            Min = isVertical ? new SizeF64(across, min) : new SizeF64(min, across),
            Natural = isVertical ? new SizeF64(across, longest) : new SizeF64(longest, across),
            GrowX = isVertical ? 0 : grow,
            GrowY = isVertical ? grow : 0,
            ShrinkX = isVertical ? 0 : shrink,
            ShrinkY = isVertical ? shrink : 0,
            WidthDependsOnHeight = isVertical,
        };
    }

    public static void Arrange(ArrangeContext context, ReadOnlySpan<Visual> children, RectF64 area, double spacing, double lineSpacing, bool isVertical)
    {
        var sizes = new ChildSizes(context);
        (spacing, lineSpacing) = (sizes.Round(spacing), sizes.Round(lineSpacing));
        var room = isVertical ? area.Height : area.Width;
        var across = isVertical ? area.Left : area.Top;
        using var buffer = new FlexBuffer(children.Length);
        for (var start = 0; start < children.Length;)
        {
            var line = FindLine(sizes, children, start, room, spacing, isVertical);
            var thickness = GetLengths(sizes, children, line, room, spacing, isVertical, buffer);
            var along = isVertical ? area.Top : area.Left;
            for (var i = line.Start; i < line.End; i++)
            {
                // The length is the natural one, except for a visual that grows or is too long. Such a visual fills it.
                var length = buffer.Lengths[i];
                if (isVertical)
                {
                    context.Arrange(children[i], new RectF64(across, along, across + thickness, along + length), HorizontalAlignment.Start, VerticalAlignment.Stretch);
                }
                else
                {
                    context.Arrange(children[i], new RectF64(along, across, along + length, across + thickness), HorizontalAlignment.Stretch, VerticalAlignment.Top);
                }

                along += children[i].IsCollapsed ? 0 : length + spacing;
            }

            across += line.Count > 0 ? thickness + lineSpacing : 0;
            start = line.End;
        }
    }

    /// <summary>Gets whether all visuals fit into one line.</summary>
    public static bool IsOneLine(ArrangeContext context, ReadOnlySpan<Visual> children, double room, double spacing, bool isVertical)
    {
        var sizes = new ChildSizes(context);
        return FindLine(sizes, children, 0, room, sizes.Round(spacing), isVertical).End == children.Length;
    }

    /// <summary>Finds the visuals that fit into a line. There is at least one, unless none is visible.</summary>
    private static Line FindLine(ChildSizes sizes, ReadOnlySpan<Visual> children, int start, double room, double spacing, bool isVertical)
    {
        var line = new Line { Start = start, First = start };
        var i = start;
        for (; i < children.Length; i++)
        {
            var item = GetItem(sizes, children[i], isVertical);
            if (children[i].IsCollapsed)
            {
                continue;
            }

            if (line.Count == 0)
            {
                (line.First, line.Length) = (i, item.Natural);
            }
            else if (line.Length + spacing + item.Natural > room + Epsilon)
            {
                break;
            }
            else
            {
                line.Length += spacing + item.Natural;
            }

            line.Count++;
        }

        line.End = i;
        line.IsTooLong = line.Count == 1 && line.Length > room + Epsilon;
        return line;
    }

    /// <summary>Gets how long the visuals of a line are, and how thick the line is.</summary>
    private static double GetLengths(
        ChildSizes sizes,
        ReadOnlySpan<Visual> children,
        in Line line,
        double room,
        double spacing,
        bool isVertical,
        in FlexBuffer buffer)
    {
        var range = line.Start..line.End;
        var items = buffer.Items[range];
        var lengths = buffer.Lengths[range];
        children = children[range];
        for (var i = 0; i < children.Length; i++)
        {
            items[i] = GetItem(sizes, children[i], isVertical);
            lengths[i] = items[i].Natural;
        }

        if (line.IsTooLong)
        {
            lengths[line.First - line.Start] = GetTooLong(items[line.First - line.Start], room);
        }
        else if (line.Length < room)
        {
            FlexAllocator.Allocate(FlexAllocator.WithoutGaps(room, Math.Max(0, line.Count - 1) * spacing, items), sizes.Scale, items, lengths);
        }

        var thickness = 0d;
        for (var i = 0; i < children.Length; i++)
        {
            if (!children[i].IsCollapsed)
            {
                thickness = Math.Max(thickness, GetSize(sizes, children[i], lengths[i], isVertical).Across);
            }
        }

        return thickness;
    }

    /// <summary>Gets the length of a visual that needs more than a line has. One that does not shrink keeps its length.</summary>
    private static double GetTooLong(in FlexItem item, double room) => Math.Max(room, item.Shrink > 0 ? item.Min : item.Natural);

    private static FlexItem GetItem(ChildSizes sizes, Visual child, bool isVertical)
    {
        var hints = sizes.Measure(child, LayoutConstraints.Unbounded);
        return child.IsCollapsed ? default : child.GetFlexItem(hints, isVertical);
    }

    private static (double Along, double Across) GetSize(ChildSizes sizes, Visual child, double length, bool isVertical)
    {
        var size = sizes.Measure(child, isVertical ? new LayoutConstraints(double.PositiveInfinity, length) : new LayoutConstraints(length, double.PositiveInfinity)).Natural;
        return isVertical ? (size.Height, size.Width) : (size.Width, size.Height);
    }

    private struct Line
    {
        public int Start;

        /// <summary>The first one after the line.</summary>
        public int End;

        /// <summary>The first one that is visible.</summary>
        public int First;

        /// <summary>The number of those that are visible.</summary>
        public int Count;

        /// <summary>The natural length with the spacing.</summary>
        public double Length;

        /// <summary>Whether there is only one, and it needs more than there is.</summary>
        public bool IsTooLong;
    }
}
