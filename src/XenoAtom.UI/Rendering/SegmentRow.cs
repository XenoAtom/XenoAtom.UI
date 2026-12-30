// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;

namespace XenoAtom.UI.Rendering;

/// <summary>The layout of a <see cref="SegmentedControl"/>, for all skins.</summary>
internal static class SegmentRow
{
    /// <summary>The space between the edge and the segments.</summary>
    public const double Edge = 2;

    public static SizeHints Measure(SegmentedControl control, MeasureContext context)
    {
        var edge = context.Round(Edge);
        return StackLayout.Measure(context, control.Segments, 0, isVertical: false).Inflate(new InsetsF64(edge)).AtLeast(context.RoundUp(new SizeF64(0, Math.Max(context.Sizes.Control, context.MinSize.Height))))
            with { GrowX = 0, GrowY = 0 };
    }

    public static void Arrange(SegmentedControl control, ArrangeContext context)
        => StackLayout.Arrange(context, control.Segments, context.Bounds.Deflate(context.Round(new InsetsF64(Edge))), 0, isVertical: false);

    public static SizeHints Measure(SegmentButton segment, MeasureContext context)
    {
        // An icon needs less room at its sides than a letter.
        var padding = context.Sizes.ControlPadding - (segment.Content is Icon ? 4 : 0);
        return context.Content(segment, new InsetsF64(padding, 0), TextKind.Label).AtLeast(new SizeF64(0, context.Sizes.Control - (2 * context.Round(Edge)))) with { GrowY = 1 };
    }

    public static void Arrange(SegmentButton segment, ArrangeContext context) => context.Arrange(segment.Content, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);

    /// <summary>Gets the place of the chosen segment, or <see langword="null"/>.</summary>
    public static RectF64? GetChosen(SegmentedControl control)
        => control.ChosenIndex is >= 0 and var index && control.Segments[index] is { IsVisible: true } segment ? new RectF64(segment.Position, segment.Size) : null;
}
