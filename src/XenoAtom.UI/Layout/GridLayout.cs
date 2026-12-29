// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Layout;

/// <summary>The cell of a visual in a <see cref="Grid"/>.</summary>
internal readonly record struct GridCell(int Row, int Column, int RowSpan, int ColumnSpan);

/// <summary>Finds the columns and then the rows of a <see cref="Grid"/>.</summary>
/// <remarks>
/// <para>
/// First each visual is asked without a limit, which gives the columns. Then it is asked with the width of its cell, which gives the rows. All of it is
/// calculated again when the visuals get their places, so they depend on nothing but the size and the answers.
/// </para>
/// <para>
/// The answer of a panel also counts for less room, as long as it fits. So the grid measures its rows with the columns that it gets when the room is
/// exactly the natural width, and not with others that only a grid without a limit has.
/// </para>
/// </remarks>
internal readonly ref struct GridLayout
{
    private readonly ChildSizes _sizes;
    private readonly ReadOnlySpan<Visual> _children;
    private readonly GridCell[] _cellBuffer;
    private readonly GridTrack[] _columnBuffer;
    private readonly GridTrack[] _rowBuffer;

    // Those of a visual that is not visible have no span.
    private readonly Span<GridCell> _cells;
    private readonly Span<GridTrack> _columns;
    private readonly Span<GridTrack> _rows;
    private readonly double _columnSpacing;
    private readonly double _rowSpacing;

    public GridLayout(ChildSizes sizes, Grid grid, ReadOnlySpan<Track> columns, ReadOnlySpan<Track> rows)
    {
        _sizes = sizes;
        _children = grid.Children;
        _columnSpacing = sizes.Round(grid.ColumnSpacing);
        _rowSpacing = sizes.Round(grid.RowSpacing);
        _cellBuffer = ArrayPool<GridCell>.Shared.Rent(_children.Length);
        _cells = _cellBuffer.AsSpan(0, _children.Length);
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

        _columnBuffer = ArrayPool<GridTrack>.Shared.Rent(columnCount);
        _rowBuffer = ArrayPool<GridTrack>.Shared.Rent(rowCount);
        _columns = _columnBuffer.AsSpan(0, columnCount);
        _rows = _rowBuffer.AsSpan(0, rowCount);
        Start(_columns, columns, isVertical: false);
        Start(_rows, rows, isVertical: true);
    }

    public void Dispose()
    {
        ArrayPool<GridCell>.Shared.Return(_cellBuffer);
        ArrayPool<GridTrack>.Shared.Return(_columnBuffer);
        ArrayPool<GridTrack>.Shared.Return(_rowBuffer);
    }

    /// <summary>Gives all tracks their places.</summary>
    /// <param name="room">The room that there is. While the grid measures, it takes no more of it than it needs.</param>
    /// <returns>What the grid answers.</returns>
    public SizeHints Calculate(in LayoutConstraints room)
    {
        var x = Calculate(_columns, room.MaxWidth, _columnSpacing, isVertical: false);
        var y = Calculate(_rows, room.MaxHeight, _rowSpacing, isVertical: true);
        return new SizeHints
        {
            Min = new SizeF64(x.Min, y.Min),
            Natural = new SizeF64(x.Natural, y.Natural),
            Max = new SizeF64(x.Max, y.Max),
            GrowX = x.Grow,
            GrowY = y.Grow,
            ShrinkX = x.Shrink,
            ShrinkY = y.Shrink,
        };
    }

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
        return new RectF64(left, top, right, bottom);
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
        ShareRoom(tracks, (_sizes.IsMeasuring ? Math.Min(room, natural + gaps) : room) - gaps);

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

    private FlexItem GetItem(int index, bool isVertical)
    {
        var child = _children[index];
        var width = double.PositiveInfinity;
        if (isVertical)
        {
            var (left, right) = GetEdges(_columns.Slice(_cells[index].Column, _cells[index].ColumnSpan));
            width = Math.Max(0, right - left);
        }

        return child.GetFlexItem(_sizes.Measure(child, new LayoutConstraints(width, double.PositiveInfinity)), isVertical);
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
    }
}
