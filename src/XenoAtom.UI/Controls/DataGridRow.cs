// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A row of a <see cref="DataGrid{T, TKey}"/>. It is as wide as what can be seen, and the cells in it are scrolled to the side. The grid makes it.</summary>
public sealed class DataGridRow : ItemRow, ITreeItemRow
{
    private readonly Func<DataGridRow, ColumnPart, DataGridCells> _create;
    private readonly Func<string> _getName;
    private readonly LeavingParts _leaving;

    internal DataGridRow(ItemsView owner, IDataGrid grid, Func<DataGridRow, ColumnPart, DataGridCells> create, Func<string> getName) : base(owner)
    {
        (Grid, _create, _getName, _leaving) = (grid, create, getName, new LeavingParts(this, RemoveChild));
        Tree = grid.IsTree ? new DataGridTreePlace((ITree)grid) : null;
        AddChild(ScrolledPart = create(this, ColumnPart.Scrolled));
    }

    /// <summary>Gets the cells of the first columns, which stay while the others are scrolled to the side, or <see langword="null"/> when none stays.</summary>
    public DataGridCells? FrozenPart { get; private set; }

    /// <summary>Gets the cells of the last columns, which stay while the others are scrolled to the side, or <see langword="null"/> when none stays.</summary>
    public DataGridCells? FrozenAtEndPart { get; private set; }

    /// <summary>Gets the cells that are scrolled to the side.</summary>
    public DataGridCells ScrolledPart { get; }

    /// <summary>Gets whether the cell of the current column shows where the keys go. Then the row does not.</summary>
    public bool ShowsCurrentCell => Owner.HasKeyboard && IsCurrent && SystemWindow is { IsFocusVisible: true } && Grid.Columns.Places?.IndexOf(Grid.Columns.Current) >= 0 && !Owner.SelectsCells;

    /// <inheritdoc/>
    private protected override bool ShowsActiveCell => Owner.SelectsCells;

    /// <summary>Gets the ground that <see cref="DataGrid{T, TKey}.RowFill"/> gives the row, or <see langword="null"/>.</summary>
    public ThemeColor? Fill => Grid.GetRowFill(this);

    /// <inheritdoc/>
    internal override ThemeColor? Face => Fill;

    /// <summary>Gets how deep the item is in others. It is 0 for those that are in no other one, and in a grid that is no tree.</summary>
    public int Level => Tree?.Level ?? 0;

    /// <summary>Gets whether there is something in the item, or whether nobody knows yet.</summary>
    public bool HasChildren => Tree is { HasChildren: true };

    /// <summary>Gets whether what is in the item has its rows below this one.</summary>
    public bool IsExpanded => Tree is { IsExpanded: true };

    /// <summary>Gets the place in the tree, or <see langword="null"/> in a grid that is none.</summary>
    internal DataGridTreePlace? Tree { get; }

    internal IDataGrid Grid { get; }

    /// <inheritdoc/>
    internal override bool IsEdited => ScrolledPart.Edited is not null || FrozenPart?.Edited is not null || FrozenAtEndPart?.Edited is not null;

    /// <inheritdoc/>
    internal override void MakeParts()
    {
        if (Grid.Columns.Bind.Places.Peek() is not null)
        {
            UpdateParts();
        }
    }

    /// <inheritdoc/>
    internal override void OnOtherItem()
    {
        ScrolledPart.OnOtherItem();
        FrozenPart?.OnOtherItem();
        FrozenAtEndPart?.OnOtherItem();
    }

    /// <summary>Makes what the columns of now need. It runs before the row is measured.</summary>
    internal void UpdateParts()
    {
        _leaving.Update();
        var hasFrozen = Grid.Columns.Places!.Frozen > 0;
        if (hasFrozen && FrozenPart is null)
        {
            // The keyboard comes to it first, as in the header.
            InsertChild(0, FrozenPart = _create(this, ColumnPart.Start));
        }
        else if (!hasFrozen && FrozenPart is { } part)
        {
            FrozenPart = null;
            _leaving.Add(part);
        }

        var places = Grid.Columns.Places!;
        var hasEnd = places.ScrolledEnd < places.Items.Length;
        if (hasEnd && FrozenAtEndPart is null)
        {
            InsertChild(FrozenPart is null ? 1 : 2, FrozenAtEndPart = _create(this, ColumnPart.End));
        }
        else if (!hasEnd && FrozenAtEndPart is { } end)
        {
            FrozenAtEndPart = null;
            _leaving.Add(end);
        }

        FrozenPart?.UpdateVisuals();
        ScrolledPart.UpdateVisuals();
        FrozenAtEndPart?.UpdateVisuals();
    }

    /// <summary>Shows which cells are selected.</summary>
    internal void ShowSelected(in DataGridCells.RowCells selected)
    {
        ScrolledPart.Selected = selected;
        if (FrozenPart is { } part)
        {
            part.Selected = selected;
        }

        if (FrozenAtEndPart is { } last)
        {
            last.Selected = selected;
        }
    }

    /// <summary>For a renderer: measures the cells.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <returns>The size.</returns>
    public SizeHints MeasureCells(MeasureContext context)
    {
        _ = Children.Length;
        var places = Grid.Columns.Places;
        var constraints = new LayoutConstraints(double.PositiveInfinity, context.Constraints.MaxHeight);
        var height = context.Measure(ScrolledPart, constraints).Natural.Height;
        height = FrozenPart is { } part ? Math.Max(height, context.Measure(part, constraints).Natural.Height) : height;
        height = FrozenAtEndPart is { } last ? Math.Max(height, context.Measure(last, constraints).Natural.Height) : height;
        return new SizeHints { Natural = context.RoundUp(new SizeF64(places?.Total ?? 0, height)), ShrinkX = 1 };
    }

    /// <summary>For a renderer: gives the cells their places.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Arrange"/>.</param>
    public void ArrangeCells(ArrangeContext context)
    {
        _ = Children.Length;
        if (Grid.Columns.Places is not { } places)
        {
            return;
        }

        var (bounds, start) = (context.Bounds, places.FrozenWidth);

        // The mark around a field in which somebody writes goes a bit over the row.
        const double Over = 3;
        var end = FrozenAtEndPart is null ? bounds.Width : places.EndLeft;
        var (left, right) = IsRightToLeft ? (Math.Max(0, bounds.Width - end), Math.Max(0, bounds.Width - start)) : (Math.Min(start, bounds.Width), end);
        ScrolledPart.SeenPart = new RectF64(left, -Over, right, bounds.Height + Over);
        context.Arrange(ScrolledPart, RectF64.FromSize(start, 0, FrozenAtEndPart is null ? Math.Max(places.Total, bounds.Width) - start : places.GetWidth(ColumnPart.Scrolled), bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        if (FrozenPart is { } part)
        {
            context.Arrange(part, RectF64.FromSize(0, 0, start, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        if (FrozenAtEndPart is { } last)
        {
            context.Arrange(last, RectF64.FromSize(end, 0, places.EndWidth, bounds.Height), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <summary>For a renderer: draws the cells.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Render"/>.</param>
    /// <param name="ink">The color of their texts.</param>
    public void DrawCells(DrawContext context, ThemeColor ink)
    {
        _ = Children.Length;
        context.Draw(ScrolledPart, ink);
        if (FrozenPart is { } part)
        {
            context.Draw(part, ink);
        }

        if (FrozenAtEndPart is { } last)
        {
            context.Draw(last, ink);
        }

        Grid.Columns.Places?.DrawEdges(context, left: 0, IsRightToLeft);
    }

    /// <summary>Gets the cells of a column.</summary>
    internal DataGridCells? GetPart(DataGridColumn column)
        => Grid.Columns.Bind.Places.Peek() is { } places && places.IndexOf(column) is >= 0 and var index ? GetPart(places.GetPart(index)) : null;

    private DataGridCells? GetPart(ColumnPart part) => part switch
    {
        ColumnPart.Start => FrozenPart,
        ColumnPart.Scrolled => ScrolledPart,
        _ => FrozenAtEndPart,
    };

    /// <inheritdoc/>
    bool ITreeItemRow.HitsArrow(in Input.PointerEvent e) => Tree is not null && FindPart(e) is var (part, x) && part.HitsArrow(x);

    /// <inheritdoc/>
    void ITreeItemRow.ShowPlace(int level, bool hasChildren, bool isExpanded, bool isLoading, SemanticPosition place)
        => (Tree!.Level, Tree.HasChildren, Tree.IsExpanded, Tree.IsLoading) = (level, hasChildren, isExpanded, isLoading);

    /// <summary>Finds the column under the pointer.</summary>
    internal DataGridColumn? FindColumn(in Input.PointerEvent e) => FindPart(e) is var (part, x) ? part.FindColumn(x) : null;

    /// <summary>Gets whether the row shows nothing under the pointer.</summary>
    internal bool IsFree(in Input.PointerEvent e) => FindPart(e) is var (part, x) && part.IsFree(x);

    private (DataGridCells Part, double X) FindPart(in Input.PointerEvent e)
    {
        if (FrozenPart is { } part && e.GetPosition(part).X is var x && x >= 0 && x < part.Size.Width)
        {
            return (part, x);
        }

        if (FrozenAtEndPart is { } last && e.GetPosition(last).X is var place && place >= 0 && place < last.Size.Width)
        {
            return (last, place);
        }

        return (ScrolledPart, e.GetPosition(ScrolledPart).X);
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetDataGridRow(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Row;
        semantics.Name = _getName();
        semantics.Value = IsCurrent ? Grid.GetCurrentCellText(this) : null;
        if (Tree is not { } tree)
        {
            return;
        }

        semantics.Level = tree.Level;
        if (tree.HasChildren)
        {
            semantics.States |= tree.IsExpanded ? SemanticStates.Expanded : SemanticStates.Collapsed;
            semantics.Actions |= tree.IsExpanded ? SemanticActions.Collapse : SemanticActions.Expand;
        }

        if (tree.IsLoading)
        {
            semantics.States |= SemanticStates.Busy;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request) => request.Action switch
    {
        SemanticActions.Expand when Tree is not null => ((ITree)Grid).Open(this, isOpen: true),
        SemanticActions.Collapse when Tree is not null => ((ITree)Grid).Open(this, isOpen: false),
        _ => base.OnAction(request),
    };
}
