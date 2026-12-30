// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A list in the design system Timbre: its rows with a little space around them. It has no face of its own, so put it on a <see cref="Plate"/>.</summary>
public class TimbreListView : ControlRenderer<ItemsView>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreListView Default { get; } = new();

    /// <summary>Gets the space around all rows.</summary>
    protected virtual InsetsF64 Padding => new(4);

    /// <inheritdoc/>
    public override SizeHints Measure(ItemsView control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var hints = control.MeasureContent(context, Padding);
        var empty = context.Measure(control.EmptyPart, context.Constraints.Deflate(Padding)).Inflate(Padding);
        var header = GetHeaderHeight(control, context.Constraints.MaxWidth, context);
        return hints with { Natural = new SizeF64(Math.Max(hints.Natural.Width, empty.Natural.Width), Math.Max(hints.Natural.Height, empty.Natural.Height) + header) };
    }

    /// <inheritdoc/>
    public override void Arrange(ItemsView control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, header) = (context.Bounds, 0d);
        if (control.HeaderPart is { } part)
        {
            header = Math.Min(bounds.Height, context.Measure(part, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural.Height);
        }

        var below = new RectF64(0, header, bounds.Width, bounds.Height);
        context.Arrange(control.ScrollPart, below, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.EmptyPart, below.Deflate(Padding), HorizontalAlignment.Center, VerticalAlignment.Center);
        if (control.HeaderPart is { } titles)
        {
            context.Arrange(titles, new RectF64(0, 0, bounds.Width, header), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    public override void Render(ItemsView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ScrollPart);
        context.Draw(control.EmptyPart);
        if (control.HeaderPart is { } part)
        {
            context.Draw(part);
        }
    }

    private static double GetHeaderHeight(ItemsView control, double width, MeasureContext context)
        => control.HeaderPart is { } part ? context.Measure(part, new LayoutConstraints(width, double.PositiveInfinity)).Natural.Height : 0;

    /// <inheritdoc/>
    /// <remarks>The current row shows it. Without one the list has a ring.</remarks>
    protected override void DrawFocus(ItemsView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.CurrentIndex < 0)
        {
            context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 2, ThemeColor.Accent);
        }
    }
}
