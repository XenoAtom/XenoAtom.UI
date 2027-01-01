// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;
using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Shows cells that have the number of a row and of a column, as a spreadsheet does. Both directions can have millions of lines, each with its own size. For a table of items, or a tree with columns, use a
/// <see cref="DataGrid{T, TKey}"/>.
/// </summary>
/// <remarks>
/// <para>The grid asks its <see cref="Source"/> only for the cells near the view. It draws them itself, so a cell costs no visual and no memory.</para>
/// <para>It has no face of its own around the cells, so put it on a <see cref="Plate"/>.</para>
/// </remarks>
/// <example>
/// <code>
/// var matrix = new double[1_000_000, 50];
/// var grid = new CellGrid(CellSource.Create(1_000_000, 50, cell => matrix[cell.Row, cell.Column].ToString("0.00")))
/// {
///     Frozen = new CellPanes(Rows: 1),
/// };
/// </code>
/// </example>
public sealed partial class CellGrid : Control, ICellTexts
{
    // How near to the end of a title the hand takes it.
    private const double SeamReach = 4;

    // Nobody loses a row or a column by making it too small. Hiding is another thing.
    private const double SmallestLine = 8;

    // So many lines get the size of their content at once.
    private const int MostFitted = 1000;

    private readonly CellSurface _surface;
    private CellSource? _shown;
    private (CellSource Cells, CellTitles Columns, CellTitles Rows)? _ownTitles;
    private (CellSource Columns, CellSource Rows, CellTitles Corner)? _ownCorner;
    private CellOutlineBars? _outlines;

    // Where the app wants to go. The next frame does it, when all sizes are known.
    private (CellRange Range, Motion Motion)? _target;
    private (CellPosition First, PointF64 Hidden)? _start;

    // The seam that the hand holds: where the hand has taken it, and the size then.
    private (CellAxis Axis, int Line, double Hand, double Size)? _held;
    private double _heldSize;

    /// <summary>Initializes a new instance of the <see cref="CellGrid"/> class.</summary>
    /// <param name="source">The cells.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public CellGrid(CellSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Selection = new CellSelection(this);
        _surface = new CellSurface(this);
        ScrollPart = new ScrollViewer(_surface) { Directions = ScrollDirections.Both, LeavesKeys = true };
        ScrollPart.FixedExtent = default(SizeF64);
        AddChild(ScrollPart);
    }

    /// <summary>Gets or sets the cells. Another source is shown from its first cell, with its own sizes of rows and columns.</summary>
    [Bindable]
    public partial CellSource Source { get; set; }

    /// <summary>Gets or sets whether there are titles above the columns. By default there are.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool ShowsColumnTitles { get; set; } = true;

    /// <summary>Gets or sets whether there are titles before the rows. By default there are.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool ShowsRowTitles { get; set; } = true;

    /// <summary>
    /// Gets or sets the titles above the columns, or <see langword="null"/> for A, B, C. Its columns are the <see cref="CellSource.Columns"/> of the <see cref="Source"/>, and each of its rows is a line of
    /// titles. Cells of several columns can be merged.
    /// </summary>
    [Bindable]
    public partial CellSource? ColumnTitles { get; set; }

    /// <summary>
    /// Gets or sets the titles before the rows, or <see langword="null"/> for 1, 2, 3. Its rows are the <see cref="CellSource.Rows"/> of the <see cref="Source"/>.
    /// </summary>
    [Bindable]
    public partial CellSource? RowTitles { get; set; }

    /// <summary>
    /// Gets or sets the cells above the titles of the rows, or <see langword="null"/> for empty ones. Its rows are those of the <see cref="ColumnTitles"/>, and its columns those of the
    /// <see cref="RowTitles"/>.
    /// </summary>
    [Bindable]
    public partial CellSource? Corner { get; set; }

    /// <summary>Gets or sets how many rows and columns stay while the others are scrolled. When they leave no room for the others, they are scrolled too.</summary>
    [Bindable]
    public partial CellPanes Frozen { get; set; }

    /// <summary>Gets or sets whether there are lines between the cells. By default there are.</summary>
    [Bindable, DefaultValue(true)]
    public partial bool ShowsLines { get; set; } = true;

    /// <summary>Gets whether cells in view or near it are on their way from <see cref="CellSource.LoadAsync"/>.</summary>
    [Bindable]
    public partial bool IsLoading { get; internal set; }

    /// <summary>Gets why cells in view or near it could not be loaded, or <see langword="null"/>.</summary>
    /// <remarks>Each of these cells has a sign. A press on one of them, Enter, and <see cref="CellSource.Invalidate(CellRange)"/> ask again.</remarks>
    [Bindable]
    public partial Exception? LoadError { get; internal set; }

    /// <summary>Gets the scroll viewer with the cells. A renderer gives it its place.</summary>
    public ScrollViewer ScrollPart { get; }

    /// <summary>Gets the cells in view, one range for each part: with a frozen first row and a view far below, these are two. Merged cells can begin outside of them.</summary>
    /// <remarks>It tells what is there after the last frame, and nobody hears of a change. So a source can load what comes next.</remarks>
    public IReadOnlyList<CellRange> VisibleRanges
    {
        get
        {
            VerifyAccess();
            var ranges = new List<CellRange>();
            var offset = ScrollPart.Bind.Offset.Peek();
            foreach (var rows in _surface.Rows.Parts)
            {
                foreach (var columns in _surface.Columns.Parts)
                {
                    if (rows.HasCells && columns.HasCells && GetSeen(rows, offset.Y) is var (firstRow, lastRow) && GetSeen(columns, offset.X) is var (first, last))
                    {
                        ranges.Add(CellRange.FromEnds(firstRow, first, lastRow + 1, last + 1));
                    }
                }
            }

            return ranges;
        }
    }

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    /// <summary>Gets what is at a place.</summary>
    /// <param name="point">The place in the grid.</param>
    /// <returns>The cell, the title, or nothing.</returns>
    /// <remarks>It tells what is there after the last frame.</remarks>
    public CellHit HitTest(PointF64 point)
    {
        VerifyAccess();
        var viewer = ScrollPart;
        var (bounds, view) = (viewer.Bounds, viewer.Bind.Viewport.Peek());
        return HitTestSurface(new PointF64(point.X - bounds.Left - view.Left, point.Y - bounds.Top - view.Top));
    }

    /// <summary>Gets where some cells are.</summary>
    /// <param name="range">The cells.</param>
    /// <returns>The place in the grid, also of what is beyond its edge, or <see langword="null"/> when nothing of it can be seen.</returns>
    /// <remarks>It tells what is there after the last frame. What is in several parts has the place that goes around all.</remarks>
    public RectF64? GetBounds(CellRange range)
    {
        VerifyAccess();
        var (rows, columns) = (_surface.Rows, _surface.Columns);
        var offset = GetSeenOffset();
        if (rows.Axis is null || range.IsEmpty || GetPlace(rows, range.Row, range.RowEnd, offset.Y) is not var (top, bottom) || GetPlace(columns, range.Column, range.ColumnEnd, offset.X) is not var (start, end))
        {
            return null;
        }

        var (bounds, view) = (ScrollPart.Bounds, ScrollPart.Bind.Viewport.Peek());
        (start, end) = Bind.IsRightToLeft.Peek() ? (view.Width - end, view.Width - start) : (start, end);
        return new RectF64(bounds.Left + view.Left + start, bounds.Top + view.Top + top, bounds.Left + view.Left + end, bounds.Top + view.Top + bottom);
    }

    /// <summary>Scrolls as little as necessary to show some cells. What is larger than the view is shown from its start, unless it fills the view already.</summary>
    /// <param name="range">The cells.</param>
    public void ScrollTo(CellRange range) => ScrollTo(range, Motion.None);

    /// <summary>Scrolls as little as necessary to show some cells. What is larger than the view is shown from its start, unless it fills the view already.</summary>
    /// <param name="range">The cells.</param>
    /// <param name="motion">How long it takes.</param>
    public void ScrollTo(CellRange range, Motion motion)
    {
        VerifyAccess();
        _target = (range, motion);
        FieldHelper.Clear(ref _start);
        _surface.Invalidate();
    }

    /// <summary>Gets where the user is, to bring it back later with <see cref="SetView"/>.</summary>
    /// <returns>What is selected, and how far the cells are scrolled after the last frame.</returns>
    /// <example>
    /// <code>
    /// var (before, place) = (grid.Source, grid.GetView());
    /// grid.Source = CellSource.Create(10, 10, cell => $"{cell.Row}, {cell.Column}");
    ///
    /// // Later, when the user comes back:
    /// grid.Source = before;
    /// grid.SetView(place);
    /// </code>
    /// </example>
    public CellViewState GetView()
    {
        VerifyAccess();
        using var untracked = Run.Untracked();
        var (first, hidden) = (default(CellPosition), default(PointF64));
        if (_start is { } start)
        {
            (first, hidden) = start;
        }
        else if (ReferenceEquals(_surface.Rows.Axis, Source.Rows) && ReferenceEquals(_surface.Columns.Axis, Source.Columns))
        {
            var offset = ScrollPart.Offset;
            var ((row, above), (column, before)) = (GetStart(_surface.Rows, offset.Y), GetStart(_surface.Columns, offset.X));
            (first, hidden) = (new CellPosition(row, column), new PointF64(before, above));
        }

        return new CellViewState(first, [.. Selection.Ranges], Selection.Active) { Hidden = hidden };

        static (int Line, double Hidden) GetStart(CellLines lines, double offset)
        {
            var part = lines.Scrolled;
            var line = part.Count == 0 ? -1 : part.Find(offset);
            return line < 0 ? default : (line, Math.Max(0, offset - part.GetPlace(line)));
        }
    }

    /// <summary>Brings back what <see cref="GetView"/> has given: it selects the same cells, and scrolls to the same place.</summary>
    /// <param name="view">Where the user was.</param>
    /// <exception cref="ArgumentNullException"><paramref name="view"/> is <see langword="null"/>.</exception>
    public void SetView(CellViewState view)
    {
        ArgumentNullException.ThrowIfNull(view);
        VerifyAccess();
        Selection.Restore(view.Ranges, view.Active);
        FieldHelper.Clear(ref _target);
        _start = (view.First, view.Hidden);
        _surface.Invalidate();
    }

    /// <summary>Gives rows or columns the size of their content, as a double click on the end of a title does.</summary>
    /// <param name="axis">The <see cref="CellSource.Rows"/> or the <see cref="CellSource.Columns"/> of the <see cref="Source"/>.</param>
    /// <param name="first">The first one.</param>
    /// <param name="count">The number of them. Only 1,000 are measured.</param>
    /// <remarks>
    /// Only the cells of the rows or columns near the view are asked, and the title: in a large sheet nobody waits for all. The source hears of each new size with <see cref="CellSource.ResizeLines"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="axis"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="axis"/> is no axis of the <see cref="Source"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There are no such rows or columns.</exception>
    public void Fit(CellAxis axis, int first, int count)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(axis);
        ArgumentOutOfRangeException.ThrowIfNegative(first);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var source = Bind.Source.Peek();
        var isColumn = ReferenceEquals(axis, source.Columns);
        if (!isColumn && !ReferenceEquals(axis, source.Rows))
        {
            throw new ArgumentException("It has to be the rows or the columns of the source.", nameof(axis));
        }

        using var untracked = Run.Untracked();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, axis.Count - first);
        var (own, across) = isColumn ? (_surface.Columns, _surface.Rows) : (_surface.Rows, _surface.Columns);
        if (!ReferenceEquals(own.Axis, axis) || FindTile() is not { } tile)
        {
            // Nobody has seen it yet, so there is nothing that it could fit.
            return;
        }

        var parts = GetParts(source);
        var merges = source.Merges;
        for (var line = first; line < first + Math.Min(count, MostFitted); line++)
        {
            if (axis.IsHidden(line))
            {
                continue;
            }

            var needed = 0d;
            foreach (var part in across.Parts)
            {
                var asked = part.HasCells ? source : part.Kind == CellPartKind.Outlines ? null : isColumn ? parts.ColumnTitles : parts.RowTitles;
                foreach (var block in asked is null ? [] : part.Blocks)
                {
                    for (var i = 0; i < block.Count; i++)
                    {
                        var other = block.GetLine(i);
                        var cell = isColumn ? new CellPosition(other, line) : new CellPosition(line, other);
                        var isMerged = (ReferenceEquals(asked, source) ? merges : asked!.Merges)?.Find(cell) is not null;
                        if (!isMerged && asked!.IsLoaded(cell))
                        {
                            var size = tile.Measure(asked!, cell, isColumn ? double.PositiveInfinity : block.GetEdge(i + 1) - block.GetEdge(i));
                            needed = Math.Max(needed, isColumn ? size.Width : size.Height);
                        }
                    }
                }
            }

            if (needed > 0 && Math.Ceiling(own.GetUnits(needed)) is var fitted && fitted != axis.GetSize(line))
            {
                source.ResizeLines(axis, line, 1, fitted);
            }
        }
    }

    /// <summary>For a renderer: measures the cells.</summary>
    /// <param name="context">The context of <see cref="ControlRenderer{TControl}.Measure"/>.</param>
    /// <param name="natural">How large the grid is when nothing else gives it a size. With fewer cells it is smaller.</param>
    /// <returns>The size. It can shrink to nothing.</returns>
    public SizeHints MeasureCells(MeasureContext context, SizeF64 natural)
    {
        var hints = context.Measure(ScrollPart, context.Constraints);
        return hints with { Natural = new SizeF64(Math.Min(hints.Natural.Width, natural.Width), Math.Min(hints.Natural.Height, natural.Height)) };
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetCellGrid(this);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.Grid;
        semantics.ItemCount = Source.Rows.Count;
        semantics.ActiveItem = _surface.FindActiveCell();
        if (AcceptsTab && CanEditActive())
        {
            semantics.Help = semantics.Help is { Length: > 0 } help ? $"{help}. {UIStrings.Of(this).LeaveCellsWithTab}" : UIStrings.Of(this).LeaveCellsWithTab;
        }

        if (semantics.ItemCount > 0)
        {
            semantics.Actions |= SemanticActions.GoToItem;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.GoToItem)
        {
            return base.OnAction(request);
        }

        using var untracked = Run.Untracked();
        var (rows, columns) = (Source.Rows, Source.Columns);
        var place = request.Value.AsSpan();
        var comma = place.IndexOf(',');
        if (columns.VisibleCount == 0 || !int.TryParse(comma < 0 ? place : place[..comma], NumberStyles.None, CultureInfo.InvariantCulture, out var row) || row >= rows.Count || rows.IsHidden(row))
        {
            return false;
        }

        var column = Selection.Active?.Column ?? columns.GetVisible(0);
        if (comma >= 0 && (!int.TryParse(place[(comma + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out column) || column >= columns.Count || columns.IsHidden(column)))
        {
            return false;
        }

        var cell = new CellPosition(row, column);
        Selection.Replace(new CellRange(cell), cell);
        Reveal(cell);
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is CellGrid grid)
        {
            // This one has got the keyboard before, and wanted to go to its first cell then.
            FieldHelper.Clear(ref _target);
            FieldHelper.Clear(ref _start);
            Selection.CopyFrom(grid.Selection);
            GoOnWith(grid);
        }
    }

    /// <summary>Gets the name of a cell from its titles, such as B7.</summary>
    internal string GetCellName(CellPosition cell)
    {
        var (row, column) = (GetRowTitle(cell.Row), GetColumnTitle(cell.Column));
        return ColumnTitles is null && RowTitles is null ? $"{column}{row}" : $"{row}, {column}";
    }

    (int Rows, int Columns) ICellTexts.CountCells() => (Source.Rows.Count, Source.Columns.Count);

    string ICellTexts.GetRowTitle(int row) => GetRowTitle(row);

    string ICellTexts.GetColumnTitle(int column) => GetColumnTitle(column);

    string? ICellTexts.GetCellText(int row, int column)
    {
        var cell = new CellPosition(row, column);

        // Only the first of merged cells has a content.
        return Source.Merges?.Find(cell) is { } merged && merged.Start != cell ? "" : Source.IsLoaded(cell) ? Source.GetText(cell) ?? "" : null;
    }

    /// <summary>Gets the title of a row in the line next to its cells.</summary>
    private string GetRowTitle(int row)
    {
        var parts = GetParts(Source);
        var titles = RowTitles is null ? _ownTitles!.Value.Rows : parts.RowTitles ?? _ownTitles!.Value.Rows;
        return GetTitle(titles, new CellPosition(row, titles.Columns.Count - 1));
    }

    private string GetColumnTitle(int column)
    {
        var parts = GetParts(Source);
        var titles = ColumnTitles is null ? _ownTitles!.Value.Columns : parts.ColumnTitles ?? _ownTitles!.Value.Columns;
        return GetTitle(titles, new CellPosition(titles.Rows.Count - 1, column));
    }

    private static string GetTitle(CellSource titles, CellPosition cell)
    {
        titles.Watch();
        return cell is { Row: >= 0, Column: >= 0 } && (titles.Merges?.Find(cell)?.Start ?? cell) is var first && titles.IsLoaded(first) ? titles.GetText(first) ?? "" : "";
    }

    /// <summary>Takes the source and the sizes as they are now. It runs before the layout of a frame.</summary>
    internal void UpdateView()
    {
        var source = Source ?? throw new InvalidOperationException($"{nameof(Source)} is null. A grid always needs cells.");
        var parts = GetParts(source);
        parts = parts with { Outlines = GetOutlines(parts) };
        var isOther = _shown is not null && !ReferenceEquals(_shown, source);
        if (isOther)
        {
            Release();
        }

        _shown = source;
        if (SelectionMode is var mode && mode != _shownMode)
        {
            _shownMode = mode;
            Selection.Reshape();
        }

        _surface.Update(parts, Frozen, isOther);
        if (ShownPins is { } pins)
        {
            _surface.UpdatePins(pins);
        }

        _host?.Update();
    }

    /// <summary>Gets where the cells go when the app wants to see some of them.</summary>
    internal PointF64 TakeTarget(PointF64 offset, SizeF64 viewport, CellSurface surface)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0)
        {
            return offset;
        }

        if (_start is var (first, hidden))
        {
            FieldHelper.Clear(ref _start);
            var place = new PointF64(GetPlace(surface.Columns, first.Column) + hidden.X, GetPlace(surface.Rows, first.Row) + hidden.Y);
            ScrollPart.ScrollTo(place, Motion.None);
            return place;
        }

        if (_target is not var (range, motion))
        {
            return offset;
        }

        FieldHelper.Clear(ref _target);
        var next = new PointF64(GetOffset(surface.Columns, range.Column, range.ColumnEnd, offset.X), GetOffset(surface.Rows, range.Row, range.RowEnd, offset.Y));
        if (next != offset)
        {
            ScrollPart.ScrollTo(next, motion);
        }

        return next;

        static double GetPlace(CellLines lines, int line) => lines.Scrolled.Count == 0 ? 0 : lines.Scrolled.GetPlace(Math.Clamp(line, 0, lines.Axis!.Count - 1));

        static double GetOffset(CellLines lines, int first, int end, double offset)
        {
            var (part, axis) = (lines.Scrolled, lines.Axis!);
            var last = part.Count == 0 ? 0 : axis.GetVisible(part.FirstNumber + part.Count - 1) + 1;
            (first, end) = (Math.Max(first, part.Count == 0 ? 0 : axis.GetVisible(part.FirstNumber)), Math.Min(end, last));
            if (first >= end)
            {
                // All of it stays where it is, or there is no such cell.
                return offset;
            }

            var (start, stop, view) = (part.GetPlace(first), part.GetPlace(end), lines.ScrolledView);
            return start <= offset && stop >= offset + view ? offset : start < offset || stop - start > view ? start : stop > offset + view ? stop - view : offset;
        }
    }

    /// <summary>Gets the picture of the pointer at a place of the surface.</summary>
    internal CursorShape? FindCursor(PointF64 position)
    {
        var axis = _held?.Axis ?? HitTestSurface(position).SeamAxis;
        if (axis is null)
        {
            return (_pressed is not null ? _hand : FindHand(position)) switch
            {
                CellHand.Fills => CursorShape.Crosshair,
                CellHand.Moves or CellHand.MovesLines => CursorShape.Move,
                _ => null,
            };
        }

        return ReferenceEquals(axis, _surface.Columns.Axis) ? CursorShape.ResizeHorizontal : CursorShape.ResizeVertical;
    }

    internal void OnSurfacePressed(ref PointerEvent e)
    {
        var hit = HitTestSurface(e.GetPosition(_surface));
        if (hit.Area is CellArea.RowOutlines or CellArea.ColumnOutlines)
        {
            PressOutlines(hit, ref e);
            return;
        }

        if (e.Button != PointerButton.Left || hit is not { SeamAxis: { } axis, SeamLine: var line })
        {
            SelectByPress(ref e);
            return;
        }

        e.IsHandled = true;
        if (e.ClickCount == 2)
        {
            Release();
            Fit(axis, line, 1);
            return;
        }

        var (lines, isColumn) = GetLines(axis);
        var size = lines.GetEdge(axis, line + 1) - lines.GetEdge(axis, line);
        (_held, _heldSize) = ((axis, line, isColumn ? e.PositionInWindow.X : e.PositionInWindow.Y, size), size);
    }

    internal void OnSurfaceMoved(ref PointerEvent e)
    {
        if (_held is not var (axis, line, hand, size))
        {
            SelectByMove(ref e);
            return;
        }

        e.IsHandled = true;
        var (lines, isColumn) = GetLines(axis);
        var way = (isColumn ? e.PositionInWindow.X : e.PositionInWindow.Y) - hand;
        size = Math.Max(SmallestLine, size + (isColumn && IsRightToLeft ? -way : way));
        if (size != _heldSize)
        {
            _heldSize = size;
            lines.Hold((line, lines.GetUnits(size)));
            _surface.Invalidate();
        }
    }

    internal void OnSurfaceReleased(ref PointerEvent e)
    {
        if (_held is not var (axis, line, _, size) || e.Button != PointerButton.Left)
        {
            SelectByRelease(ref e);
            return;
        }

        e.IsHandled = true;
        var (lines, next) = (GetLines(axis).Lines, _heldSize);
        Release();
        if (next != size)
        {
            Bind.Source.Peek().ResizeLines(axis, line, 1, Math.Round(lines.GetUnits(next), 2));
        }
    }

    internal void OnSurfaceCanceled()
    {
        Release();
        EndPress();
    }

    /// <summary>Lets go of a seam. The line has the size of its axis again.</summary>
    private void Release()
    {
        if (_held is { } held)
        {
            _held = null;
            GetLines(held.Axis).Lines.Hold(null);
            _surface.Invalidate();
        }
    }

    private (CellLines Lines, bool IsColumn) GetLines(CellAxis axis) => ReferenceEquals(axis, _surface.Columns.Axis) ? (_surface.Columns, true) : (_surface.Rows, false);

    private CellTile? FindTile()
    {
        foreach (var child in _surface.Children)
        {
            if (child is CellPane { Tiles: [var tile, ..] })
            {
                return tile;
            }
        }

        return null;
    }

    /// <summary>Gets how far the cells are scrolled as the user sees them. While they glide, this is another place than the end of the way.</summary>
    private PointF64 GetSeenOffset()
    {
        var (seen, max) = (ScrollPart.Scroller?.GetOffsetOnWay() ?? ScrollPart.Bind.Offset.Peek(), ScrollPart.PeekMaxOffset());
        return new PointF64(Math.Clamp(seen.X, 0, Math.Max(0, max.X)), Math.Clamp(seen.Y, 0, Math.Max(0, max.Y)));
    }

    private CellHit HitTestSurface(PointF64 point)
    {
        var (rows, columns) = (_surface.Rows, _surface.Columns);
        var (offset, view) = (GetSeenOffset(), ScrollPart.Bind.Viewport.Peek());
        var x = Bind.IsRightToLeft.Peek() ? view.Width - point.X : point.X;
        if (rows.Axis is null || rows.HitTest(point.Y, offset.Y) is not var (rowPart, row, down) || columns.HitTest(x, offset.X) is not var (columnPart, column, across))
        {
            return default;
        }

        var area = CellPane.GetArea(rowPart.Kind, columnPart.Kind);
        if (area is CellArea.None or CellArea.RowOutlines or CellArea.ColumnOutlines)
        {
            return area == CellArea.None ? default : new CellHit(area, new CellPosition(rowPart.Kind == CellPartKind.Titles ? -1 : row, columnPart.Kind == CellPartKind.Titles ? -1 : column));
        }

        var cell = new CellPosition(row, column);
        cell = _surface.GetPane(rowPart.Kind, columnPart.Kind)?.Source?.Merges?.Find(cell)?.Start ?? cell;
        var seam = area switch
        {
            CellArea.ColumnTitles => FindSeam(columnPart, column, across),
            CellArea.RowTitles => FindSeam(rowPart, row, down),
            _ => -1,
        };
        return new CellHit(area, cell)
        {
            SeamAxis = seam < 0 ? null : area == CellArea.ColumnTitles ? columnPart.Axis : rowPart.Axis,
            SeamLine = Math.Max(0, seam),
        };
    }

    /// <summary>Gets the line that ends near a place, or -1.</summary>
    private static int FindSeam(CellPart part, int line, double place)
    {
        var (start, end) = (part.GetPlace(line), part.GetPlace(line + 1));
        var reach = Math.Min(SeamReach, (end - start) / 3);
        return end - place <= reach ? line : place - start < reach ? part.Axis.GetVisible(part.Axis.CountVisibleBefore(line) - 1) : -1;
    }

    /// <summary>Gets the first and the last line of a part that can be seen.</summary>
    private static (int First, int Last)? GetSeen(CellPart part, double offset)
    {
        var length = Math.Min(part.Seen.End - part.Seen.Start, part.Length);
        if (part.Count == 0 || length <= 0)
        {
            return null;
        }

        var start = part.Kind == CellPartKind.Scrolled ? Math.Clamp(offset, 0, part.Length - length) : 0;
        return (part.Find(start), part.Find(start + length - .01));
    }

    private static (double Start, double End)? GetPlace(CellLines lines, int first, int end, double offset)
    {
        (double Start, double End)? found = null;
        foreach (var part in lines.Parts)
        {
            if (!part.HasCells || part.Count == 0)
            {
                continue;
            }

            var axis = part.Axis;
            var (partFirst, partLast) = (axis.GetVisible(part.FirstNumber), axis.GetVisible(part.FirstNumber + part.Count - 1));
            var (from, to) = (Math.Max(first, partFirst), Math.Min(end, partLast + 1));
            if (from >= to)
            {
                continue;
            }

            var origin = part.Place - (part.Kind == CellPartKind.Scrolled ? offset : 0);
            var (start, stop) = (origin + part.GetPlace(from), origin + part.GetPlace(to));
            if (stop > part.Seen.Start && start < part.Seen.End && stop > start)
            {
                found = found is var (a, b) ? (Math.Min(a, start), Math.Max(b, stop)) : (start, stop);
            }
        }

        return found;
    }

    /// <summary>Gets what each part shows: the titles of the app, or those that the grid has by itself.</summary>
    private CellGridParts GetParts(CellSource source)
    {
        var (columnTitles, rowTitles) = (ShowsColumnTitles ? ColumnTitles : null, ShowsRowTitles ? RowTitles : null);
        if (columnTitles is not null && !ReferenceEquals(columnTitles.Columns, source.Columns))
        {
            throw new InvalidOperationException($"The {nameof(CellSource.Columns)} of the {nameof(ColumnTitles)} have to be those of the {nameof(Source)}, so that both have the same sizes.");
        }

        if (rowTitles is not null && !ReferenceEquals(rowTitles.Rows, source.Rows))
        {
            throw new InvalidOperationException($"The {nameof(CellSource.Rows)} of the {nameof(RowTitles)} have to be those of the {nameof(Source)}, so that both have the same sizes.");
        }

        if (_ownTitles is not { } own || !ReferenceEquals(own.Cells, source))
        {
            _ownTitles = own = (source, CellTitles.ForColumns(source.Columns), CellTitles.ForRows(source.Rows));
        }

        own.Rows.MakeRoom();
        columnTitles ??= ShowsColumnTitles ? own.Columns : null;
        rowTitles ??= ShowsRowTitles ? own.Rows : null;
        if (columnTitles is null || rowTitles is null)
        {
            return new(source, columnTitles, rowTitles, null);
        }

        if (Corner is { } corner)
        {
            return ReferenceEquals(corner.Rows, columnTitles.Rows) && ReferenceEquals(corner.Columns, rowTitles.Columns)
                ? new(source, columnTitles, rowTitles, corner)
                : throw new InvalidOperationException($"The {nameof(Corner)} needs the {nameof(CellSource.Rows)} of the {nameof(ColumnTitles)} and the {nameof(CellSource.Columns)} of the {nameof(RowTitles)}.");
        }

        if (_ownCorner is not var (columns, rows, empty) || !ReferenceEquals(columns, columnTitles) || !ReferenceEquals(rows, rowTitles))
        {
            _ownCorner = (columnTitles, rowTitles, empty = CellTitles.ForCorner(columnTitles.Rows, rowTitles.Columns));
        }

        return new(source, columnTitles, rowTitles, empty);
    }
}
