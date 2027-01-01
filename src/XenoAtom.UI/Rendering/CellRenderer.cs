// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Rendering;

/// <summary>Draws the cells of a grid. The app says what is in them with a <see cref="CellWriter"/>, and this one how it looks.</summary>
public abstract class CellRenderer : ControlRenderer<CellStrip>
{
    /// <inheritdoc/>
    public override SizeHints Measure(CellStrip control, MeasureContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.MeasureCells(context);
    }

    /// <inheritdoc/>
    public override void Arrange(CellStrip control, ArrangeContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.ArrangeCells(context);
    }

    /// <inheritdoc/>
    public override void Render(CellStrip control, DrawContext context)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.DrawCells(context, this);
    }

    /// <summary>Draws what is behind the cells of a <see cref="CellGrid"/>, and behind those that are merged. It has to cover what is below it.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place.</param>
    protected internal virtual void DrawGround(CellStrip control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, control.Area == CellArea.Cells ? ThemeColor.Plate : ThemeColor.PlateLow);
    }

    /// <summary>Draws a line between the rows or the columns of a <see cref="CellGrid"/>.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line, at the end of a row or a column.</param>
    /// <param name="isEdge">Whether the cells on one side of it stay while those on the other side are scrolled.</param>
    protected internal virtual void DrawGridLine(CellStrip control, DrawContext context, RectF64 place, bool isEdge)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, isEdge ? ThemeColor.LineStrong : ThemeColor.Line);
    }

    /// <summary>Draws the ground of a cell. What belongs to a selected row and to the one under the pointer stays visible above it.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cell.</param>
    /// <param name="color">The color.</param>
    protected internal virtual void DrawFill(CellStrip control, DrawContext context, RectF64 place, ThemeColor color)
    {
        ArgumentNullException.ThrowIfNull(control);
        DrawFill(context, place, color, control.IsSelected ? control.HasKeyboard ? ThemeColor.AccentSoft : ThemeColor.Choice : control.IsPointed ? ThemeColor.Hover : null);
    }

    /// <summary>Draws lines at edges of a cell. They are in the cell.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cell.</param>
    /// <param name="edges">The edges.</param>
    /// <param name="color">The color.</param>
    /// <param name="line">What the lines look like.</param>
    protected internal virtual void DrawBorder(CellStrip control, DrawContext context, RectF64 place, CellEdges edges, ThemeColor color, CellLine line)
    {
        ArgumentNullException.ThrowIfNull(control);
        var (left, right) = control.IsRightToLeft ? (CellEdges.End, CellEdges.Start) : (CellEdges.Start, CellEdges.End);
        var width = line switch
        {
            CellLine.Medium => 2,
            CellLine.Thick or CellLine.Double => 3,
            _ => 1,
        };
        if ((edges & CellEdges.Top) != 0)
        {
            DrawLine(context, RectF64.FromSize(place.Left, place.Top, place.Width, width), isVertical: false, color, line);
        }

        if ((edges & CellEdges.Bottom) != 0)
        {
            DrawLine(context, RectF64.FromSize(place.Left, place.Bottom - width, place.Width, width), isVertical: false, color, line);
        }

        if ((edges & left) != 0)
        {
            DrawLine(context, RectF64.FromSize(place.Left, place.Top, width, place.Height), isVertical: true, color, line);
        }

        if ((edges & right) != 0)
        {
            DrawLine(context, RectF64.FromSize(place.Right - width, place.Top, width, place.Height), isVertical: true, color, line);
        }
    }

    /// <summary>Draws a lamp.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the lamp.</param>
    /// <param name="state">What it shows.</param>
    protected internal abstract void DrawLamp(CellStrip control, DrawContext context, RectF64 place, LampState state);

    /// <summary>Draws a check box.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the check box.</param>
    /// <param name="isOn">Whether it is on.</param>
    /// <param name="canChange">Whether the user can press it.</param>
    protected internal abstract void DrawCheck(CellStrip control, DrawContext context, RectF64 place, bool isOn, bool canChange);

    /// <summary>Draws the arrow of an item in a tree that has others in it: down for an open one, and otherwise to where the text goes.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The square of the arrow.</param>
    /// <param name="isExpanded">Whether the item is open.</param>
    protected internal virtual void DrawArrow(CellStrip control, DrawContext context, RectF64 place, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Icon(isExpanded ? Icons.ChevronDown : Icons.ChevronRight, place, !control.IsEffectivelyEnabled ? ThemeColor.InkOff : control.IsSelected ? ThemeColor.InkSoft : ThemeColor.InkFaint);
    }

    /// <summary>Draws a mark around the cell to which the keys have gone.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cell.</param>
    protected internal abstract void DrawCurrent(CellStrip control, DrawContext context, RectF64 place);

    /// <summary>Draws the ground of a cell, and above it what belongs to its row. Both can be told.</summary>
    private protected static void DrawFill(DrawContext context, RectF64 place, ThemeColor color, ThemeColor? ofRow)
    {
        const float Most = .65f;
        context.Fill(place, color);
        if (ofRow is { } above)
        {
            var shown = context.GetColor(above);
            context.Fill(place, shown.WithAlpha(Math.Min(shown.A, Most)));
        }
    }

    private static void DrawLine(DrawContext context, RectF64 place, bool isVertical, ThemeColor color, CellLine line)
    {
        const double Dash = 4;
        const double Space = 3;
        if (line == CellLine.Double)
        {
            context.Fill(isVertical ? RectF64.FromSize(place.Left, place.Top, 1, place.Height) : RectF64.FromSize(place.Left, place.Top, place.Width, 1), color);
            context.Fill(isVertical ? RectF64.FromSize(place.Right - 1, place.Top, 1, place.Height) : RectF64.FromSize(place.Left, place.Bottom - 1, place.Width, 1), color);
        }
        else if (line == CellLine.Dashed)
        {
            var length = isVertical ? place.Height : place.Width;
            for (var at = 0d; at < length; at += Dash + Space)
            {
                var dash = Math.Min(Dash, length - at);
                context.Fill(isVertical ? RectF64.FromSize(place.Left, place.Top + at, place.Width, dash) : RectF64.FromSize(place.Left + at, place.Top, dash, place.Height), color);
            }
        }
        else
        {
            context.Fill(place, color);
        }
    }
}
