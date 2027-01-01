// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Has the editor of a <see cref="CellGrid"/> at the place of its cell. It is scrolled as the cells around it are.</summary>
internal sealed partial class CellEditHost : Visual
{
    private readonly CellSurface _surface;

    public CellEditHost(CellSurface surface)
    {
        _surface = surface;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Gets or sets which parts of the grid have the cell, or <see langword="null"/> when nobody can see it now, such as while the grid shows another sheet.</summary>
    [Bindable]
    internal partial (CellPartKind Rows, CellPartKind Columns)? Part { get; private set; }

    [Bindable]
    private partial RectF64 SeenPart { get; set; }

    /// <summary>Gets the parts with the cell, and where it is in them.</summary>
    public (CellPart Rows, CellPart Columns, RectF64 Cell)? FindCell()
    {
        _ = _surface.PlacesVersion;
        var grid = _surface.Grid;
        if (grid.EditedCell is not var (source, cell) || !ReferenceEquals(source, grid.Source) || !ReferenceEquals(source.Rows, _surface.Rows.Axis) || !ReferenceEquals(source.Columns, _surface.Columns.Axis))
        {
            return null;
        }

        var range = source.Merges?.Find(cell) ?? new CellRange(cell);
        return FindPart(_surface.Rows, range.Row) is { } rows && FindPart(_surface.Columns, range.Column) is { } columns
            ? (rows, columns, new RectF64(columns.GetPlace(range.Column), rows.GetPlace(range.Row), columns.GetPlace(range.ColumnEnd), rows.GetPlace(range.RowEnd)))
            : null;
    }

    /// <summary>Shows an editor, or nothing.</summary>
    public void SetEditor(Visual? editor)
    {
        if (Children is [var old])
        {
            RemoveChild(old);
        }

        if (editor is not null)
        {
            AddChild(editor);
        }
    }

    /// <summary>Takes the parts that have the cell now.</summary>
    public void Update() => Part = FindCell() is var (rows, columns, _) ? (rows.Kind, columns.Kind) : null;

    /// <inheritdoc/>
    internal override ScrollLink? FollowedScroll
    {
        get
        {
            if (Part is not var (rows, columns))
            {
                return null;
            }

            var (x, y) = (columns == CellPartKind.Scrolled ? 1 : 0, rows == CellPartKind.Scrolled ? 1 : 0);
            return x + y > 0 && _surface.Grid.ScrollPart.Scroller is { } scroller ? new ScrollLink(scroller, new SizeF64(x, y), SeenPart) : null;
        }
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (Children is not [var editor])
        {
            return;
        }

        if (FindCell() is not var (rows, columns, cell))
        {
            // It keeps the keyboard, and the bar above the sheet shows the text.
            context.Arrange(editor, default, HorizontalAlignment.Start, VerticalAlignment.Top);
            return;
        }

        var width = _surface.Bounds.Width;
        var (left, right) = IsRightToLeft ? (width - columns.Seen.End, width - columns.Seen.Start) : columns.Seen;
        SeenPart = new RectF64(left, rows.Seen.Start, right, rows.Seen.End);

        // It can be larger than the cell, up to the edge of the cells that are seen with it.
        var offset = _surface.Grid.ScrollPart.Bind.Offset.Peek();
        var room = new SizeF64(
            Math.Max(cell.Width, columns.Seen.End - columns.Place - cell.Left + (columns.Kind == CellPartKind.Scrolled ? offset.X : 0)),
            Math.Max(cell.Height, rows.Seen.End - rows.Place - cell.Top + (rows.Kind == CellPartKind.Scrolled ? offset.Y : 0)));
        if (editor is TextArea { IsInCell: true } field)
        {
            field.CellHeight = cell.Height;
        }

        var natural = context.Measure(editor, new LayoutConstraints(room)).Natural;
        var size = new SizeF64(Math.Clamp(natural.Width, cell.Width, room.Width), Math.Clamp(natural.Height, cell.Height, room.Height));
        context.Arrange(editor, RectF64.FromSize(cell.Left, cell.Top, size.Width, size.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    private static CellPart? FindPart(CellLines lines, int line)
    {
        foreach (var part in lines.Parts)
        {
            if (part.Kind != CellPartKind.Titles && !part.Axis.IsHidden(line) && part.Axis.CountVisibleBefore(line) - part.FirstNumber is >= 0 and var number && number < part.Count)
            {
                return part;
            }
        }

        return null;
    }
}
