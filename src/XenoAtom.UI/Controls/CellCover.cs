// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Shows above the cells of a part which ones are selected. So a change of the selection draws no cell again.</summary>
internal sealed class CellCover(CellPane pane, CellSurface surface) : CellStrip
{
    // So far beyond the edge nobody sees the frame of a range.
    private const double Beyond = 8;

    private static readonly RectF64 s_empty = default;

    /// <inheritdoc/>
    public override CellArea Area => pane.Area;

    /// <inheritdoc/>
    public override bool HasKeyboard => surface.Grid.IsFocused || surface.Grid.IsEditing;

    /// <summary>Gets the place in the part where there are cells.</summary>
    public RectF64 GetPlace()
    {
        var (rows, columns) = (pane.RowPart.Near, pane.ColumnPart.Near);
        return new RectF64(columns.Start, rows.Start, columns.End, rows.End);
    }

    /// <inheritdoc/>
    internal override SizeHints MeasureCells(MeasureContext context) => default;

    /// <inheritdoc/>
    internal override void ArrangeCells(ArrangeContext context)
    {
    }

    /// <inheritdoc/>
    internal override void DrawCells(DrawContext context, CellRenderer renderer)
    {
        (_, _) = (surface.PlacesVersion, pane.LookVersion);
        var selection = surface.Grid.Selection;
        var ranges = selection.Span;
        var place = GetPlace();
        if (place.Width <= 0 || place.Height <= 0)
        {
            return;
        }

        using var clipping = context.Clipping(RectF64.FromSize(0, 0, place.Width, place.Height));
        if (Area == CellArea.Cells)
        {
            DrawMarks(context, renderer, place);
        }

        if (ranges.IsEmpty)
        {
            return;
        }

        if (surface.Grid.HandLine is var (isRow, line) && Area != (isRow ? CellArea.ColumnTitles : CellArea.RowTitles))
        {
            DrawDropLine(context, renderer, place, isRow, line);
        }

        switch (Area)
        {
            case CellArea.Cells:
                DrawRanges(context, renderer, place, ranges, selection.Active!.Value);
                DrawHand(context, renderer, place);
                break;
            case CellArea.ColumnTitles:
                DrawTitles(context, renderer, place, ranges, pane.ColumnPart, isColumns: true);
                break;
            case CellArea.RowTitles:
                DrawTitles(context, renderer, place, ranges, pane.RowPart, isColumns: false);
                break;
        }
    }

    /// <inheritdoc/>
    internal override RectF64 Take(double width, double height, double gap) => s_empty;

    /// <inheritdoc/>
    internal override RectF64 CellPlace => s_empty;

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, in CellTextStyle style)
    {
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, in CellTextStyle style)
    {
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, TextKind kind, string? unit)
    {
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, string? unit, ThemeColor color)
    {
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, TextKind kind, ReadOnlySpan<char> detail)
    {
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, ThemeColor color, ReadOnlySpan<char> detail)
    {
    }

    /// <summary>Draws the marks of the app, and what was cut.</summary>
    private void DrawMarks(DrawContext context, CellRenderer renderer, RectF64 place)
    {
        if (surface.Grid.ShownMarks is { } marks)
        {
            foreach (var mark in marks)
            {
                Draw(context, mark);
            }
        }

        if (surface.Grid.CutMark is { } cut)
        {
            Draw(context, cut);
        }

        void Draw(DrawContext context, CellMark mark)
        {
            if (ReferenceEquals(mark.Source, pane.Source) && mark.Range is { IsEmpty: false } range && FindFrame(place, range) is { } frame)
            {
                renderer.DrawMark(this, context, frame, mark.Color, mark.IsDashed, mark.HasGround);
            }
        }
    }

    /// <summary>Draws the handle that fills, and where the hand would leave what it holds.</summary>
    private void DrawHand(DrawContext context, CellRenderer renderer, RectF64 place)
    {
        var grid = surface.Grid;
        if (grid.HandleRange is { IsEmpty: false } range && FindFrame(place, range) is { } frame)
        {
            renderer.DrawFillHandle(this, context, new PointF64(IsRightToLeft ? frame.Left : frame.Right, frame.Bottom));
        }

        if (grid.HandTarget is { } target && FindFrame(place, target) is { } there)
        {
            renderer.DrawMark(this, context, there, ThemeColor.Accent, isDashed: true, hasGround: false);
        }
    }

    /// <summary>Draws where the hand would leave the rows or columns that it holds.</summary>
    private void DrawDropLine(DrawContext context, CellRenderer renderer, RectF64 place, bool isRow, int line)
    {
        const double Half = 1;
        var (part, start, length) = isRow ? (pane.RowPart, place.Top, place.Height) : (pane.ColumnPart, place.Left, place.Width);
        var edge = part.GetPlace(line) - start;
        if (edge >= -Half && edge <= length + Half)
        {
            edge = Math.Clamp(edge, Half, Math.Max(Half, length - Half));
            renderer.DrawDropLine(this, context, Mirror(isRow ? new RectF64(0, edge - Half, place.Width, edge + Half) : new RectF64(edge - Half, 0, edge + Half, place.Height), place.Width));
        }
    }

    /// <summary>Gets the place of a frame around some cells. It is on the lines around them, and those before the first cell belong to the cells before it.</summary>
    private RectF64? FindFrame(RectF64 place, CellRange range)
        => Find(place, range.Row, range.Column, range.RowEnd, range.ColumnEnd) is { } found
            ? Mirror(new RectF64(found.Left > 0 ? found.Left - 1 : found.Left, found.Top > 0 ? found.Top - 1 : found.Top, found.Right, found.Bottom), place.Width)
            : null;

    private void DrawRanges(DrawContext context, CellRenderer renderer, RectF64 place, ReadOnlySpan<CellRange> ranges, CellPosition active)
    {
        var activeRange = pane.Source?.Merges?.Find(active) ?? new CellRange(active);
        foreach (var range in ranges)
        {
            if (!range.Contains(active))
            {
                Draw(context, range.Row, range.Column, range.RowEnd, range.ColumnEnd);
                continue;
            }

            // The active cell looks as if it was not selected, so everybody sees where the keys are: what is above it, before it, after it and below it.
            var cell = activeRange;
            Draw(context, range.Row, range.Column, cell.Row, range.ColumnEnd);
            Draw(context, cell.Row, range.Column, cell.RowEnd, cell.Column);
            Draw(context, cell.Row, cell.ColumnEnd, cell.RowEnd, range.ColumnEnd);
            Draw(context, cell.RowEnd, range.Column, range.RowEnd, range.ColumnEnd);
        }

        foreach (var range in ranges)
        {
            if (FindFrame(place, range) is { } frame)
            {
                renderer.DrawSelectionFrame(this, context, frame, range.Contains(active));
            }
        }

        void Draw(DrawContext context, int row, int column, int rowEnd, int columnEnd)
        {
            if (row < rowEnd && column < columnEnd && Find(place, row, column, rowEnd, columnEnd) is { } found)
            {
                renderer.DrawSelection(this, context, Mirror(found, place.Width));
            }
        }
    }

    /// <summary>Gets the place of a range, or <see langword="null"/> when nothing of it is here. What is beyond the edges of this part ends a bit after them.</summary>
    private RectF64? Find(RectF64 place, int row, int column, int rowEnd, int columnEnd)
    {
        var (top, bottom) = Find(pane.RowPart, row, rowEnd, place.Top, place.Height);
        var (left, right) = Find(pane.ColumnPart, column, columnEnd, place.Left, place.Width);
        return bottom > Math.Max(0, top) && top < place.Height && right > Math.Max(0, left) && left < place.Width && bottom > top && right > left ? new RectF64(left, top, right, bottom) : null;

        static (double Start, double End) Find(CellPart part, int first, int end, double start, double length)
        {
            var count = part.Axis.Count;
            return (Math.Max(-Beyond, part.GetPlace(Math.Min(first, count)) - start), Math.Min(length + Beyond, part.GetPlace(Math.Min(end, count)) - start));
        }
    }

    private void DrawTitles(DrawContext context, CellRenderer renderer, RectF64 place, ReadOnlySpan<CellRange> ranges, CellPart part, bool isColumns)
    {
        // Only the line of titles beside the cells belongs to one row or column. Those before it are for groups.
        var across = isColumns ? pane.RowPart : pane.ColumnPart;
        var line = across.Axis.Count - 1;
        var (from, to) = (across.GetPlace(line) - (isColumns ? place.Top : place.Left), across.GetPlace(line + 1) - (isColumns ? place.Top : place.Left));
        var start = isColumns ? place.Left : place.Top;
        var (begin, last) = (0d, Selected.No);
        foreach (var number in new VisibleLines(part, start, isColumns ? place.Right : place.Bottom))
        {
            var selected = GetSelected(ranges, number, isColumns);
            if (selected != last)
            {
                var edge = part.GetPlace(number) - start;
                Draw(context, edge);
                (begin, last) = (edge, selected);
            }
        }

        Draw(context, isColumns ? place.Width : place.Height);

        void Draw(DrawContext context, double end)
        {
            if (last != Selected.No && end > begin)
            {
                var title = isColumns ? new RectF64(begin, from, end, to) : new RectF64(from, begin, to, end);
                renderer.DrawSelectedTitle(this, context, Mirror(title, place.Width), last == Selected.Whole);
            }
        }
    }

    private static Selected GetSelected(ReadOnlySpan<CellRange> ranges, int line, bool isColumns)
    {
        var selected = Selected.No;
        foreach (var range in ranges)
        {
            if (isColumns ? line >= range.Column && line < range.ColumnEnd : line >= range.Row && line < range.RowEnd)
            {
                if (isColumns ? range.IsWholeColumns : range.IsWholeRows)
                {
                    return Selected.Whole;
                }

                selected = Selected.Partly;
            }
        }

        return selected;
    }

    private RectF64 Mirror(RectF64 rect, double width) => IsRightToLeft ? new RectF64(width - rect.Right, rect.Top, width - rect.Left, rect.Bottom) : rect;

    private enum Selected
    {
        No,
        Partly,
        Whole,
    }

    /// <summary>The lines of a part between two places.</summary>
    private struct VisibleLines(CellPart part, double start, double end)
    {
        private readonly int _last = part.Axis.CountVisibleBefore(part.Find(Math.Max(start, end - .01)));
        private int _number = part.Axis.CountVisibleBefore(Math.Max(0, part.Find(start))) - 1;

        public readonly int Current => part.Axis.GetVisible(_number);

        public readonly VisibleLines GetEnumerator() => this;

        public bool MoveNext() => ++_number <= _last;
    }
}
