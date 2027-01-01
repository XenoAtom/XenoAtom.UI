// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The content of the scroll viewer in a <see cref="CellGrid"/>. It is as large as what can be seen and stays where it is. Its parts follow the scroll, each in its own directions, and have cells only
/// near the view.
/// </summary>
internal sealed partial class CellSurface : Visual
{
    // So little is missing between two parts of a text that nobody sees it.
    private const double Joined = 4;

    // The kinds of parts in one direction.
    private const int Kinds = (int)CellPartKind.Outlines + 1;

    private readonly CellPane?[] _panes = new CellPane?[Kinds * Kinds];

    // What lies on the cells, above all parts and below the editor.
    private List<CellPinHost>? _pins;
    private int _paneCount;

    // What the parts show, by CellPane.Slot, and how far its changes are known.
    private readonly (CellSource? Source, long Changes, bool HadMerges)[] _sources = new (CellSource?, long, bool)[CellPane.SlotCount];
    private UpdateRun? _run;

    // Where there are cells near the view, for what lies above them.
    private ((double, double) Rows, (double, double) Columns) _near;

    public CellSurface(CellGrid grid)
    {
        Grid = grid;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    public CellGrid Grid { get; }

    public CellLines Rows { get; } = new();

    public CellLines Columns { get; } = new();
    private CellLoader? _loader;

    /// <summary>Gets a list for the tile that is drawn now.</summary>
    public List<CellRange> Merges { get; } = [];

    /// <summary>Gets whether the columns that are scrolled are at their start and at their end, so that they go on beside the ones that stay.</summary>
    [Bindable]
    internal partial (bool AtStart, bool AtEnd) Joins { get; private set; }

    /// <summary>Gets a number that changes when a part or a tile has another place.</summary>
    [Bindable]
    internal partial int PlacesVersion { get; private set; }

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <summary>Gets what asks for cells that come late. Most grids have no such cells, and then there is none.</summary>
    public CellLoader Loader => _loader ??= new CellLoader(this);

    /// <summary>Gets the parts, some of which can be missing.</summary>
    public ReadOnlySpan<CellPane?> Panes => _panes;

    /// <summary>Finds the cells again before the next frame.</summary>
    public void Invalidate() => _run?.Invalidate();

    /// <summary>Gets a part, or <see langword="null"/> when it has no cells.</summary>
    public CellPane? GetPane(CellPartKind rows, CellPartKind columns) => _panes[((int)rows * Kinds) + (int)columns];

    /// <summary>Makes what has the editor of a cell, above all parts.</summary>
    public CellEditHost AddHost()
    {
        var host = new CellEditHost(this);
        AddChild(host);
        return host;
    }

    /// <summary>Shows the pins that are near the view.</summary>
    public void UpdatePins(BindableList<CellPin> pins)
    {
        var (shown, source) = (_pins ??= [], Grid.Source);
        for (var i = shown.Count - 1; i >= 0; i--)
        {
            // One with the keyboard or the pointer stays while somebody looks at something else.
            var (host, pin) = (shown[i], shown[i].Pin);
            if (!pins.Contains(pin) || !ReferenceEquals(pin.Source, source) || !(CellPinHost.IsNear(this, pin) || host.IsInUse))
            {
                shown.RemoveAt(i);
                RemoveChild(host);
                host.Release();
            }
        }

        var at = 0;
        foreach (var pin in pins)
        {
            if (at < shown.Count && ReferenceEquals(shown[at].Pin, pin))
            {
                at++;
            }
            else if (ReferenceEquals(pin.Source, source) && CellPinHost.IsNear(this, pin))
            {
                // With another order in the list, the same pin can be further behind.
                for (var i = at + 1; i < shown.Count; i++)
                {
                    if (shown[i] is var moved && ReferenceEquals(moved.Pin, pin))
                    {
                        shown.RemoveAt(i);
                        RemoveChild(moved);
                        moved.Release();
                        break;
                    }
                }

                var host = new CellPinHost(this, pin);
                InsertChild(_paneCount + at, host);
                shown.Insert(at++, host);
            }
        }

        foreach (var host in shown)
        {
            host.Update();
        }
    }

    /// <summary>Finds what stands for the active cell.</summary>
    public Visual? FindActiveCell()
    {
        _ = PlacesVersion;
        foreach (var pane in _panes)
        {
            if (pane?.ActiveCell is { } cell)
            {
                return cell;
            }
        }

        return null;
    }

    /// <summary>Takes the cells as they are now, and makes tiles where they can be seen.</summary>
    /// <returns>Whether there is room for cells.</returns>
    public void Update(in CellGridParts parts, CellPanes frozen, bool isOtherSource)
    {
        var window = SystemWindow!;
        var viewer = Grid.ScrollPart;
        var (viewport, zoom, scale) = (viewer.Viewport.Size, Scope!.Sizes.TextScale, window.Scale);
        var source = parts.Cells;
        var isOtherRow = Rows.Sync(source.Rows, parts.ColumnTitles?.Rows, parts.Outlines?.RowsOfColumns, frozen.Rows, frozen.RowsAtEnd, viewport.Height, zoom, scale, out var down);
        var isOtherColumn = Columns.Sync(source.Columns, parts.RowTitles?.Columns, parts.Outlines?.ColumnsOfRows, frozen.Columns, frozen.ColumnsAtEnd, viewport.Width, zoom, scale, out var across);
        viewer.FixedExtent = new SizeF64(Columns.Extent, Rows.Extent);
        var offset = viewer.Offset;
        if (isOtherSource)
        {
            viewer.Scroller?.Renew();
            offset = viewer.Offset;
        }
        else
        {
            // What the user sees stays where it is when something before it comes, goes or has another size. At the very start it moves, so that somebody sees what is new.
            (across, down) = (offset.X > 0 ? Math.Max(across, -offset.X) : 0, offset.Y > 0 ? Math.Max(down, -offset.Y) : 0);
            if (Math.Abs(across) * scale >= .5 || Math.Abs(down) * scale >= .5)
            {
                offset = new PointF64(offset.X + across, offset.Y + down);
                viewer.MoveOrigin(new SizeF64(across, down), offset);
            }
        }

        offset = Grid.TakeTarget(offset, viewport, this);
        var max = new PointF64(Math.Max(0, Columns.Extent - viewport.Width), Math.Max(0, Rows.Extent - viewport.Height));
        var target = new PointF64(Math.Clamp(offset.X, 0, max.X), Math.Clamp(offset.Y, 0, max.Y));
        var seen = viewer.Scroller?.GetOffsetOnWay() ?? target;
        seen = new PointF64(Math.Clamp(seen.X, 0, max.X), Math.Clamp(seen.Y, 0, max.Y));
        if (Math.Abs(seen.X - target.X) * scale >= .5 || Math.Abs(seen.Y - target.Y) * scale >= .5)
        {
            // The user sees other cells in the next frame.
            window.Application!.FrameClock.Follow();
        }

        bool isMissing;
        using (Run.Untracked())
        {
            // What is around the view is made ahead, a part in each frame. So a jump to another place costs only what is seen there.
            var (hasOtherBlocks, ahead) = (false, 1);
            var isElsewhere = Rows.Update(seen.Y, target.Y, isOtherRow, ref ahead, ref hasOtherBlocks);
            isElsewhere |= Columns.Update(seen.X, target.X, isOtherColumn, ref ahead, ref hasOtherBlocks);
            isMissing = ahead < 0;
            Joins = (seen.X < Joined, max.X - seen.X < Joined);
            hasOtherBlocks |= SetSources(parts);
            var near = (Rows.Scrolled.Near, Columns.Scrolled.Near);
            (isElsewhere, _near) = (isElsewhere || near != _near, near);
            if (hasOtherBlocks || isElsewhere || isOtherRow || isOtherColumn)
            {
                UpdatePanes(hasOtherBlocks);
            }

            viewer.MadeRows = Rows.GetMade(seen.Y);
            viewer.MadeColumns = Columns.GetMade(seen.X);
        }

        if (isMissing)
        {
            // This run has to hear of the next frame.
            window.Application!.FrameClock.Follow();
        }

        Invalidate(Rows.FirstMoved, Columns.FirstMoved);
        for (var i = 0; i < _sources.Length; i++)
        {
            InvalidateChanges(i);
        }
    }

    /// <inheritdoc/>
    internal override void StartBuild(Window window)
    {
        _run = new UpdateRun(Grid, this);
        window.Queue.Enqueue(_run);
    }

    /// <inheritdoc/>
    internal override void EndBuild()
    {
        _run?.Dispose();
        _run = null;
        _loader?.Stop();
    }

    /// <inheritdoc/>
    protected override SizeHints OnMeasure(MeasureContext context) => default;

    /// <inheritdoc/>
    protected override void OnArrange(ArrangeContext context)
    {
        (_, _) = (PlacesVersion, Children.Length);
        var width = context.Bounds.Width;
        foreach (var pane in _panes)
        {
            if (pane is not null)
            {
                var (rows, columns) = (pane.RowPart, pane.ColumnPart);
                var (left, right) = IsRightToLeft ? (width - columns.Seen.End, width - columns.Seen.Start) : columns.Seen;
                pane.SeenPart = new RectF64(left, rows.Seen.Start, right, rows.Seen.End);
                context.Arrange(pane, RectF64.FromSize(columns.Place, rows.Place, columns.Length, rows.Length), HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
            }
        }

        foreach (var child in Children[_paneCount..])
        {
            var place = child is CellHost { Part: var (rows, columns) }
                ? RectF64.FromSize(Columns.Parts[(int)columns].Place, Rows.Parts[(int)rows].Place, Columns.Parts[(int)columns].Length, Rows.Parts[(int)rows].Length)
                : context.Bounds;
            context.Arrange(child, place, HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e) => Grid.OnSurfacePressed(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e) => Grid.OnSurfaceMoved(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e) => Grid.OnSurfaceReleased(ref e);

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled() => Grid.OnSurfaceCanceled();

    /// <inheritdoc/>
    internal override CursorShape? FindCursor(Visual hovered, PointF64 position)
    {
        var origin = GetPositionInWindow();
        return Grid.FindCursor(new PointF64(position.X - origin.X, position.Y - origin.Y));
    }

    /// <summary>Draws some cells again whose content is still the same.</summary>
    public void Redraw(CellSource source, CellRange range)
    {
        using var untracked = Run.Untracked();
        range = source.Merges is { Count: > 0 } merges && range != CellRange.All ? merges.Close(range) : range;
        foreach (var pane in _panes)
        {
            foreach (var tile in pane is null || !ReferenceEquals(pane.Source, source) ? [] : pane.Tiles)
            {
                tile.Invalidate(range);
            }
        }
    }

    /// <summary>Gives each part what it shows.</summary>
    /// <returns>Whether one shows something else.</returns>
    private bool SetSources(in CellGridParts parts)
    {
        var isOther = false;
        for (var i = 0; i < _sources.Length; i++)
        {
            var source = i switch
            {
                (int)CellArea.Cells => parts.Cells,
                (int)CellArea.ColumnTitles => parts.ColumnTitles,
                (int)CellArea.RowTitles => parts.RowTitles,
                (int)CellArea.Corner => parts.Corner,
                (int)CellArea.RowOutlines => parts.Outlines?.RowLines,
                (int)CellArea.ColumnOutlines => parts.Outlines?.ColumnLines,
                CellPane.RowNumbersSlot => parts.Outlines?.RowNumbers,
                CellPane.ColumnNumbersSlot => parts.Outlines?.ColumnNumbers,
                _ => parts.Outlines?.Corner,
            };
            if (!ReferenceEquals(source, _sources[i].Source))
            {
                _sources[i] = (source, -1, false);
                isOther = true;
            }
        }

        return isOther;
    }

    private void UpdatePanes(bool hasOtherBlocks)
    {
        foreach (var rows in Rows.Parts)
        {
            foreach (var columns in Columns.Parts)
            {
                ref var pane = ref _panes[((int)rows.Kind * Kinds) + (int)columns.Kind];
                if (pane is null)
                {
                    if (rows.Blocks.Count == 0 || columns.Blocks.Count == 0)
                    {
                        continue;
                    }

                    pane = new CellPane(this, rows, columns);
                    InsertChild(_paneCount++, pane);
                    hasOtherBlocks = true;
                }

                if (_sources[pane.Slot].Source is { } source)
                {
                    pane.SetSource(source);
                }

                if (hasOtherBlocks)
                {
                    pane.UpdateTiles();
                }
            }
        }

        PlacesVersion = Bind.PlacesVersion.Peek() + 1;
    }

    /// <summary>Draws the cells again that have another number now.</summary>
    private void Invalidate(int row, int column)
    {
        if (row == int.MaxValue && column == int.MaxValue)
        {
            return;
        }

        foreach (var pane in _panes)
        {
            foreach (var tile in pane is null ? [] : pane.Tiles)
            {
                tile.InvalidateFrom(pane!.Area == CellArea.RowTitles ? int.MaxValue : row, pane.Area == CellArea.ColumnTitles ? int.MaxValue : column);
            }
        }
    }

    private void InvalidateChanges(int slot)
    {
        ref var known = ref _sources[slot];
        if (known.Source is not { } source)
        {
            return;
        }

        // A place far away can move merged cells that reach into the view, so it is looked at with each change of an axis.
        var hasMerges = source.Merges is { Count: > 0 } || known.HadMerges;
        known.HadMerges = source.Merges is { Count: > 0 };
        if (hasMerges)
        {
            foreach (var pane in _panes)
            {
                foreach (var tile in pane is null || pane.Slot != slot ? [] : pane.Tiles)
                {
                    tile.InvalidateMerged(source);
                }
            }
        }

        var isKnown = source.TryGetChanges(ref known.Changes, out var changes);
        if (isKnown && changes.IsEmpty)
        {
            return;
        }

        Grid.OnCellsChanged(source, isKnown, changes);

        foreach (var pane in _panes)
        {
            if (pane is null || pane.Slot != slot)
            {
                continue;
            }

            foreach (var tile in pane.Tiles)
            {
                if (!isKnown)
                {
                    tile.Invalidate(CellRange.All);
                    continue;
                }

                foreach (var range in changes)
                {
                    // What is in the first of merged cells is drawn in all tiles that they reach.
                    tile.Invalidate(hasMerges && range != CellRange.All && source.Merges is { } merges ? merges.Close(range) : range);
                }
            }
        }
    }

    /// <summary>Finds the cells that are seen, at the start of a frame.</summary>
    private sealed class UpdateRun(CellGrid grid, CellSurface surface) : Run
    {
        public override int Order => Phase.Build.GetOrder(surface.Depth);

        public override string ToString() => $"Cells of {grid}";

        protected override void Execute()
        {
            try
            {
                grid.UpdateView();
            }
            catch (Exception exception) when (FailedParts.TryShow(surface, exception))
            {
            }
        }

        protected override void OnInvalidated(in RunInvalidation invalidation) => surface.SystemWindow?.Queue.Enqueue(this, invalidation);
    }
}

/// <summary>What the parts of a <see cref="CellGrid"/> show.</summary>
internal readonly record struct CellGridParts(CellSource Cells, CellSource? ColumnTitles, CellSource? RowTitles, CellSource? Corner, CellOutlineBars? Outlines = null);
