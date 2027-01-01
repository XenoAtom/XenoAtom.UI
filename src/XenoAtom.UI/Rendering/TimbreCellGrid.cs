// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A <see cref="CellGrid"/> in the design system Timbre. The <see cref="TimbreCells"/> draw the cells, the titles and the lines.</summary>
public class TimbreCellGrid : ControlRenderer<CellGrid>
{
    /// <summary>Gets the renderer that all grids share.</summary>
    public static TimbreCellGrid Default { get; } = new();

    /// <summary>Gets the size of a grid when nothing else gives it one.</summary>
    protected virtual SizeF64 NaturalSize => new(640, 320);

    /// <inheritdoc/>
    public override SizeHints Measure(CellGrid control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureCells(context, NaturalSize);
    }

    /// <inheritdoc/>
    public override void Arrange(CellGrid control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Arrange(control.ScrollPart, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <inheritdoc/>
    public override void Render(CellGrid control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Draw(control.ScrollPart);
    }
}
