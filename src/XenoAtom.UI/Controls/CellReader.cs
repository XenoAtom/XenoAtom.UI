// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Stands for the active cell of a <see cref="CellGrid"/>, for screen readers, agents and tests: a cell has no visual. It draws nothing. This one is the row, and it has one for the cell in it.
/// </summary>
internal sealed class CellReader : Visual
{
    private readonly CellPane _pane;
    private readonly CellSurface _surface;

    public CellReader(CellPane pane, CellSurface surface)
    {
        (_pane, _surface) = (pane, surface);
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        AddChild(Cell = new ActiveCell(this));
    }

    /// <summary>Gets what stands for the cell.</summary>
    public Visual Cell { get; }

    /// <summary>Gets the active cell when it belongs to this part of the grid.</summary>
    public CellPosition? Active
    {
        get
        {
            _ = _surface.PlacesVersion;
            return _surface.Grid.Selection.Active is { } active && IsIn(_pane.RowPart, active.Row) && IsIn(_pane.ColumnPart, active.Column) ? active : null;

            static bool IsIn(CellPart part, int line)
                => part.Axis is { } axis && line < axis.Count && axis.CountVisibleBefore(line) - part.FirstNumber is >= 0 and var number && number < part.Count;
        }
    }

    /// <summary>Gets where the active cell is in its part.</summary>
    public RectF64 GetPlace()
    {
        if (Active is not { } active)
        {
            return default;
        }

        var range = _pane.Source?.Merges?.Find(active) ?? new CellRange(active);
        var (rows, columns) = (_pane.RowPart, _pane.ColumnPart);
        return new RectF64(columns.GetPlace(range.Column), rows.GetPlace(range.Row), columns.GetPlace(range.ColumnEnd), rows.GetPlace(range.RowEnd));
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context) => context.Arrange(Cell, context.Bounds, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        if (Active is { } active)
        {
            (semantics.Role, semantics.Position) = (Role.Row, new SemanticPosition(active.Row, _surface.Grid.Source.Rows.Count));
        }
    }

    private sealed class ActiveCell : Visual
    {
        private readonly CellReader _reader;

        public ActiveCell(CellReader reader)
        {
            _reader = reader;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
        }

        /// <inheritdoc/>
        protected override SizeHints OnMeasure(MeasureContext context) => default;

        /// <inheritdoc/>
        protected override void OnArrange(ArrangeContext context)
        {
        }

        /// <inheritdoc/>
        protected internal override void Describe(ref Semantics semantics)
        {
            if (_reader.Active is not { } active)
            {
                return;
            }

            var grid = _reader._surface.Grid;
            var source = grid.Source;
            source.Watch();
            (semantics.Role, semantics.Position) = (Role.Cell, new SemanticPosition(active.Column, source.Columns.Count));
            (semantics.Name, semantics.Value) = (grid.GetCellName(active), source.IsLoaded(active) ? source.GetText(active) : null);
            if (semantics.Value is null && !source.IsLoaded(active))
            {
                var hasFailed = grid.LoadError is not null && _reader._surface.Loader.HasFailed(source, active);
                semantics.Value = hasFailed ? UIStrings.Of(this).ItemHasFailed : UIStrings.Of(this).ItemIsLoading;
                semantics.States |= hasFailed ? SemanticStates.None : SemanticStates.Busy;
            }
            else if (source.CanWrite(active))
            {
                semantics.Actions |= SemanticActions.SetValue;
            }

            if (grid.FindActiveOutline(isOpen: true) is var open && grid.FindActiveOutline(isOpen: false) is var closed && (open ?? closed) is not null)
            {
                semantics.States |= closed is null ? SemanticStates.Expanded : SemanticStates.Collapsed;
                semantics.Actions |= (open is null ? SemanticActions.None : SemanticActions.Collapse) | (closed is null ? SemanticActions.None : SemanticActions.Expand);
            }
        }

        /// <inheritdoc/>
        protected internal override bool OnAction(in SemanticRequest request)
            => request.Action switch
            {
                SemanticActions.SetValue => request.Value is { } text && _reader._surface.Grid.WriteActive(text),
                SemanticActions.Expand => _reader._surface.Grid.OpenActive(isOpen: true),
                SemanticActions.Collapse => _reader._surface.Grid.OpenActive(isOpen: false),
                _ => base.OnAction(request),
            };
    }
}
