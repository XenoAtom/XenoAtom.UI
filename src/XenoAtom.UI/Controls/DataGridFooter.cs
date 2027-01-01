// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>What stands below the rows of a <see cref="DataGrid{T, TKey}"/> and does not go up and down with them: a text for each column, such as the sum of its numbers. The grid makes it.</summary>
public sealed class DataGridFooter : Control
{
    private readonly ItemsView _grid;
    private readonly GridColumns _columns;
    private readonly DataGridCells _frozen;
    private readonly DataGridCells _scrolled;
    private readonly DataGridCells _frozenAtEnd;

    internal DataGridFooter(ItemsView grid, GridColumns columns)
    {
        (_grid, _columns) = (grid, columns);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        AddChild(_frozen = new DataGridFooterCells(columns, ColumnPart.Start));
        AddChild(_scrolled = new DataGridFooterCells(columns, ColumnPart.Scrolled));
        AddChild(_frozenAtEnd = new DataGridFooterCells(columns, ColumnPart.End));
    }

    /// <summary>For a renderer: measures the texts.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <returns>The size.</returns>
    public SizeHints MeasureTexts(MeasureContext context)
    {
        var height = 0d;
        foreach (var child in Children)
        {
            height = Math.Max(height, context.Measure(child, LayoutConstraints.Unbounded).Natural.Height);
        }

        return new SizeHints { Natural = new SizeF64(0, height), ShrinkX = 1, GrowX = 1 };
    }

    /// <summary>For a renderer: gives the texts their places below the cells.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Arrange"/>.</param>
    /// <param name="place">The place for them, as wide as the footer.</param>
    public void ArrangeTexts(ArrangeContext context, RectF64 place)
    {
        if (_columns.Places is not { } places)
        {
            return;
        }

        var parts = places.GetPlacesBeside(_grid, context);
        _scrolled.SeenPart = new RectF64(parts.Seen.Left, place.Top, parts.Seen.Right, place.Bottom);
        Arrange(context, _frozen, parts.Start);
        Arrange(context, _scrolled, parts.Scrolled);
        Arrange(context, _frozenAtEnd, parts.End);

        void Arrange(ArrangeContext context, Visual part, (double Left, double Width) room)
            => context.Arrange(part, RectF64.FromSize(room.Left, place.Top, room.Width, place.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>For a renderer: draws the texts.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Render"/>.</param>
    public void DrawTexts(DrawContext context)
    {
        context.Draw(_scrolled);
        context.Draw(_frozen);
        context.Draw(_frozenAtEnd);
        _columns.Places?.DrawEdges(context, Round(_grid.Rows.Padding, SystemWindow!.Scale).Left, IsRightToLeft);
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDataGridFooter(this);
    }

    /// <inheritdoc/>
    /// <remarks>It is one text with all columns that have something to say, also those to the side.</remarks>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Text;
        if (_columns.Places is not { } places)
        {
            return;
        }

        var text = new StringBuilder();
        foreach (var place in places.Items)
        {
            if (_columns.GetFooter(place.Column) is { Text.Length: > 0 } footer)
            {
                text.Append(text.Length > 0 ? ", " : "").Append(place.Column.ShownTitle).Append(": ").Append(footer.Text);
                text.Append(footer.Unit is null ? "" : $" {footer.Unit}");
            }
        }

        semantics.Name = text.ToString();
    }
}

/// <summary>The texts of the footer that go together. They stand where the cells of a row would stand.</summary>
internal sealed class DataGridFooterCells(GridColumns columns, ColumnPart part) : DataGridCells(row: null, columns, part)
{
    private protected override DataGridColumn Choose(DataGridColumn column) => column;

    private protected override void ShowCell(DataGridColumn column, in CellWriter cell)
    {
        if (Columns.GetFooter(column) is not { Text.Length: > 0 } footer)
        {
            return;
        }

        if (footer.IsNumber)
        {
            cell.Number(footer.Text, footer.Unit);
        }
        else
        {
            cell.Text(footer.Text);
        }
    }

    private protected override Visual CreateVisual(DataGridColumn column) => throw new NotSupportedException();
}
