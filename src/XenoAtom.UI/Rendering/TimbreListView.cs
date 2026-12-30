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
        return hints with { Natural = new SizeF64(Math.Max(hints.Natural.Width, empty.Natural.Width), Math.Max(hints.Natural.Height, empty.Natural.Height)) };
    }

    /// <inheritdoc/>
    public override void Arrange(ItemsView control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ScrollPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.EmptyPart, context.Bounds.Deflate(Padding), HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(ItemsView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ScrollPart);
        context.Draw(control.EmptyPart);
    }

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
