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

    // All texts in one. Who asks often what the footer says costs nothing.
    private readonly Computed<string> _text;

    // Those of the first columns, of those that are scrolled, and of the last ones. They are made when somebody wants to see the footer.
    private (DataGridCells Start, DataGridCells Scrolled, DataGridCells End)? _parts;

    internal DataGridFooter(ItemsView grid, GridColumns columns)
    {
        (_grid, _columns, _text) = (grid, columns, new Computed<string>(GetText));
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>Makes what shows the texts. The grid calls it in a frame in which the footer can be seen.</summary>
    internal void Update()
    {
        if (_parts is null)
        {
            var parts = (Create(ColumnPart.Start), Create(ColumnPart.Scrolled), Create(ColumnPart.End));
            _parts = parts;
        }

        DataGridCells Create(ColumnPart part)
        {
            var cells = new DataGridFooterCells(_columns, part);
            AddChild(cells);
            return cells;
        }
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
        _ = Children.Length;
        if (_columns.Places is not { } places || _parts is not var (start, scrolled, end))
        {
            return;
        }

        var rooms = places.GetPlacesBeside(_grid, context);
        scrolled.SeenPart = new RectF64(rooms.Seen.Left, place.Top, rooms.Seen.Right, place.Bottom);
        Arrange(context, start, rooms.Start);
        Arrange(context, scrolled, rooms.Scrolled);
        Arrange(context, end, rooms.End);

        void Arrange(ArrangeContext context, Visual part, (double Left, double Width) room)
            => context.Arrange(part, RectF64.FromSize(room.Left, place.Top, room.Width, place.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
    }

    /// <summary>For a renderer: draws the texts.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Render"/>.</param>
    public void DrawTexts(DrawContext context)
    {
        foreach (var child in Children)
        {
            context.Draw(child);
        }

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
        semantics.Name = _text.Value;
    }

    private string GetText()
    {
        // The totals of very many items take time, and nobody wants them before the footer is shown.
        if (!IsVisible || _columns.Places is not { } places)
        {
            return "";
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

        return text.ToString();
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
