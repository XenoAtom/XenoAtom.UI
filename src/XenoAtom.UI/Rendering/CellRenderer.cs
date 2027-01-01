// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the cells of a grid. The columns say what is in them, and this one how it looks.</summary>
public abstract class CellRenderer : ControlRenderer<DataGridCells>
{
    /// <inheritdoc/>
    public override SizeHints Measure(DataGridCells control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureCells(context);
    }

    /// <inheritdoc/>
    public override void Arrange(DataGridCells control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeCells(context);
    }

    /// <inheritdoc/>
    public override void Render(DataGridCells control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.DrawCells(context, this);
    }

    /// <summary>Draws a lamp.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the lamp.</param>
    /// <param name="state">What it shows.</param>
    protected internal abstract void DrawLamp(DataGridCells control, DrawContext context, RectF64 place, LampState state);

    /// <summary>Draws a check box.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the check box.</param>
    /// <param name="isOn">Whether it is on.</param>
    /// <param name="canChange">Whether the user can press it.</param>
    protected internal abstract void DrawCheck(DataGridCells control, DrawContext context, RectF64 place, bool isOn, bool canChange);

    /// <summary>Draws the arrow of an item in a tree that has others in it: down for an open one, and otherwise to where the text goes.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the arrow.</param>
    /// <param name="isExpanded">Whether the item is open.</param>
    protected internal virtual void DrawArrow(DataGridCells control, DrawContext context, RectF64 place, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(isExpanded ? Icons.ChevronDown : Icons.ChevronRight, place, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.Row.IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint);
    }

    /// <summary>Draws a mark around the cell to which the keys have gone.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cell.</param>
    protected internal abstract void DrawCurrent(DataGridCells control, DrawContext context, RectF64 place);
}
