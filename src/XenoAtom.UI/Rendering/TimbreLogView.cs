// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A log in the design system Timbre: its lines, and below them the bar with the number of new ones. It has no face of its own, so put it on a <see cref="Plate"/>.</summary>
public class TimbreLogView : ControlRenderer<LogView>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreLogView Default { get; } = new();

    /// <summary>Gets the space around all lines.</summary>
    protected virtual InsetsF64 Padding => new(0, 8);

    /// <inheritdoc/>
    public override SizeHints Measure(LogView control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var hints = control.MeasureContent(context, Padding);
        var empty = context.Measure(control.EmptyPart, context.Constraints.Deflate(Padding)).Inflate(Padding);
        var bar = context.Measure(control.MorePart, context.Constraints);
        return hints with
        {
            Natural = new SizeF64(Math.Max(hints.Natural.Width, empty.Natural.Width), Math.Max(hints.Natural.Height, empty.Natural.Height) + bar.Natural.Height),
        };
    }

    /// <inheritdoc/>
    public override void Arrange(LogView control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        var bar = Math.Min(context.Measure(control.MorePart, new LayoutConstraints(bounds.Width, double.PositiveInfinity)).Natural.Height, bounds.Height);
        var lines = new RectF64(0, 0, bounds.Right, bounds.Bottom - bar);
        context.Arrange(control.ScrollPart, lines, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.EmptyPart, lines.Deflate(Padding), HorizontalAlignment.Center, VerticalAlignment.Center);
        context.Arrange(control.MorePart, new RectF64(0, lines.Bottom, bounds.Right, bounds.Bottom), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(LogView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ScrollPart);
        context.Draw(control.EmptyPart);
        context.Draw(control.MorePart);
    }

    /// <inheritdoc/>
    /// <remarks>The current line shows it. Without one the log has a ring.</remarks>
    protected override void DrawFocus(LogView control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.CurrentIndex < 0)
        {
            context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 2, ThemeColor.Accent);
        }
    }
}
