// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Has the editor of a <see cref="CellGrid"/> at the place of its cell.</summary>
internal sealed class CellEditHost(CellSurface surface) : CellHost(surface)
{
    /// <inheritdoc/>
    public override CellHostPlace? FindPlace()
    {
        _ = Surface.PlacesVersion;
        if (Surface.Grid.EditedCell is not var (source, cell) || !IsShown(source))
        {
            return null;
        }

        var range = source.Merges?.Find(cell) ?? new CellRange(cell);
        return FindPart(Surface.Rows, range.Row) is { } rows && FindPart(Surface.Columns, range.Column) is { } columns
            ? new CellHostPlace(rows, columns, new RectF64(columns.GetPlace(range.Column), rows.GetPlace(range.Row), columns.GetPlace(range.ColumnEnd), rows.GetPlace(range.RowEnd)), rows.Seen, columns.Seen)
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

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        if (Children is not [var editor])
        {
            return;
        }

        if (FindPlace() is not { } place)
        {
            // It keeps the keyboard, and the bar above the sheet shows the text.
            context.Arrange(editor, default, HorizontalAlignment.Start, VerticalAlignment.Top);
            return;
        }

        SetSeen(place);
        var (rows, columns, cell) = (place.Rows, place.Columns, place.Cells);

        // It can be larger than the cell, up to the edge of the cells that are seen with it. This edge is somewhere else after scrolling.
        var offset = Surface.Grid.ScrollPart.Offset;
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
            if (part.HasCells && !part.Axis.IsHidden(line) && part.Axis.CountVisibleBefore(line) - part.FirstNumber is >= 0 and var number && number < part.Count)
            {
                return part;
            }
        }

        return null;
    }
}
