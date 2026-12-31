// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The layout of a control with a mark and a label beside it: a check box, a radio button, a switch. The mark stands at the first line of the label.</summary>
internal static class LabeledMark
{
    /// <summary>The space between the mark of a check box and its label.</summary>
    public const double Gap = 8;

    /// <summary>The space between a label and the switch after it.</summary>
    public const double WideGap = 16;

    /// <summary>Gets the size of the mark with its label.</summary>
    /// <param name="control">The control.</param>
    /// <param name="context">What it measures with.</param>
    /// <param name="mark">The size of the mark.</param>
    /// <param name="gap">The space between both.</param>
    /// <param name="isMarkLast">Whether the mark comes after the label.</param>
    public static SizeHints Measure(Control control, MeasureContext context, SizeF64 mark, double gap, bool isMarkLast)
    {
        var room = control.PlacedChildren.IsEmpty ? 0 : mark.Width + gap;
        var label = context.Content(control, isMarkLast ? new InsetsF64(0, 0, room, 0) : new InsetsF64(room, 0, 0, 0), TextKind.Body);
        var size = context.RoundUp(new SizeF64(mark.Width, Math.Max(Math.Max(mark.Height, context.Sizes.Control), context.MinSize.Height)));
        var hints = label.AtLeast(size);
        return hints.Baseline is null ? hints with { Baseline = context.GetBaseline(size.Height) } : hints;
    }

    /// <summary>Gives the label its place beside the mark.</summary>
    public static void Arrange(Control control, ArrangeContext context, double markWidth, double gap, bool isMarkLast)
    {
        var (bounds, room) = (context.Bounds, context.Round(markWidth + gap));
        var place = isMarkLast ? new RectF64(0, 0, Math.Max(0, bounds.Width - room), bounds.Height) : new RectF64(Math.Min(bounds.Width, room), 0, bounds.Width, bounds.Height);
        foreach (var child in control.PlacedChildren)
        {
            context.Arrange(child, place, HorizontalAlignment.Start, VerticalAlignment.Center);
        }
    }

    /// <summary>Gets where the mark stands.</summary>
    public static RectF64 GetPlace(Control control, DrawContext context, SizeF64 mark, bool isMarkLast)
    {
        var bounds = context.Bounds;
        var (top, height) = (0d, bounds.Height);
        if (control.PlacedChildren is [var label, ..])
        {
            (top, height) = (label.Position.Y, Math.Min(label.Size.Height, context.Theme.Sizes.GetText(TextKind.Body).LineHeight));
        }

        var left = isMarkLast == control.IsRightToLeft ? 0 : bounds.Width - mark.Width;
        return RectF64.FromSize(left, Visual.Round(top + ((height - mark.Height) / 2), control.SystemWindow!.Scale), mark.Width, mark.Height);
    }
}
