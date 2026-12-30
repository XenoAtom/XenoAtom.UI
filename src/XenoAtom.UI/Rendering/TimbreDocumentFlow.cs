// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a page in the design system Timbre. It has no ground of its own.</summary>
public class TimbreDocumentFlow : ControlRenderer<DocumentFlow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreDocumentFlow Default { get; } = new();

    /// <summary>Gets the space around all parts.</summary>
    protected virtual InsetsF64 Padding => new(0, 4, 0, 32);

    /// <inheritdoc/>
    public override SizeHints Measure(DocumentFlow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var hints = control.MeasureContent(context, Padding);
        var empty = context.Measure(control.EmptyPart, context.Constraints);
        return hints with { Natural = new SizeF64(Math.Max(hints.Natural.Width, empty.Natural.Width), Math.Max(hints.Natural.Height, empty.Natural.Height)) };
    }

    /// <inheritdoc/>
    public override void Arrange(DocumentFlow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ScrollPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        context.Arrange(control.EmptyPart, context.Bounds, HorizontalAlignment.Center, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(DocumentFlow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ScrollPart);
        context.Draw(control.EmptyPart);
    }

    /// <inheritdoc/>
    protected override void DrawFocus(DocumentFlow control, DrawContext context) => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 2, ThemeColor.Accent);
}
