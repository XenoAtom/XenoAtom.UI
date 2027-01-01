// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>The common title of several columns in the design system Timbre: a small text, and a line that goes over its columns.</summary>
public class TimbreDataGridGroupTitle : ControlRenderer<DataGridGroupTitle>
{
    private const double Line = 1;

    /// <summary>Gets the renderer.</summary>
    public static TimbreDataGridGroupTitle Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(DataGridGroupTitle control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var hints = context.Measure(control.Label, LayoutConstraints.Unbounded, TextKind.Overline);
        return new SizeHints(context.RoundUp(new SizeF64(hints.Natural.Width + (2 * RowShape.Side), Math.Max(hints.Natural.Height + Line, context.Sizes.Row))));
    }

    /// <inheritdoc/>
    public override void Arrange(DataGridGroupTitle control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.Label, context.Bounds.Deflate(new InsetsF64(RowShape.Side, 0, RowShape.Side, Line)), HorizontalAlignment.Start, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(DataGridGroupTitle control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        var bounds = context.Bounds;
        context.Draw(control.Label, control.IsEffectivelyEnabled ? ThemeColor.InkSoft : ThemeColor.InkOff);

        // It ends before the next group begins, so that one sees which columns belong together.
        context.Fill(new RectF64(RowShape.Side, bounds.Height - Line, Math.Max(RowShape.Side, bounds.Width - RowShape.Side), bounds.Height), ThemeColor.LineStrong);
    }
}
