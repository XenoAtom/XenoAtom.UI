// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Layout;

/// <summary>The cell of a visual in a <see cref="Grid"/>.</summary>
internal readonly record struct GridCell(int Row, int Column, int RowSpan, int ColumnSpan);

/// <summary>Finds the columns and then the rows of a <see cref="Grid"/>.</summary>
/// <remarks>
/// <para>
/// First each visual is asked for its width, which gives the columns. Then it is asked with the width of its cell, which gives the rows. All of it is
/// calculated again when the visuals get their places, so they depend on nothing but the size and the answers.
/// </para>
/// <para>
/// Most visuals are not told how high their rows are, because it does not change their width. One with <see cref="SizeHints.WidthDependsOnHeight"/>, such
/// as a <see cref="WrapStack"/> with columns, hears what the others leave. When its rows get less in the end, all is calculated once more with that. So it
/// is asked for few heights, also in a grid in a grid in a grid.
/// </para>
/// <para>
/// A grid that has done this wants all the height that there was, also when it does not need the last part of it: with less, the visual would get other
/// columns.
/// </para>
/// <para>
/// The answer of a panel also counts for less room, as long as it fits. So the grid measures its rows with the columns that it gets when the room is
/// exactly the natural width, and not with others that only a grid without a limit has.
/// </para>
/// </remarks>
internal ref struct GridLayout
{
    private readonly ChildSizes _sizes;
    private readonly ReadOnlySpan<Visual> _children;
    private PooledBuffer<GridCell> _cellBuffer;
    private PooledBuffer<double> _heightBuffer;
    private PooledBuffer<GridTrack> _columnBuffer;
    private PooledBuffer<GridTrack> _rowBuffer;

    // Those of a visual that is not visible have no span.
    private readonly Span<GridCell> _cells;

    // How high each visual can be. It is infinite for those that do not care.
    private readonly Span<double> _heights;
    private readonly ReadOnlySpan<Track> _declaredColumns;
    private readonly ReadOnlySpan<Track> _declaredRows;
    private readonly Span<GridTrack> _columns;
    private readonly Span<GridTrack> _rows;
    private readonly double _columnSpacing;
    private readonly double _rowSpacing;

    // Whether the rows are calculated before the columns are known.
    private bool _isEstimate;

    public GridLayout(ChildSizes sizes, Grid grid, ReadOnlySpan<Track> columns, ReadOnlySpan<Track> rows)
    {
        _sizes = sizes;
        _children = grid.Children;
        _columnSpacing = sizes.Round(grid.ColumnSpacing);
        _rowSpacing = sizes.Round(grid.RowSpacing);
        _cellBuffer.Rent(_children.Length);
        _cells = _cellBuffer.Span;
        _heightBuffer.Rent(_children.Length);
        _heights = _heightBuffer.Span;
        _declaredColumns = columns;
        _declaredRows = rows;
        var (columnCount, rowCount) = (columns.Length, rows.Length);
        for (var i = 0; i < _children.Length; i++)
        {
            var child = _children[i];
            if (child.IsCollapsed)
            {
                sizes.Measure(child, LayoutConstraints.Unbounded);
                _cells[i] = default;
                continue;
            }

            var cell = _cells[i] = grid.GetCell(child);
            columnCount = Math.Max(columnCount, cell.Column + cell.ColumnSpan);
            rowCount = Math.Max(rowCount, cell.Row + cell.RowSpan);
        }

        _columnBuffer.Rent(columnCount);
        _rowBuffer.Rent(rowCount);
        _columns = _columnBuffer.Span;
        _rows = _rowBuffer.Span;
    }

    public void Dispose()
    {
        _cellBuffer.Dispose();
        _heightBuffer.Dispose();
        _columnBuffer.Dispose();
        _rowBuffer.Dispose();
    }

    /// <summary>Gives all tracks their places.</summary>
    /// <param name="room">The room that there is. While the grid measures, it takes no more of it than it needs.</param>
    /// <returns>What the grid answers.</returns>
    public SizeHints Calculate(in LayoutConstraints room)
    {
        Start(_rows, _declaredRows, isVertical: true);
        var hasHeights = FindHeights(room.MaxHeight);
        var (x, y) = CalculateOnce(room);
        if (hasHeights && TakeLowerHeights())
        {
            Start(_rows, _declaredRows, isVertical: true);
            (x, y) = CalculateOnce(room);
            y = y with { Natural = Math.Max(y.Natural, room.MaxHeight), Max = Math.Max(y.Max, room.MaxHeight) };
        }

        return new SizeHints
        {
            Min = new SizeF64(x.Min, y.Min),
            Natural = new SizeF64(x.Natural, y.Natural),
            Max = new SizeF64(x.Max, y.Max),
            GrowX = x.Grow,
            GrowY = y.Grow,
            ShrinkX = x.Shrink,
            ShrinkY = y.Shrink,
            Baseline = GetBaseline(),
            WidthDependsOnHeight = hasHeights,
        };
    }

    /// <summary>Finds how high the visuals can be whose width depends on it.</summary>
    /// <param name="room">The height for all rows.</param>
    /// <returns>Whether there is one.</returns>
    private bool FindHeights(double room)
    {
        var hasHeights = false;
        for (var i = 0; i < _children.Length; i++)
        {
            _heights[i] = double.PositiveInfinity;
            hasHeights |= _cells[i].RowSpan > 0 && AskFreely(i).WidthDependsOnHeight;
        }

        if (!hasHeights)
        {
            return false;
        }

        // The rows when these visuals are as low as they can be, and the others as high as they want. What is left then is for each of them.
        _isEstimate = true;
        Calculate(_rows, room, _rowSpacing, isVertical: true);
        _isEstimate = false;
        var rest = Math.Max(0, room - (_rows.Length > 0 ? _rows[^1].Start + _rows[^1].Length : 0));
        for (var i = 0; i < _children.Length; i++)
        {
            var (start, span) = GetRange(_cells[i], isVertical: true);
            if (span == 0 || !AskFreely(i).WidthDependsOnHeight)
            {
                continue;
            }

            var rows = _rows.Slice(start, span);
            var limit = (span - 1) * _rowSpacing;
            foreach (ref readonly var row in rows)
            {
                limit += row.Limit;
            }

            var (top, bottom) = GetEdges(rows);
            _heights[i] = Math.Max(0, Math.Min(limit, bottom - top + rest));
        }

        Start(_rows, _declaredRows, isVertical: true);
        return true;
    }

    /// <summary>Asks a visual for the size that it wants when nothing limits it.</summary>
    private readonly SizeHints AskFreely(int index) => _sizes.Measure(_children[index], LayoutConstraints.Unbounded);

    private (FlexItem X, FlexItem Y) CalculateOnce(in LayoutConstraints room)
    {
        Start(_columns, _declaredColumns, isVertical: false);
        var x = Calculate(_columns, room.MaxWidth, _columnSpacing, isVertical: false);

        // The texts that begin in a row stand on one line.
        for (var i = 0; i < _children.Length; i++)
        {
            if (_cells[i].RowSpan > 0 && Measure(i) is var hints && Baselines.Has(_children[i], hints))
            {
                ref var row = ref _rows[_cells[i].Row];
                row.Baseline = Math.Max(row.Baseline ?? double.NegativeInfinity, hints.Baseline!.Value);
            }
        }

        return (x, Calculate(_rows, room.MaxHeight, _rowSpacing, isVertical: true));
    }

    /// <summary>Looks for visuals that shrink because their rows are lower than they want. Less height can mean more width.</summary>
    /// <returns>Whether there is one.</returns>
    private readonly bool TakeLowerHeights()
    {
        var isLower = false;
        for (var i = 0; i < _children.Length; i++)
        {
            var cell = _cells[i];
            if (cell.RowSpan == 0 || double.IsPositiveInfinity(_heights[i]))
            {
                continue;
            }

            var (top, bottom) = GetEdges(_rows.Slice(cell.Row, cell.RowSpan));
            var height = Math.Max(0, bottom - top - GetOffset(i));
            var item = GetItem(i, isVertical: true);
            if (item.Shrink > 0 && item.Natural - GetOffset(i) > height + .001 && height < _heights[i])
            {
                _heights[i] = height;
                isLower = true;
            }
        }

        return isLower;
    }

    /// <summary>Gets the line of the texts in the first row.</summary>
    private readonly double? GetBaseline()
    {
        foreach (ref readonly var row in _rows)
        {
            if (row.IsUsed)
            {
                return row.Start + row.Baseline;
            }
        }

        return null;
    }

    /// <summary>Gets how far a visual stands below the edge of its row, so that its text is on the line of the others.</summary>
    private readonly double GetOffset(int index)
        => Measure(index) is var hints && Baselines.Has(_children[index], hints) ? _rows[_cells[index].Row].Baseline!.Value - hints.Baseline!.Value : 0;

    /// <summary>Gets the place of a visual, from the corner of the first cell. It is empty for one that is not visible.</summary>
    public RectF64 GetPlace(int index)
    {
        var cell = _cells[index];
        if (cell.RowSpan == 0)
        {
            return default;
        }

        var (left, right) = GetEdges(_columns.Slice(cell.Column, cell.ColumnSpan));
        var (top, bottom) = GetEdges(_rows.Slice(cell.Row, cell.RowSpan));
        top += GetOffset(index);
        return new RectF64(left, top, right, Math.Max(top, bottom));
    }

    private static (double Start, double End) GetEdges(ReadOnlySpan<GridTrack> tracks) => (tracks[0].Start, Math.Max(tracks[0].Start, tracks[^1].Start + tracks[^1].Length));

    private static (int Start, int Span) GetRange(in GridCell cell, bool isVertical) => isVertical ? (cell.Row, cell.RowSpan) : (cell.Column, cell.ColumnSpan);

    private void Start(Span<GridTrack> tracks, ReadOnlySpan<Track> declared, bool isVertical)
    {
        for (var i = 0; i < tracks.Length; i++)
        {
            var track = i < declared.Length ? declared[i] : Track.Auto;
            var min = _sizes.Round(track.Minimum);
            var limit = Math.Max(min, _sizes.Round(track.Maximum));
            if (track.Kind == TrackKind.Fixed)
            {
                min = limit = Math.Clamp(_sizes.Round(track.Value), min, limit);
            }

            tracks[i] = new GridTrack
            {
                Kind = track.Kind,
                Share = track.Kind == TrackKind.Share ? track.Value : 0,
                Min = min,
                Natural = min,
                Max = min,
                Limit = limit,
                IsUsed = track.Kind != TrackKind.Auto || min > 0,
            };
        }

        foreach (ref readonly var cell in _cells)
        {
            var (start, span) = GetRange(cell, isVertical);
            foreach (ref var track in tracks.Slice(start, span))
            {
                track.IsUsed = true;
            }
        }
    }

    private FlexItem Calculate(Span<GridTrack> tracks, double room, double spacing, bool isVertical)
    {
        // The size of a natural share of 1.
        var share = 0d;

        // Visuals in one track first: those in several only add what is missing then.
        for (int span = 1, next; span < int.MaxValue; span = next)
        {
            next = int.MaxValue;
            for (var i = 0; i < _children.Length; i++)
            {
                var (start, length) = GetRange(_cells[i], isVertical);
                if (length == span)
                {
                    Add(tracks.Slice(start, span), GetItem(i, isVertical), (span - 1) * spacing, ref share);
                }
                else if (length > span)
                {
                    next = Math.Min(next, length);
                }
            }
        }

        double min = 0, natural = 0, max = 0, grow = 0, shrink = 0;
        var count = 0;
        foreach (ref var track in tracks)
        {
            if (track.Kind == TrackKind.Share)
            {
                track.Natural = Math.Clamp(Visual.RoundUp(share * track.Share, _sizes.Scale), track.Min, track.Limit);
                grow = Math.Max(grow, track.Natural < track.Limit ? 1 : 0);
                shrink = Math.Max(shrink, track.Natural > track.Min ? 1 : 0);
            }

            track.Natural = Math.Max(track.Natural, track.Min);
            min += track.Min;
            natural += track.Natural;
            grow = Math.Max(grow, track.Grow);
            shrink = Math.Max(shrink, track.Shrink);
            max += track.Kind == TrackKind.Share ? track.Limit : Math.Max(track.Natural, track.Max);
            count += track.IsUsed ? 1 : 0;
        }

        var gaps = Math.Max(0, count - 1) * spacing;

        ShareRoom(tracks, FlexAllocator.WithoutGaps(_sizes.IsMeasuring || _isEstimate ? Math.Min(room, Math.Max(0, natural + gaps)) : room, gaps, natural));

        natural = 0;
        var end = 0d;
        var isFirst = true;
        foreach (ref var track in tracks)
        {
            end += track.IsUsed && !isFirst ? spacing : 0;
            isFirst &= !track.IsUsed;
            track.Start = end;
            end += track.Length;
            natural += track.Length;
        }

        // Negative spacing can take more than there is.
        (min, natural) = (Math.Max(0, min + gaps), Math.Max(0, natural + gaps));
        // One that grows does so until all its tracks are at their maximum. One that does not can still be stretched.
        return new FlexItem(min, natural, grow > 0 ? Math.Max(natural, max + gaps) : double.PositiveInfinity, grow, shrink);
    }

    /// <summary>Gets how a visual takes part in the size of its columns, or of its rows, when the columns are known.</summary>
    private readonly FlexItem GetItem(int index, bool isVertical)
    {
        var child = _children[index];
        if (!isVertical)
        {
            return child.GetFlexItem(_sizes.Measure(child, new LayoutConstraints(double.PositiveInfinity, _heights[index])), isVertical);
        }

        if (_isEstimate)
        {
            var estimate = AskFreely(index);
            var wish = child.GetFlexItem(estimate, isVertical);
            return estimate.WidthDependsOnHeight && wish.Shrink > 0 ? wish with { Natural = wish.Min } : wish;
        }

        var item = child.GetFlexItem(Measure(index), isVertical);
        return GetOffset(index) is > 0 and var offset ? item with { Min = item.Min + offset, Natural = item.Natural + offset, Max = item.Max + offset } : item;
    }

    /// <summary>Asks a visual for its size in the width of its columns.</summary>
    private readonly SizeHints Measure(int index)
    {
        var (left, right) = GetEdges(_columns.Slice(_cells[index].Column, _cells[index].ColumnSpan));
        return _sizes.Measure(_children[index], new LayoutConstraints(Math.Max(0, right - left), _heights[index]));
    }

    /// <summary>Makes tracks large enough for a visual in all of them.</summary>
    private void Add(Span<GridTrack> tracks, in FlexItem item, double gaps, ref double share)
    {
        double shares = 0, others = 0;
        foreach (ref readonly var track in tracks)
        {
            shares += track.Share;
            others += track.Share > 0 ? 0 : track.Natural;
        }

        var smallest = item.Shrink > 0 ? item.Min : item.Natural;
        Raise(tracks, smallest - gaps, shares > 0, isMin: true);
        if (shares > 0)
        {
            // They take what is missing, and the tracks beside them stay as small as they are.
            share = Math.Max(share, GetNaturalShare(tracks, item.Natural - gaps - others, shares));
            return;
        }

        Raise(tracks, item.Natural - gaps, hasShares: false, isMin: false);
        foreach (ref var track in tracks)
        {
            if (track.Kind == TrackKind.Auto)
            {
                track.Shrink = Math.Max(track.Shrink, item.Shrink);
                track.Grow = Math.Max(track.Grow, item.Grow);
                track.Max = item.Grow > 0 ? Math.Max(track.Max, Math.Min(item.Max, track.Limit)) : track.Max;
            }
        }
    }

    /// <summary>Gets how large a share of 1 is when some shares together have a length. Those at their maximum leave their part to the others.</summary>
    private static double GetNaturalShare(ReadOnlySpan<GridTrack> tracks, double length, double shares)
    {
        var share = length / shares;
        while (true)
        {
            double full = 0, open = 0;
            foreach (ref readonly var track in tracks)
            {
                if (share * track.Share > track.Limit)
                {
                    full += track.Limit;
                }
                else
                {
                    open += track.Share;
                }
            }

            // It only gets larger, so each round fills at least one more of them.
            if (open <= 0 || (length - full) / open is var next && next <= share)
            {
                return share;
            }

            share = next;
        }
    }

    private void Raise(Span<GridTrack> tracks, double length, bool hasShares, bool isMin)
    {
        if (tracks.Length == 1)
        {
            ref var track = ref tracks[0];
            ref var value = ref isMin ? ref track.Min : ref track.Natural;
            value = Math.Max(value, Math.Min(length, track.Limit));
            return;
        }

        using var buffer = new FlexBuffer(tracks.Length);
        var sum = 0d;
        for (var i = 0; i < tracks.Length; i++)
        {
            ref readonly var track = ref tracks[i];
            var current = isMin ? track.Min : track.Natural;
            sum += current;
            buffer.Items[i] = new FlexItem(current, current, track.Limit, hasShares ? track.Share : track.Kind == TrackKind.Auto ? 1 : 0, 0);
        }

        if (length <= sum)
        {
            return;
        }

        FlexAllocator.Allocate(length, _sizes.Scale, buffer.Items, buffer.Lengths);
        for (var i = 0; i < tracks.Length; i++)
        {
            (isMin ? ref tracks[i].Min : ref tracks[i].Natural) = buffer.Lengths[i];
        }
    }

    /// <summary>Gives the tracks their lengths. The room is without the spacing.</summary>
    private void ShareRoom(Span<GridTrack> tracks, double room)
    {
        using var buffer = new FlexBuffer(tracks.Length);
        var items = buffer.Items;
        var lengths = buffer.Lengths;
        var used = 0d;
        var shares = 0;
        for (var i = 0; i < tracks.Length; i++)
        {
            ref readonly var track = ref tracks[i];
            var isShare = track.Kind == TrackKind.Share;
            lengths[i] = isShare ? track.Min : track.Natural;
            items[i] = isShare
                ? new FlexItem(track.Min, track.Min, track.Min, 0, 0)
                : new FlexItem(track.Min, track.Natural, Math.Max(track.Natural, track.Max), track.Grow, track.Shrink);
            used += lengths[i];
            shares += isShare ? 1 : 0;
        }

        if (shares > 0 && used < room)
        {
            ShareRest(tracks, room - used, shares, lengths);
            for (var i = 0; i < tracks.Length; i++)
            {
                items[i] = tracks[i].Kind == TrackKind.Share ? new FlexItem(lengths[i], lengths[i], lengths[i], 0, 0) : items[i];
            }
        }

        // What the shares leave goes to those that grow, and what is missing comes from those that shrink.
        FlexAllocator.Allocate(room, _sizes.Scale, items, lengths);
        for (var i = 0; i < tracks.Length; i++)
        {
            tracks[i].Length = lengths[i];
        }
    }

    /// <summary>Gives the shares what the others leave, within their limits.</summary>
    /// <param name="tracks">All tracks.</param>
    /// <param name="rest">What is left when each share has its minimum.</param>
    /// <param name="open">The number of shares.</param>
    /// <param name="lengths">The lengths, with the minimum for the shares.</param>
    private void ShareRest(ReadOnlySpan<GridTrack> tracks, double rest, int open, Span<double> lengths)
    {
        for (var i = 0; i < tracks.Length; i++)
        {
            if (tracks[i].Kind == TrackKind.Share)
            {
                rest += tracks[i].Min;
                lengths[i] = double.NaN;
            }
        }

        while (open > 0)
        {
            var weights = 0d;
            for (var i = 0; i < tracks.Length; i++)
            {
                weights += double.IsNaN(lengths[i]) ? tracks[i].Share : 0;
            }

            double tooSmall = 0, tooLarge = 0;
            for (var i = 0; i < tracks.Length; i++)
            {
                if (double.IsNaN(lengths[i]))
                {
                    var length = rest * (tracks[i].Share / weights);
                    tooSmall += Math.Max(0, tracks[i].Min - length);
                    tooLarge += Math.Max(0, length - tracks[i].Limit);
                }
            }

            // Those over a limit get exactly this, and the others share again. When some are too small and some too large, the greater fault decides,
            // because it can make the other one go away.
            var isLast = tooSmall == tooLarge;
            var before = rest;
            for (var i = 0; i < tracks.Length; i++)
            {
                if (!double.IsNaN(lengths[i]))
                {
                    continue;
                }

                var length = before * (tracks[i].Share / weights);
                if (isLast || (tooSmall > tooLarge ? length < tracks[i].Min : length > tracks[i].Limit))
                {
                    lengths[i] = Math.Clamp(length, tracks[i].Min, tracks[i].Limit);
                    rest -= lengths[i];
                    open--;
                }
            }
        }

        FlexAllocator.RoundToPixels(_sizes.Scale, lengths);
    }

    /// <summary>A column or a row while the grid calculates.</summary>
    private struct GridTrack
    {
        public TrackKind Kind;

        /// <summary>Its share, or 0 when it is another kind.</summary>
        public double Share;

        /// <summary>The smallest size of what is in it.</summary>
        public double Min;

        public double Natural;

        /// <summary>Up to where it grows, because of a visual that does.</summary>
        public double Max;

        /// <summary>The maximum that the app has set.</summary>
        public double Limit;

        public double Grow;
        public double Shrink;

        /// <summary>Whether it counts. One that is only as large as its content and has none takes no spacing either.</summary>
        public bool IsUsed;

        public double Start;
        public double Length;

        /// <summary>For a row: the distance to the line on which its texts stand, or <see langword="null"/> without a text.</summary>
        public double? Baseline;
    }
}
