// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>A row of a grid in the design system Timbre. It looks like one of a list: the selected one has the soft accent while the grid has the keyboard.</summary>
public class TimbreDataGridRow : ControlRenderer<DataGridRow>
{
    /// <summary>Gets the renderer.</summary>
    public static TimbreDataGridRow Default { get; } = new();

    /// <inheritdoc/>
    public override SizeHints Measure(DataGridRow control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureCells(context);
    }

    /// <inheritdoc/>
    public override void Arrange(DataGridRow control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeCells(context);
        RowShape.ArrangeActions(context, control);
    }

    /// <inheritdoc/>
    public override void Render(DataGridRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFace(control, context);
        control.DrawCells(context, control.IsEffectivelyEnabled ? ThemeColor.Ink : ThemeColor.InkOff);
        if (control.ShowsCurrent && !control.ShowsCurrentCell)
        {
            DrawCurrent(control, context);
        }

        RowShape.DrawActions(context, control);
    }

    /// <summary>Draws what is behind the row.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawFace(DataGridRow control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        RowShape.DrawFace(context, control);
    }

    /// <summary>Draws a mark around the row to which the keys have gone, when no cell has one.</summary>
    /// <param name="control">The row.</param>
    /// <param name="context">What it draws with.</param>
    protected virtual void DrawCurrent(DataGridRow control, DrawContext context) => context.Outline(context.Bounds, context.Theme.Sizes.ControlRadius, 1, ThemeColor.Accent);

    /// <inheritdoc/>
    /// <remarks>The grid has the keyboard, and not the row.</remarks>
    protected override void DrawFocus(DataGridRow control, DrawContext context)
    {
    }
}
