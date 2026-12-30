// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws a bar with tools: only its buttons, because the bar is on a plate or in the title of a window.</summary>
public class TimbreToolBar : ControlRenderer<ToolBar>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreToolBar Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(ToolBar control, MeasureContext context) => context.Content(control, default, TextKind.Body);

    /// <inheritdoc/>
    public override void Arrange(ToolBar control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ItemsPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Center);
    }

    /// <inheritdoc/>
    public override void Render(ToolBar control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ItemsPart);
    }
}
