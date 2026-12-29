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
        var row = default(Baselines);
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
            AddAcross(child, hints);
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
            (natural, naturalAcross, minAcross, row) = (0, 0, 0, default);
            for (var i = 0; i < children.Length; i++)
            {
                if (!children[i].IsCollapsed)
                {
                    natural += buffer.Lengths[i];
                    AddAcross(children[i], context.Measure(children[i], Join(buffer.Lengths[i], across, isVertical)));
                }
            }
        }

        if (row.Height > 0)
        {
            naturalAcross = Math.Max(naturalAcross, row.Height);
            minAcross = Math.Max(minAcross, shrinkAcross > 0 ? 0 : row.Height);
            baseline = context.Round((naturalAcross - row.Height) / 2) + row.Above;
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

        void AddAcross(Visual child, in SizeHints hints)
        {
            if (!isVertical && StandsOnBaseline(child, hints))
            {
                row = row.Add(hints);
            }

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
        using var buffer = new FlexBuffer(children.Length);
        var count = 0;
        for (var i = 0; i < children.Length; i++)
        {
            buffer.Items[i] = GetItem(children[i], context.Measure(children[i], Join(double.PositiveInfinity, across, isVertical)), isVertical);
            count += children[i].IsCollapsed ? 0 : 1;
        }

        FlexAllocator.Allocate(room - (Math.Max(0, count - 1) * spacing), context.Scale, buffer.Items, buffer.Lengths);

        // Texts of different sizes stand on one line. All that has a line is together in the middle, as something without a line is.
        var row = default(Baselines);
        for (var i = 0; !isVertical && i < children.Length; i++)
        {
            if (context.Measure(children[i], new LayoutConstraints(buffer.Lengths[i], across)) is var hints && StandsOnBaseline(children[i], hints))
            {
                row = row.Add(hints);
            }
        }

        var line = area.Top + context.Round(Math.Max(0, area.Height - row.Height) / 2) + row.Above;
        var start = isVertical ? area.Top : area.Left;
        for (var i = 0; i < children.Length; i++)
        {
            var child = children[i];
            var length = buffer.Lengths[i];
            if (isVertical)
            {
                context.Arrange(child, new RectF64(area.Left, start, area.Right, start + length), HorizontalAlignment.Start, VerticalAlignment.Stretch);
            }
            else if (row.Height > 0 && context.Measure(child, new LayoutConstraints(length, across)) is var hints && StandsOnBaseline(child, hints))
            {
                var top = line - hints.Baseline!.Value;
                var place = new RectF64(start, top, start + length, Math.Max(top, Math.Min(area.Bottom, top + hints.Natural.Height)));
                context.Arrange(child, place, HorizontalAlignment.Stretch, VerticalAlignment.Top);
            }
            else
            {
                context.Arrange(child, new RectF64(start, area.Top, start + length, area.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Center);
            }

            start += child.IsCollapsed ? 0 : length + spacing;
        }
    }

    /// <summary>What the visuals on one line need above and below it.</summary>
    private readonly record struct Baselines(double Above, double Below)
    {
        public double Height => Above + Below;

        public Baselines Add(in SizeHints hints)
            => new(Math.Max(Above, hints.Baseline!.Value), Math.Max(Below, hints.Natural.Height - hints.Baseline.Value));
    }

    /// <summary>Gets whether a visual in a row stands on the line of the texts. It does when it has a text and does not want another place.</summary>
    private static bool StandsOnBaseline(Visual child, in SizeHints hints)
        => hints is { Baseline: not null, GrowY: 0 } && !child.IsCollapsed && child.GetVerticalAlignment() == VerticalAlignment.Auto;

    private static FlexItem GetItem(Visual child, in SizeHints hints, bool isVertical)
        => child.IsCollapsed ? default : child.GetFlexItem(hints, isVertical);

    private static LayoutConstraints Join(double along, double across, bool isVertical)
        => isVertical ? new LayoutConstraints(across, along) : new LayoutConstraints(along, across);

    private static (double Along, double Across) Split(in LayoutConstraints constraints, bool isVertical)
        => isVertical ? (constraints.MaxHeight, constraints.MaxWidth) : (constraints.MaxWidth, constraints.MaxHeight);
}
