// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Layout;

/// <summary>Puts visuals one after another, for the stacks of both directions.</summary>
/// <remarks>
/// Along the stack each visual is asked without a limit. Only one that has to give something up is asked a second time, because a text then gets
/// more lines. The places are calculated in the same way again, so they depend on nothing but the size and the answers.
/// </remarks>
internal static class StackLayout
{
    public static SizeHints Measure(MeasureContext context, ReadOnlySpan<Visual> children, double spacing, bool isVertical)
    {
        spacing = context.Round(spacing);
        var (room, across) = Split(context.Constraints, isVertical);
        double natural = 0, min = 0, grow = 0, shrink = 0, naturalAcross = 0, minAcross = 0, growAcross = 0, shrinkAcross = 0;
        double? baseline = null;
        var count = 0;
        foreach (var child in children)
        {
            var hints = context.Measure(child, Join(double.PositiveInfinity, across, isVertical));
            if (child.IsCollapsed)
            {
                continue;
            }

            if (count++ == 0)
            {
                baseline = isVertical ? hints.Baseline : null;
            }

            var item = GetItem(child, hints, isVertical);
            natural += item.Natural;
            min += item.Shrink > 0 ? item.Min : item.Natural;
            grow = Math.Max(grow, item.Grow);
            shrink = Math.Max(shrink, item.Shrink);
            AddAcross(hints);
        }

        var gaps = Math.Max(0, count - 1) * spacing;
        if (natural + gaps > room && shrink > 0)
        {
            using var buffer = new FlexBuffer(children.Length);
            for (var i = 0; i < children.Length; i++)
            {
                buffer.Items[i] = GetItem(children[i], context.Measure(children[i], Join(double.PositiveInfinity, across, isVertical)), isVertical);
            }

            FlexAllocator.Allocate(room - gaps, context.Scale, buffer.Items, buffer.Lengths);
            (natural, naturalAcross, minAcross) = (0, 0, 0);
            for (var i = 0; i < children.Length; i++)
            {
                if (!children[i].IsCollapsed)
                {
                    natural += buffer.Lengths[i];
                    AddAcross(context.Measure(children[i], Join(buffer.Lengths[i], across, isVertical)));
                }
            }
        }

        // Negative spacing can take more than there is.
        (natural, min) = (Math.Max(0, natural + gaps), Math.Max(0, min + gaps));
        return new SizeHints
        {
            Min = Size(min, minAcross),
            Natural = Size(natural, naturalAcross),
            GrowX = isVertical ? growAcross : grow,
            GrowY = isVertical ? grow : growAcross,
            ShrinkX = isVertical ? shrinkAcross : shrink,
            ShrinkY = isVertical ? shrink : shrinkAcross,
            Baseline = baseline,
        };

        SizeF64 Size(double along, double across) => isVertical ? new SizeF64(across, along) : new SizeF64(along, across);

        void AddAcross(in SizeHints hints)
        {
            naturalAcross = Math.Max(naturalAcross, isVertical ? hints.Natural.Width : hints.Natural.Height);
            minAcross = Math.Max(minAcross, isVertical ? hints.Smallest.Width : hints.Smallest.Height);
            growAcross = Math.Max(growAcross, isVertical ? hints.GrowX : hints.GrowY);
            shrinkAcross = Math.Max(shrinkAcross, isVertical ? hints.ShrinkX : hints.ShrinkY);
        }
    }

    public static void Arrange(ArrangeContext context, ReadOnlySpan<Visual> children, RectF64 area, double spacing, bool isVertical)
    {
        spacing = context.Round(spacing);
        var (room, across) = Split(new LayoutConstraints(area.Size), isVertical);
        double natural = 0;
        var count = 0;
        var isFlexible = false;
        foreach (var child in children)
        {
            var item = GetItem(child, context.Measure(child, Join(double.PositiveInfinity, across, isVertical)), isVertical);
            if (!child.IsCollapsed)
            {
                count++;
                natural += item.Natural;
                isFlexible |= item.Grow > 0 || item.Shrink > 0;
            }
        }

        room -= Math.Max(0, count - 1) * spacing;
        using var buffer = new FlexBuffer(isFlexible && room != natural ? children.Length : 0);
        if (buffer.Items.Length > 0)
        {
            for (var i = 0; i < children.Length; i++)
            {
                buffer.Items[i] = GetItem(children[i], context.Measure(children[i], Join(double.PositiveInfinity, across, isVertical)), isVertical);
            }

            FlexAllocator.Allocate(room, context.Scale, buffer.Items, buffer.Lengths);
        }

        var start = isVertical ? area.Top : area.Left;
        for (var i = 0; i < children.Length; i++)
        {
            var child = children[i];
            var length = buffer.Items.Length > 0
                ? buffer.Lengths[i]
                : GetItem(child, context.Measure(child, Join(double.PositiveInfinity, across, isVertical)), isVertical).Natural;
            if (isVertical)
            {
                context.Arrange(child, new RectF64(area.Left, start, area.Right, start + length), HorizontalAlignment.Start, VerticalAlignment.Stretch);
            }
            else
            {
                context.Arrange(child, new RectF64(start, area.Top, start + length, area.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            }

            start += child.IsCollapsed ? 0 : length + spacing;
        }
    }

    private static FlexItem GetItem(Visual child, in SizeHints hints, bool isVertical)
        => child.IsCollapsed ? default : child.GetFlexItem(hints, isVertical);

    private static LayoutConstraints Join(double along, double across, bool isVertical)
        => isVertical ? new LayoutConstraints(across, along) : new LayoutConstraints(along, across);

    private static (double Along, double Across) Split(in LayoutConstraints constraints, bool isVertical)
        => isVertical ? (constraints.MaxHeight, constraints.MaxWidth) : (constraints.MaxWidth, constraints.MaxHeight);
}
