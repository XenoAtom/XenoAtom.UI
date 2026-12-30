// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a breadcrumb: its parts from the start on, or the field in which somebody writes a path. It has no face of its own.</summary>
public class TimbreBreadcrumb : ControlRenderer<Breadcrumb>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreBreadcrumb Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(Breadcrumb control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var hints = context.Measure(control.ItemsPart, context.Constraints);
        if (control.Editor is { } editor)
        {
            // The place stays as wide as the parts have made it.
            _ = context.Measure(editor, context.Constraints);
        }

        return hints.AtLeast(context.RoundUp(new SizeF64(0, context.Sizes.Control)));
    }

    /// <inheritdoc/>
    public override void Arrange(Breadcrumb control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (control.Editor is { } editor)
        {
            context.Arrange(editor, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Center);
        }

        context.Arrange(control.ItemsPart, context.Bounds, HorizontalAlignment.Start, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(Breadcrumb control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.Editor ?? control.ItemsPart);
    }
}
