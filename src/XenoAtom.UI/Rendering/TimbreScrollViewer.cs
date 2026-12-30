// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A <see cref="ScrollViewer"/> in the design system Timbre. Its bars stand beside the content, so they never cover a control.</summary>
public class TimbreScrollViewer : ControlRenderer<ScrollViewer>
{
    /// <summary>Gets the renderer that all scroll viewers share.</summary>
    public static TimbreScrollViewer Default { get; } = new();

    /// <summary>Gets the width of the vertical bar, which is the height of the other one.</summary>
    protected virtual double BarSize => 12;

    /// <inheritdoc/>
    public override SizeHints Measure(ScrollViewer control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureContent(context, BarSize);
    }

    /// <inheritdoc/>
    public override void Arrange(ScrollViewer control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeContent(context, BarSize);
    }

    /// <inheritdoc/>
    public override void Render(ScrollViewer control, DrawContext context) => context.Content(control, context.Ink);

    /// <inheritdoc/>
    protected override void DrawFocus(ScrollViewer control, DrawContext context) => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 2, ThemeColor.Accent);
}
