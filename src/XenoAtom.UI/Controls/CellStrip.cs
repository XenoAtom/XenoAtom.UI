// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A part of a grid that draws several cells itself, so that a cell costs no visual. The grid makes it, and a <see cref="CellRenderer"/> says how the cells look.</summary>
public abstract class CellStrip : Control
{
    private protected CellStrip()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Gets which part of a <see cref="CellGrid"/> the cells are. Titles look different from the cells of a sheet.</summary>
    public virtual CellArea Area => CellArea.Cells;

    /// <summary>Gets whether the cells are selected together, as those of a selected row are.</summary>
    public virtual bool IsSelected => false;

    /// <summary>Gets whether the pointer is over what the cells belong to, such as their row.</summary>
    public virtual bool IsPointed => false;

    /// <summary>Gets whether the grid has the keyboard.</summary>
    public virtual bool HasKeyboard => false;

    internal ThemeSizes Sizes => Scope!.Sizes;

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCells(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
    }

    /// <summary>For the renderer: finds out how large the cells are.</summary>
    internal abstract SizeHints MeasureCells(MeasureContext context);

    /// <summary>For the renderer: gives the visuals in the cells their places.</summary>
    internal abstract void ArrangeCells(ArrangeContext context);

    /// <summary>For the renderer: draws the cells.</summary>
    internal abstract void DrawCells(DrawContext context, CellRenderer renderer);

    /// <summary>Takes room for a mark in the cell that is measured or drawn now.</summary>
    /// <returns>Its place.</returns>
    internal abstract RectF64 Take(double width, double height, double gap);

    /// <summary>Gets the place of the cell that is drawn now.</summary>
    internal abstract RectF64 CellPlace { get; }

    /// <summary>Hears that the cell that is drawn now has a ground.</summary>
    internal virtual void OnFilled()
    {
    }

    /// <summary>Adds the size of a text with a style to the one of the cell.</summary>
    internal abstract void AddText(ReadOnlySpan<char> text, in CellTextStyle style);

    /// <summary>Draws a text with a style in the room of the cell that is left.</summary>
    internal abstract void DrawText(DrawContext context, ReadOnlySpan<char> text, in CellTextStyle style);

    /// <summary>Adds the width of a text to the one of the cell.</summary>
    internal abstract void AddText(ReadOnlySpan<char> text, TextKind kind, string? unit);

    /// <summary>Draws a text in the room of the cell that is left.</summary>
    internal abstract void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, string? unit, ThemeColor color);

    /// <summary>Tells how wide a text and the line below it are.</summary>
    internal abstract void AddText(ReadOnlySpan<char> text, TextKind kind, ReadOnlySpan<char> detail);

    /// <summary>Draws a text and the line below it. Both together are in the middle of the cell.</summary>
    internal abstract void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, ThemeColor color, ReadOnlySpan<char> detail);
}
