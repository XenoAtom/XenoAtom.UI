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
        var width = context.Constraints.MaxWidth;
        var around = GetHeight(control.HeaderPart, width, context) + GetHeight(control.FooterPart, width, context);
        return hints with { Natural = new SizeF64(Math.Max(hints.Natural.Width, empty.Natural.Width), Math.Max(hints.Natural.Height, empty.Natural.Height) + around) };
    }

    /// <inheritdoc/>
    public override void Arrange(ItemsView control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (bounds, room) = (context.Bounds, new LayoutConstraints(context.Bounds.Width, double.PositiveInfinity));
        var header = Math.Min(bounds.Height, control.HeaderPart is { } titles ? context.Measure(titles, room).Natural.Height : 0);
        var footer = Math.Min(bounds.Height - header, control.FooterPart is { } last ? context.Measure(last, room).Natural.Height : 0);
        var between = new RectF64(0, header, bounds.Width, bounds.Height - footer);
        context.Arrange(control.ScrollPart, between, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.EmptyPart, between.Deflate(Padding), HorizontalAlignment.Center, VerticalAlignment.Center);
        if (control.FooterPart is { } sums)
        {
            context.Arrange(sums, new RectF64(0, bounds.Height - footer, bounds.Width, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (control.HeaderPart is { } above)
        {
            context.Arrange(above, new RectF64(0, 0, bounds.Width, header), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    public override void Render(ItemsView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ScrollPart);
        context.Draw(control.EmptyPart);
        if (control.HeaderPart is { } header)
        {
            context.Draw(header);
        }

        if (control.FooterPart is { } footer)
        {
            context.Draw(footer);
        }
    }

    private static double GetHeight(Visual? part, double width, MeasureContext context)
        => part is null ? 0 : context.Measure(part, new LayoutConstraints(width, double.PositiveInfinity)).Natural.Height;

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
