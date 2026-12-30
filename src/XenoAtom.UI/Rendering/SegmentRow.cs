// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>The layout of a <see cref="SegmentedControl"/>, for all skins: one row, and more when the segments do not fit into it. Nobody would find a choice that is cut off.</summary>
internal static class SegmentRow
{
    /// <summary>The space between the edge and the segments.</summary>
    public const double Edge = 2;

    public static SizeHints Measure(SegmentedControl control, MeasureContext context)
    {
        var edge = context.Round(Edge);
        return WrapLayout.Measure(context.Deflate(new InsetsF64(edge)), control.Segments, 0, 0, isVertical: false).Inflate(new InsetsF64(edge)).AtLeast(context.RoundUp(new SizeF64(0, Math.Max(context.Sizes.Control, context.MinSize.Height))))
            with { GrowX = 0, GrowY = 0 };
    }

    public static void Arrange(SegmentedControl control, ArrangeContext context)
    {
        var area = context.Bounds.Deflate(context.Round(new InsetsF64(Edge)));
        if (WrapLayout.IsOneLine(context, control.Segments, area.Width, 0, isVertical: false))
        {
            // The only row is as high as the control.
            StackLayout.Arrange(context, control.Segments, area, 0, isVertical: false);
        }
        else
        {
            WrapLayout.Arrange(context, control.Segments, area, 0, 0, isVertical: false);
        }
    }

    public static SizeHints Measure(SegmentButton segment, MeasureContext context)
    {
        return context.Content(segment, GetPadding(segment, context.Sizes), TextKind.Label).AtLeast(new SizeF64(0, context.Sizes.Control - (2 * context.Round(Edge)))) with { GrowY = 1 };
    }

    public static void Arrange(SegmentButton segment, ArrangeContext context)
        => context.Arrange(segment.Content, context.Bounds.Deflate(context.Round(GetPadding(segment, context.Sizes))), HorizontalAlignment.Center, VerticalAlignment.Center);

    /// <summary>Gets the space beside the content. An icon needs less of it than a letter.</summary>
    private static InsetsF64 GetPadding(SegmentButton segment, ThemeSizes sizes) => new(sizes.ControlPadding - (segment.Content is Icon ? 4 : 0), 0);

    /// <summary>Gets the place of the chosen segment, or <see langword="null"/>.</summary>
    public static RectF64? GetChosen(SegmentedControl control)
        => control.ChosenIndex is >= 0 and var index && control.Segments[index] is { IsVisible: true } segment ? new RectF64(segment.Position, segment.Size) : null;
}
