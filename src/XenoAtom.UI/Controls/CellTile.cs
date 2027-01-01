// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Some rows by some columns of a <see cref="CellGrid"/> in one picture. When they are scrolled away, it shows others.</summary>
internal sealed partial class CellTile(CellPane pane, CellBlock rows, CellBlock columns) : CellStrip
{
    /// <summary>The space at both sides of a text.</summary>
    internal const double Side = 6;

    /// <summary>The space above and below a text that is not in the middle.</summary>
    private const double Edge = 3;

    private const double UnitGap = 3;

    // The cells that it has asked for a picture: those of its columns, and with long texts some beside them.
    private (int First, int Last) _readColumns;

    // The cells of the row that is drawn now that have a ground, from Beside before the block on.
    private readonly bool[] _filled = new bool[CellBlock.Size];

    // The cell that is measured or drawn now.
    private RectF64 _place;
    private (double Start, double End) _room;
    private SizeF64 _needed;
    private int _column;
    private CellPass _pass;
    private CellRenderer? _renderer;
    private bool _isTooLong;

    // A bit for each row whose text goes over the line at the columns that stay.
    private int _openRows;

    // What the merged cells were that are in it, and where.
    private int _mergedCells;

    // The cells that are not here yet, as places in the blocks, and the first ones of merged cells.
    private (int FirstRow, int LastRow, int FirstColumn, int LastColumn) _waiting = (0, -1, 0, -1);
    private List<CellPosition>? _waitingMerged;

    public CellBlock Rows => rows;

    public CellBlock Columns => columns;

    /// <inheritdoc/>
    public override CellArea Area => pane.Area;

    /// <summary>Gets a number that changes when a cell has another content.</summary>
    [Bindable]
    private partial int ContentVersion { get; set; }

    /// <inheritdoc/>
    internal override bool StartsPictures => true;

    /// <inheritdoc/>
    internal override RectF64 CellPlace => _place;

    private CellSource Source => pane.Source!;

    /// <summary>Gets whether some of its cells were not here when it was drawn.</summary>
    public bool IsWaiting => _waiting.LastRow >= 0 || _waitingMerged is { Count: > 0 };

    /// <summary>Gets the cells that were not here when it was drawn.</summary>
    public void GetWaiting(List<CellRange> ranges)
    {
        var (firstRow, lastRow, firstColumn, lastColumn) = _waiting;
        for (var y = firstRow; y <= lastRow && y < rows.Count; y++)
        {
            // Hidden rows and columns can be between two lines. Nobody asks for them.
            var row = rows.GetLine(y);
            for (; y < lastRow && y + 1 < rows.Count && rows.GetLine(y + 1) == rows.GetLine(y) + 1; y++)
            {
            }

            for (var x = firstColumn; x <= lastColumn && x < columns.Count; x++)
            {
                var column = columns.GetLine(x);
                for (; x < lastColumn && x + 1 < columns.Count && columns.GetLine(x + 1) == columns.GetLine(x) + 1; x++)
                {
                }

                ranges.Add(CellRange.FromEnds(row, column, rows.GetLine(y) + 1, columns.GetLine(x) + 1));
            }
        }

        if (_waitingMerged is { } merged)
        {
            foreach (var cell in merged)
            {
                ranges.Add(new CellRange(cell));
            }
        }
    }

    /// <summary>Draws the cells again when some of them are in a range.</summary>
    public void Invalidate(CellRange range)
    {
        if (rows.Count > 0 && columns.Count > 0 && range.Row <= rows.GetLine(rows.Count - 1) && range.RowEnd > rows.GetLine(0) && range.Column <= _readColumns.Last && range.ColumnEnd > _readColumns.First)
        {
            ContentVersion = Bind.ContentVersion.Peek() + 1;
        }
    }

    /// <summary>Draws the cells again when some of them are at a line or after it.</summary>
    public void InvalidateFrom(int row, int column)
    {
        if (rows.Count > 0 && columns.Count > 0 && (row <= rows.GetLine(rows.Count - 1) || column <= _readColumns.Last))
        {
            ContentVersion = Bind.ContentVersion.Peek() + 1;
        }
    }

    /// <summary>Gets the size that the content of a cell wants to have.</summary>
    /// <param name="source">What the cell is in.</param>
    /// <param name="cell">The cell.</param>
    /// <param name="width">The width for a text with several lines.</param>
    public SizeF64 Measure(CellSource source, CellPosition cell, double width)
    {
        (_pass, _needed, _place) = (CellPass.Measure, default, RectF64.FromSize(0, 0, width, 0));
        _room = (Side, Math.Max(Side, width - Side));
        source.Show(cell, new CellWriter(this));
        return new SizeF64(_needed.Width > 0 ? _needed.Width + (2 * Side) + 1 : 0, _needed.Height > 0 ? _needed.Height + (2 * Edge) : 0);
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
        (_, _, _, _) = (ContentVersion, rows.Version.Value, columns.Version.Value, pane.LookVersion);
        var hasWaited = IsWaiting;
        _waiting = (int.MaxValue, -1, int.MaxValue, -1);
        _waitingMerged?.Clear();
        DrawAll(context, renderer);
        if (hasWaited || IsWaiting)
        {
            pane.OnWaiting();
        }
    }

    private void DrawAll(DrawContext context, CellRenderer renderer)
    {
        if (rows.Count == 0 || columns.Count == 0 || pane.Source is not { } source)
        {
            _readColumns = (0, -1);
            return;
        }

        _renderer = renderer;
        _openRows = 0;
        _readColumns = (columns.GetLine(0), columns.GetLine(columns.Count - 1));
        var bounds = RectF64.FromSize(0, 0, columns.Length, rows.Length);
        renderer.DrawGround(this, context, bounds);
        var hasLines = pane.ShowsLines;
        for (var i = 1; i <= rows.Count && hasLines; i++)
        {
            renderer.DrawGridLine(this, context, new RectF64(0, rows.GetEdge(i) - 1, bounds.Width, rows.GetEdge(i)), isEdge: false);
        }

        for (var i = 1; i <= columns.Count && hasLines; i++)
        {
            renderer.DrawGridLine(this, context, Mirror(new RectF64(columns.GetEdge(i) - 1, 0, columns.GetEdge(i), bounds.Height)), isEdge: false);
        }

        // Cells that are part of a larger one are drawn with this one.
        var merges = pane.Merges;
        _mergedCells = FindMerged(source, merges);
        Span<bool> isMerged = stackalloc bool[merges.Count > 0 ? CellBlock.Size * CellBlock.Size : 0];
        isMerged.Clear();
        foreach (var range in merges)
        {
            for (var y = 0; y < rows.Count; y++)
            {
                for (var x = 0; x < columns.Count; x++)
                {
                    isMerged[(y * CellBlock.Size) + x] |= range.Contains(new CellPosition(rows.GetLine(y), columns.GetLine(x)));
                }
            }
        }

        for (var y = 0; y < rows.Count; y++)
        {
            var (top, bottom) = (rows.GetEdge(y), rows.GetEdge(y + 1));
            var hasLong = false;
            _filled.AsSpan().Clear();
            for (var x = 0; x < columns.Count; x++)
            {
                if (isMerged.IsEmpty || !isMerged[(y * CellBlock.Size) + x])
                {
                    _isTooLong = false;
                    (_column, _row) = (x, y);
                    Show(context, renderer, source, new CellPosition(rows.GetLine(y), columns.GetLine(x)), new RectF64(columns.GetEdge(x), top, columns.GetEdge(x + 1), bottom), CellPass.Draw);
                    hasLong |= _isTooLong;
                }
            }

            DrawLongTexts(context, renderer, source, y, hasLong, isMerged);
        }

        foreach (var range in merges)
        {
            DrawMerged(context, renderer, source, range, bounds, hasLines);
        }

        merges.Clear();

        // These are above all, also where the app wants no other lines.
        if (pane.RowPart.GetEdge(rows) is { } down)
        {
            renderer.DrawGridLine(this, context, new RectF64(0, down, bounds.Width, down + 1), isEdge: true);
        }

        if (pane.ColumnPart.GetEdge(columns) is { } across)
        {
            // A text goes on over the line, but not into columns that were scrolled there.
            var open = _openRows != 0 && pane.GoesOnBeyondEdge ? _openRows : 0;
            for (var (y, start) = (0, 0); y <= rows.Count; y++)
            {
                if (y < rows.Count && (open & (1 << y)) == 0)
                {
                    continue;
                }

                if (y > start)
                {
                    renderer.DrawGridLine(this, context, Mirror(new RectF64(across, rows.GetEdge(start), across + 1, rows.GetEdge(y))), isEdge: true);
                }

                start = y + 1;
            }
        }
    }

    /// <summary>Draws the cells again when others are merged, or when these have another place.</summary>
    public void InvalidateMerged(CellSource source)
    {
        if (rows.Count > 0 && columns.Count > 0 && FindMerged(source, pane.Merges) != _mergedCells)
        {
            ContentVersion = Bind.ContentVersion.Peek() + 1;
        }

        pane.Merges.Clear();
    }

    /// <summary>Finds the merged cells. The one who calls hears of no change: rows far away have nothing to do with this tile.</summary>
    /// <returns>A number that is another one when there are others.</returns>
    private int FindMerged(CellSource source, List<CellRange> merges)
    {
        using var untracked = Run.Untracked();
        merges.Clear();
        source.Merges?.FindIn(CellRange.FromEnds(rows.GetLine(0), columns.GetLine(0), rows.GetLine(rows.Count - 1) + 1, columns.GetLine(columns.Count - 1) + 1), merges);
        var hash = default(HashCode);
        foreach (var range in merges)
        {
            hash.Add(range);
            hash.Add(GetPlace(range));
        }

        return merges.Count == 0 ? 0 : hash.ToHashCode();
    }

    /// <summary>Gets the place of merged cells. It counts from the start of this tile, and can begin and end far outside of it.</summary>
    private RectF64 GetPlace(CellRange range)
    {
        var (rowPart, columnPart) = (pane.RowPart, pane.ColumnPart);
        return new RectF64(
            columnPart.GetPlace(range.Column) - columns.Start,
            rowPart.GetPlace(range.Row) - rows.Start,
            columnPart.GetPlace(Math.Min(range.ColumnEnd, columnPart.Axis.Count)) - columns.Start,
            rowPart.GetPlace(Math.Min(range.RowEnd, rowPart.Axis.Count)) - rows.Start);
    }

    private void DrawMerged(DrawContext context, CellRenderer renderer, CellSource source, CellRange range, RectF64 bounds, bool hasLines)
    {
        RectF64 place;
        using (Run.Untracked())
        {
            place = GetPlace(range);
        }

        if (place.Width <= 0 || place.Height <= 0)
        {
            return;
        }

        using var clip = context.Recorder.Clip(Mirror(bounds), context.Transform);
        var line = hasLines ? 1 : 0;
        renderer.DrawGround(this, context, Mirror(new RectF64(place.Left, place.Top, Math.Max(place.Left, place.Right - line), Math.Max(place.Top, place.Bottom - line))));
        _column = -1;
        Show(context, renderer, source, range.Start, place, CellPass.Draw);
        if (_isTooLong)
        {
            // It has no cells beside it that it could use.
            Show(context, renderer, source, range.Start, place, CellPass.DrawCut);
        }
    }

    /// <summary>Draws the texts of a row that go over empty cells, also those that begin in another tile.</summary>
    private void DrawLongTexts(DrawContext context, CellRenderer renderer, CellSource source, int row, bool hasLong, ReadOnlySpan<bool> isMerged)
    {
        if (!source.HasLongTexts && !hasLong)
        {
            return;
        }

        var line = rows.GetLine(row);
        if (IsFree(source, line, 0))
        {
            DrawFirstBeside(context, 0, -1);
        }

        for (var x = 0; hasLong && x < columns.Count; x++)
        {
            if (isMerged.IsEmpty || !isMerged[(row * CellBlock.Size) + x])
            {
                DrawLong(context, x);
            }
        }

        if (IsFree(source, line, columns.Count - 1))
        {
            DrawFirstBeside(context, columns.Count - 1, 1);
        }

        void DrawFirstBeside(DrawContext context, int from, int step)
        {
            for (var at = from + step; columns.GetBeside(pane.ColumnPart, at) is { Line: >= 0 and var column }; at += step)
            {
                _readColumns = (Math.Min(_readColumns.First, column), Math.Max(_readColumns.Last, column));
                if (!IsFree(source, line, at))
                {
                    if ((uint)at >= (uint)columns.Count && source.Merges?.Find(new CellPosition(line, column)) is null)
                    {
                        DrawLong(context, at);
                    }

                    return;
                }
            }
        }

        void DrawLong(DrawContext context, int at)
        {
            var (column, start, end) = columns.GetBeside(pane.ColumnPart, at);
            (_column, _row) = (at, row);
            Show(context, renderer, source, new CellPosition(line, column), new RectF64(start, rows.GetEdge(row), end, rows.GetEdge(row + 1)), CellPass.DrawLong);
        }
    }

    private int _row;

    /// <summary>Gets whether nothing is in a cell, so that a long text can go over it.</summary>
    private bool IsFree(CellSource source, int row, int at)
        => columns.GetBeside(pane.ColumnPart, at) is { Line: >= 0 and var column } && source.IsKnownEmpty(new CellPosition(row, column)) && source.Merges?.Find(new CellPosition(row, column)) is null;

    private void Show(DrawContext context, CellRenderer renderer, CellSource source, CellPosition cell, RectF64 place, CellPass pass)
    {
        (_pass, _place) = (pass, Mirror(place));
        // The numbers of the levels are in narrow cells without lines.
        var side = Area is CellArea.RowOutlines or CellArea.ColumnOutlines ? 0 : Side;
        (_room, _isTooLong) = ((place.Left + side, place.Right - side - 1), false);
        if (!source.IsLoaded(cell))
        {
            if (pass == CellPass.Draw)
            {
                AddWaiting(cell);
                renderer.DrawWaiting(this, context, _place, pane.HasFailed(cell));
            }

            return;
        }

        if (place.Width > 0 && place.Height > 0)
        {
            source.Show(cell, pass is CellPass.DrawLong or CellPass.DrawCut ? new CellWriter(this, renderer, context, isTextOnly: true) : new CellWriter(this, renderer, context));
        }
    }

    private void AddWaiting(CellPosition cell)
    {
        if (_column < 0)
        {
            (_waitingMerged ??= []).Add(cell);
            return;
        }

        var (firstRow, lastRow, firstColumn, lastColumn) = _waiting;
        _waiting = (Math.Min(firstRow, _row), Math.Max(lastRow, _row), Math.Min(firstColumn, _column), Math.Max(lastColumn, _column));
    }

    /// <inheritdoc/>
    internal override void OnFilled()
    {
        if (_column >= 0)
        {
            _filled[_column] = true;
        }
    }

    /// <inheritdoc/>
    internal override RectF64 Take(double width, double height, double gap)
    {
        if (_pass == CellPass.Measure)
        {
            AddNeeded(new SizeF64(width, height), gap);
            return default;
        }

        var left = _room.Start;
        _room.Start += width + gap;
        var scale = SystemWindow!.Scale;
        return Mirror(RectF64.FromSize(Round(left, scale), Round(GetTop(height, CellTextPlace.Middle), scale), width, height));
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, TextKind kind, string? unit)
    {
        AddText(text, new CellTextStyle { Kind = kind });
        if (unit is not null)
        {
            AddNeeded(new SizeF64(GetLines(unit, new CellTextStyle { Kind = TextKind.Code }, double.PositiveInfinity).Width, 0), UnitGap);
        }
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, string? unit, ThemeColor color)
    {
        var style = new CellTextStyle { Kind = kind, Color = color, Align = kind == TextKind.Numeric ? TextAlign.End : TextAlign.Start, Long = kind == TextKind.Numeric ? LongText.Hashes : LongText.Cut };
        if (unit is not null && _pass == CellPass.Draw)
        {
            // The units of a column stand below each other, so the unit has its place first.
            var width = GetLines(unit, new CellTextStyle { Kind = TextKind.Code }, double.PositiveInfinity).Width;
            var (start, end) = _room;
            _room.Start = Math.Max(start, end - width);
            DrawText(context, unit, new CellTextStyle { Kind = TextKind.Code, Color = ThemeColor.InkFaint });
            _room = (start, Math.Max(start, end - width - UnitGap));
        }

        DrawText(context, text, style);
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, TextKind kind, ReadOnlySpan<char> detail)
    {
        var first = GetLines(text, new CellTextStyle { Kind = kind }, double.PositiveInfinity) is var lines ? new SizeF64(lines.Width, lines.Height) : default;
        var second = detail.IsEmpty ? default : GetLines(detail, new CellTextStyle { Kind = TextKind.Caption }, double.PositiveInfinity) is var below ? new SizeF64(below.Width, below.Height) : default;
        AddNeeded(new SizeF64(Math.Max(first.Width, second.Width), first.Height + second.Height), CellWriter.Gap);
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, TextKind kind, ThemeColor color, ReadOnlySpan<char> detail)
    {
        var style = new CellTextStyle { Kind = kind, Color = color };
        var room = _room.End - _room.Start;
        if (_pass != CellPass.Draw || detail.IsEmpty || room <= 0)
        {
            DrawText(context, text, style);
            return;
        }

        var small = new CellTextStyle { Kind = TextKind.Caption, Color = ThemeColor.InkFaint };
        var height = GetLines(text, style, room).Height;
        var (all, start) = (height + GetLines(detail, small, room).Height, _room.Start);
        if (all > _place.Height)
        {
            DrawText(context, text, style);
            return;
        }

        var top = GetTop(all, CellTextPlace.Middle);
        DrawLines(context, GetLines(text, style, room), start, top, color);
        DrawLines(context, GetLines(detail, small, room), start, top + height, small.Color);
        _room.Start = _room.End;
    }

    /// <inheritdoc/>
    internal override void AddText(ReadOnlySpan<char> text, in CellTextStyle style)
    {
        var lines = GetLines(text, style, style.Long == LongText.Wrap ? Math.Max(1, _room.End - _room.Start) : double.PositiveInfinity);
        AddNeeded(new SizeF64(lines.Width, lines.Height), CellWriter.Gap);
    }

    /// <inheritdoc/>
    internal override void DrawText(DrawContext context, ReadOnlySpan<char> text, in CellTextStyle style)
    {
        var room = _room.End - _room.Start;
        if (text.IsEmpty || (room <= 0 && style.Long != LongText.OverEmpty))
        {
            return;
        }

        if (_pass == CellPass.DrawLong)
        {
            if (style.Long == LongText.OverEmpty)
            {
                DrawLongText(context, text, style);
            }

            return;
        }

        TextLines lines;
        if (style.Long == LongText.OverEmpty && _pass == CellPass.Draw)
        {
            lines = GetLines(text, style, double.PositiveInfinity);
            if (lines.Width > room)
            {
                // What is beside it may not be drawn yet.
                _isTooLong = true;
                return;
            }
        }
        else if (style.Long == LongText.Hashes)
        {
            lines = GetLines(text, style, double.PositiveInfinity);
            if (lines.Width > room + RoundingTolerance)
            {
                DrawHashes(context, style, room);
                return;
            }
        }
        else
        {
            lines = GetLines(text, style, room);
        }

        var free = Math.Max(0, room - lines.Width);
        var left = _room.Start + style.Align switch
        {
            TextAlign.End => free,
            TextAlign.Center => free / 2,
            _ => 0,
        };
        DrawLines(context, lines, left, GetTop(lines.Height, style.Place), style.Color);
        _room.Start = left + lines.Width + CellWriter.Gap;
    }

    private void DrawHashes(DrawContext context, in CellTextStyle style, double room)
    {
        const string Hashes = "########################################";
        var (look, known) = (GetLook(style), pane.HashWidth);
        if (known.Look != look)
        {
            // Many numbers of one style can be without room, for example all of a column.
            pane.HashWidth = known = (look, GetLines(Hashes, style, double.PositiveInfinity).Width / Hashes.Length);
        }

        var width = known.Width;
        var count = (int)Math.Clamp(room / width, 0, Hashes.Length);
        if (count > 0)
        {
            var lines = GetLines(Hashes.AsSpan(0, count), style, double.PositiveInfinity);
            DrawLines(context, lines, _room.End - lines.Width, GetTop(lines.Height, style.Place), style.Color);
        }
    }

    /// <summary>Draws a text that has too little room in its cell, as far as the cells beside it are empty.</summary>
    private void DrawLongText(DrawContext context, ReadOnlySpan<char> text, in CellTextStyle style)
    {
        var lines = GetLines(text, style, double.PositiveInfinity);
        var (source, line, part) = (Source, rows.GetLine(_row), pane.ColumnPart);
        var (start, end) = _room;
        if (lines.Width <= end - start)
        {
            return;
        }

        var left = style.Align switch
        {
            TextAlign.End => end - lines.Width,
            TextAlign.Center => start + ((end - start - lines.Width) / 2),
            _ => start,
        };
        var (first, last) = (_column, _column);
        var (from, to) = (columns.GetBeside(part, first).Start, columns.GetBeside(part, last).End - 1);
        while (left < from && IsFree(source, line, first - 1))
        {
            first--;
            from = columns.GetBeside(part, first).Start;
        }

        while (left + lines.Width > to && IsFree(source, line, last + 1))
        {
            last++;
            to = columns.GetBeside(part, last).End - 1;
        }

        _readColumns = (Math.Min(_readColumns.First, columns.GetBeside(part, first).Line), Math.Max(_readColumns.Last, columns.GetBeside(part, last).Line));
        var seen = new RectF64(Math.Max(0, from), _place.Top, Math.Min(columns.Length, to), _place.Bottom - 1);
        if (seen.Width <= 0 || left >= seen.Right || left + lines.Width <= seen.Left)
        {
            return;
        }

        if (part.GetEdge(columns) is { } across && seen.Left <= across && seen.Right > across && left <= across && left + lines.Width > across)
        {
            _openRows |= 1 << _row;
        }

        using var clip = context.Recorder.Clip(Mirror(seen), context.Transform);
        if (pane.ShowsLines && _renderer is { } renderer)
        {
            // No line goes through the text. Where a cell has a ground there is none.
            for (var at = Math.Max(first, 0); at < Math.Min(last, columns.Count); at++)
            {
                if (!_filled[at] && columns.GetEdge(at + 1) is var edge && edge > left && edge - 1 < left + lines.Width)
                {
                    renderer.DrawGround(this, context, Mirror(new RectF64(edge - 1, seen.Top, edge, seen.Bottom)));
                }
            }
        }

        // The ground can have asked for other lines.
        DrawLines(context, lines, left, GetTop(lines.Height, style.Place), style.Color);
    }

    private void DrawLines(DrawContext context, TextLines lines, double left, double top, ThemeColor color)
    {
        // A layout puts its lines into the whole room. Here the widest one begins at the place.
        var x = IsRightToLeft ? columns.Length - left - lines.Width : left;
        var first = double.PositiveInfinity;
        foreach (ref readonly var line in lines.Lines)
        {
            first = Math.Min(first, line.Left);
        }

        // A text that is higher than its row does not go into the one above.
        using var clip = lines.Height > _place.Height ? context.Recorder.Clip(_place, context.Transform) : default;
        lines.Draw(context, new PointF64(x - (double.IsFinite(first) ? first : 0), top), IsEffectivelyEnabled ? color : ThemeColor.InkOff);
    }

    private double GetTop(double height, CellTextPlace place) => place switch
    {
        CellTextPlace.Top => _place.Top + Edge,
        CellTextPlace.Bottom => _place.Bottom - 1 - Edge - height,
        _ => _place.Top + Math.Max(0, (_place.Height - 1 - height) / 2),
    };

    private void AddNeeded(SizeF64 size, double gap) => _needed = new SizeF64(_needed.Width + size.Width + (_needed.Width > 0 ? gap : 0), Math.Max(_needed.Height, size.Height));

    private ThemeText GetLook(in CellTextStyle style)
    {
        var look = Sizes.GetText(style.Kind == TextKind.Inherited ? TextKind.Body : style.Kind);
        return style.Weight > 0 ? look with { Weight = style.Weight } : look;
    }

    /// <summary>Lays out a text. The lines are the ones of the next text too.</summary>
    private TextLines GetLines(ReadOnlySpan<char> text, in CellTextStyle style, double maxWidth)
    {
        var look = GetLook(style);
        look = look.IsCapitals ? look with { Language = UIStrings.Of(this).Language } : look;
        var side = style.Align switch
        {
            TextAlign.Center => TextSide.Center,
            TextAlign.End => IsRightToLeft ? TextSide.Left : TextSide.Right,
            _ => IsRightToLeft ? TextSide.Right : TextSide.Left,
        };
        var rules = style.Long == LongText.Wrap
            ? new TextRules { Side = side, MaxLines = _pass == CellPass.Measure ? 0 : Math.Max(1, (int)((_place.Height - 1) / look.LineHeight)), Trimming = TextTrimming.End, Wrapping = TextWrapping.Wrap }
            : new TextRules { Wrapping = TextWrapping.NoWrap, MaxLines = 1, Trimming = TextTrimming.End };
        return SystemWindow!.Application!.Texts.CreateForNow(text, new TextLook(look) { Rules = rules }, maxWidth + (RoundingTolerance / SystemWindow.Scale));
    }

    private RectF64 Mirror(RectF64 place) => IsRightToLeft ? RectF64.FromSize(columns.Length - place.Right, place.Top, place.Width, place.Height) : place;

    /// <summary>What is done with a cell.</summary>
    private enum CellPass
    {
        /// <summary>It says how large it wants to be.</summary>
        Measure,

        /// <summary>All is drawn, except a long text that goes over other cells.</summary>
        Draw,

        /// <summary>Only such a text is drawn.</summary>
        DrawLong,

        /// <summary>Only such a text is drawn, with an ellipsis.</summary>
        DrawCut,
    }
}
