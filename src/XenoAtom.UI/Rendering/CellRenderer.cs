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

    /// <summary>Draws what stands in the place of a cell of a <see cref="CellGrid"/> that is not loaded: a quiet bar, and a sign when it could not be loaded.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cell.</param>
    /// <param name="hasFailed">Whether it could not be loaded. Otherwise it is on its way.</param>
    protected internal virtual void DrawWaiting(CellStrip control, DrawContext context, RectF64 place, bool hasFailed)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Side = 7;
        if (place.Width <= 2 * Side || place.Height < 8)
        {
            return;
        }

        if (hasFailed)
        {
            var side = Math.Min(context.Theme.Sizes.SmallIcon, place.Height - 4);
            var left = control.IsRightToLeft ? place.Right - Side - side : place.Left + Side;
            context.Icon(Icons.Warning, RectF64.FromSize(left, place.Top + ((place.Height - 1 - side) / 2), side, side), control.IsEffectivelyEnabled ? ThemeColor.CautionInk : ThemeColor.InkOff);
            return;
        }

        const double Height = 6;
        var width = Math.Min(44, (place.Width - (2 * Side)) * .6);
        var start = control.IsRightToLeft ? place.Right - Side - width : place.Left + Side;
        context.Fill(RectF64.FromSize(start, place.Top + ((place.Height - 1 - Height) / 2), width, Height), Height / 2, ThemeColor.Line);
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

    /// <summary>Draws what belongs to a group of rows or columns in a <see cref="CellGrid"/>: its line, and the button that opens and closes it.</summary>
    /// <param name="control">The cells. Its <see cref="CellStrip.Area"/> tells whether these are groups of rows or of columns.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of a row or column at one level.</param>
    /// <param name="parts">What is there.</param>
    protected internal virtual void DrawOutline(CellStrip control, DrawContext context, RectF64 place, CellOutlineParts parts)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Button = 13;
        var isForRows = control.Area == CellArea.RowOutlines;
        var (isButton, isOpen) = ((parts & (CellOutlineParts.Open | CellOutlineParts.Close)) != 0, (parts & CellOutlineParts.Close) != 0);
        var (hasBefore, hasAfter) = ((parts & CellOutlineParts.LineBefore) != 0, (parts & CellOutlineParts.LineAfter) != 0);
        if (!isForRows && control.IsRightToLeft)
        {
            (hasBefore, hasAfter) = (hasAfter, hasBefore);
        }

        var center = new PointF64(Math.Floor(place.Left + (place.Width / 2)), Math.Floor(place.Top + (place.Height / 2)));
        var half = Math.Floor(Math.Min(Button, Math.Min(place.Width, place.Height) - 2) / 2);
        var line = ThemeColor.LineStrong;
        var (start, middle, end) = isForRows ? (place.Top, center.Y, place.Bottom) : (place.Left, center.X, place.Right);
        var gap = isButton ? half : 0;
        if (hasBefore)
        {
            Draw(context, start, middle - gap + (isButton ? 0 : 1), 0, 1);
        }

        if (hasAfter)
        {
            Draw(context, middle + gap + (isButton ? 1 : 0), end, 0, 1);
        }

        if (!isButton)
        {
            if (hasBefore != hasAfter)
            {
                // The end of the group: a short line to the side where the titles are.
                Draw(context, middle, middle + 1, 0, isForRows && control.IsRightToLeft ? -4 : 5);
            }

            return;
        }

        var box = RectF64.FromSize(center.X - half, center.Y - half, (2 * half) + 1, (2 * half) + 1);
        context.Fill(box, 2, ThemeColor.Key);
        context.Outline(box, 2, 1, line);
        var reach = Math.Max(1, half - 3);
        context.Fill(RectF64.FromSize(center.X - reach, center.Y, (2 * reach) + 1, 1), ThemeColor.Ink);
        if (!isOpen)
        {
            context.Fill(RectF64.FromSize(center.X, center.Y - reach, 1, (2 * reach) + 1), ThemeColor.Ink);
        }

        void Draw(DrawContext context, double from, double to, double side, double width)
        {
            if (to > from)
            {
                var across = isForRows ? center.X : center.Y;
                var (near, far) = (Math.Min(across + side, across + side + width), Math.Max(across + side, across + side + width));
                context.Fill(isForRows ? new RectF64(near, from, far, to) : new RectF64(from, near, to, far), line);
            }
        }
    }

    /// <summary>Draws a mark around the cell to which the keys have gone.</summary>
    /// <param name="control">The cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cell.</param>
    protected internal abstract void DrawCurrent(CellStrip control, DrawContext context, RectF64 place);

    /// <summary>Draws the ground of selected cells in a <see cref="CellGrid"/>, above what is in them. The active cell is left out.</summary>
    /// <param name="control">What is above the cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cells. It can go beyond the edge.</param>
    protected internal virtual void DrawSelection(CellStrip control, DrawContext context, RectF64 place)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Fill(place, GetTint(context, control.HasKeyboard ? ThemeColor.Accent : ThemeColor.InkSoft, .13f));
    }

    /// <summary>Draws the frame of a selected range in a <see cref="CellGrid"/>.</summary>
    /// <param name="control">What is above the cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the range. It can go beyond the edge.</param>
    /// <param name="isActive">Whether the keys are in this range.</param>
    protected internal virtual void DrawSelectionFrame(CellStrip control, DrawContext context, RectF64 place, bool isActive)
    {
        ArgumentNullException.ThrowIfNull(control);
        context.Outline(place, 0, isActive ? 2 : 1, control.HasKeyboard ? ThemeColor.Accent : ThemeColor.InkFaint);
    }

    /// <summary>Draws the line between two rows or columns of a <see cref="CellGrid"/> where the hand would leave the ones that it holds.</summary>
    /// <param name="control">What is above the cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the line.</param>
    protected internal virtual void DrawDropLine(CellStrip control, DrawContext context, RectF64 place) => context.Fill(place, ThemeColor.Accent);

    /// <summary>Draws a frame around cells of a <see cref="CellGrid"/> that are marked: a <see cref="CellMark"/> of the app, what was cut, or the place to which the hand moves cells.</summary>
    /// <param name="control">What is above the cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the cells. It can go beyond the edge.</param>
    /// <param name="color">The color.</param>
    /// <param name="isDashed">Whether the frame is dashed.</param>
    /// <param name="hasGround">Whether the cells have a light ground of this color.</param>
    protected internal virtual void DrawMark(CellStrip control, DrawContext context, RectF64 place, ThemeColor color, bool isDashed, bool hasGround)
    {
        ArgumentNullException.ThrowIfNull(control);
        if (hasGround)
        {
            context.Fill(place, GetTint(context, color, .13f));
        }

        if (!isDashed)
        {
            context.Outline(place, 0, 2, color);
            return;
        }

        const double Width = 2;
        DrawLine(context, RectF64.FromSize(place.Left, place.Top, place.Width, Width), isVertical: false, color, CellLine.Dashed);
        DrawLine(context, RectF64.FromSize(place.Left, place.Bottom - Width, place.Width, Width), isVertical: false, color, CellLine.Dashed);
        DrawLine(context, RectF64.FromSize(place.Left, place.Top, Width, place.Height), isVertical: true, color, CellLine.Dashed);
        DrawLine(context, RectF64.FromSize(place.Right - Width, place.Top, Width, place.Height), isVertical: true, color, CellLine.Dashed);
    }

    /// <summary>Draws the handle at the corner of the selected range in a <see cref="CellGrid"/>, with which somebody goes on with its cells.</summary>
    /// <param name="control">What is above the cells.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="corner">The corner of the frame around the range.</param>
    protected internal virtual void DrawFillHandle(CellStrip control, DrawContext context, PointF64 corner)
    {
        ArgumentNullException.ThrowIfNull(control);
        const double Size = 7;
        var place = RectF64.FromSize(corner.X - (Size / 2) - 1, corner.Y - (Size / 2) - 1, Size, Size);
        context.Fill(place.Inflate(1), ThemeColor.Plate);
        context.Fill(place, control.HasKeyboard ? ThemeColor.Accent : ThemeColor.InkFaint);
    }

    /// <summary>Draws the sign at the titles of rows or columns in a <see cref="CellGrid"/> that have selected cells, above their texts.</summary>
    /// <param name="control">What is above the titles. Its <see cref="CellStrip.Area"/> says which ones they are.</param>
    /// <param name="context">What it draws with.</param>
    /// <param name="place">The place of the titles.</param>
    /// <param name="isWhole">Whether all of their cells are selected.</param>
    protected internal virtual void DrawSelectedTitle(CellStrip control, DrawContext context, RectF64 place, bool isWhole)
    {
        ArgumentNullException.ThrowIfNull(control);

        // The frame of the selection often begins right beside the titles, so they have no line of their own.
        context.Fill(place, GetTint(context, control.HasKeyboard ? ThemeColor.Accent : ThemeColor.InkSoft, isWhole ? .36f : .2f));
    }

    /// <summary>Draws the ground of a cell, and above it what belongs to its row. Both can be told.</summary>
    private protected static void DrawFill(DrawContext context, RectF64 place, ThemeColor color, ThemeColor? ofRow) => DrawFill(context, place, radius: 0, color, ofRow);

    /// <summary>Draws the ground of a cell or a row, and above it what belongs to the row. Both can be told.</summary>
    internal static void DrawFill(DrawContext context, RectF64 place, double radius, ThemeColor color, ThemeColor? ofRow)
    {
        const float Most = .65f;
        context.Fill(place, radius, color);
        if (ofRow is { } above)
        {
            var shown = context.GetColor(above);
            context.Fill(place, radius, shown.WithAlpha(Math.Min(shown.A, Most)));
        }
    }

    /// <summary>Gets a color through which the texts below it can be read.</summary>
    private static Color GetTint(DrawContext context, ThemeColor color, float alpha)
    {
        // Light is added to a dark ground, and the same part of it is seen much more there.
        var isDark = context.GetColor(ThemeColor.Ink).G > context.GetColor(ThemeColor.Plate).G;
        return context.GetColor(color).WithAlpha(isDark ? alpha / 2 : alpha);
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
