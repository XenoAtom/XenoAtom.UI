// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI;

/// <summary>The points of a curve, from a few to some millions. Any thread adds to it, and a <see cref="LineChart"/> shows it.</summary>
/// <remarks>
/// <code>
/// var memory = new ChartData(capacity: 3600);        // The last hour, with one value each second
///
/// memory.Add(DateTimeOffset.UtcNow, 24.3);           // On any thread
/// </code>
/// <para>
/// The points go to the right: one that is before the last one is refused. <see cref="double.NaN"/> as a value is a gap in the curve.
/// </para>
/// <para>
/// With a capacity it keeps the last points, and allocates nothing after its creation. Without one it keeps all.
/// </para>
/// <para>
/// It knows the smallest and the largest value of each part, so a chart draws a million points in the time that its pixels need, and no peak is lost.
/// </para>
/// <para>What reads it on the UI thread follows it, as with a <see cref="LiveState{T}"/>.</para>
/// </remarks>
public sealed class ChartData
{
    // Each block of a level has 16 of the level below.
    private const int BlockBits = 4;
    private const int BlockLength = 1 << BlockBits;
    private const int MinLength = 64;

    // What the readers know. It can be a little older than the points: the next update waits for the next frame.
    private readonly LiveState<(long Change, long Begin, long End)> _told = new(default);
    private readonly Lock _lock = new();

    // The rest is used under the lock. Each point has a number that no other one gets, and its place is the number in a ring whose length is a power of two.
    private ChartPoint[] _points;
    private ValueRange[][] _levels;
    private long _begin;
    private long _end;
    private long _changes;

    /// <summary>Initializes a new instance of the <see cref="ChartData"/> class that keeps all points.</summary>
    public ChartData() => (_points, _levels) = Create(MinLength);

    /// <summary>Initializes a new instance of the <see cref="ChartData"/> class that keeps the last points.</summary>
    /// <param name="capacity">How many it keeps.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than 2, or more than 2^29.</exception>
    public ChartData(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, 1 << 29);
        Capacity = capacity;

        // Points come between two frames, and what they push out is still needed for the frame before.
        (_points, _levels) = Create((int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(MinLength, capacity + (capacity / 8) + BlockLength)));
    }

    /// <summary>Initializes a new instance of the <see cref="ChartData"/> class with points. It keeps all, also those that are added later.</summary>
    /// <param name="points">The points, from the left to the right.</param>
    /// <exception cref="ArgumentException">A point is before the one to its left, or its place is no finite number.</exception>
    public ChartData(ReadOnlySpan<ChartPoint> points) : this() => Fill(points);

    /// <summary>Gets how many points it keeps, or <see langword="null"/> for all.</summary>
    public int? Capacity { get; }

    /// <summary>Gets the number of points.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the one that shows the points.</exception>
    public int Count => GetKnown().Count;

    /// <summary>Adds a point at the right side. Any thread can call it.</summary>
    /// <param name="x">Where it is.</param>
    /// <param name="y">The value. One that is no finite number is a gap.</param>
    /// <returns><see langword="false"/> when the point is before the last one, or when its place is no finite number. Then nothing changes.</returns>
    public bool Add(double x, double y)
    {
        lock (_lock)
        {
            if (!double.IsFinite(x) || (_end > _begin && x < this[_end - 1].X))
            {
                return false;
            }

            Append(new ChartPoint(x, y));
            Tell();
            return true;
        }
    }

    /// <summary>Adds a value for a moment at the right side. Any thread can call it.</summary>
    /// <param name="time">The moment.</param>
    /// <param name="y">The value. One that is no finite number is a gap.</param>
    /// <returns><see langword="false"/> when the moment is before the last one, such as after somebody has set the clock back. Then nothing changes.</returns>
    public bool Add(DateTimeOffset time, double y) => Add(ChartPoint.GetX(time), y);

    /// <summary>Takes other points in the place of all. Any thread can call it.</summary>
    /// <param name="points">The points, from the left to the right. Only the last ones have room when there is a <see cref="Capacity"/>.</param>
    /// <exception cref="ArgumentException">A point is before the one to its left, or its place is no finite number. Then nothing changes.</exception>
    public void Fill(ReadOnlySpan<ChartPoint> points)
    {
        var last = double.NegativeInfinity;
        foreach (ref readonly var point in points)
        {
            if (!double.IsFinite(point.X) || point.X < last)
            {
                throw new ArgumentException($"The point {point} is not to the right of the one before it.", nameof(points));
            }

            last = point.X;
        }

        lock (_lock)
        {
            _begin = _end;
            foreach (ref readonly var point in points[GetSkipped(points.Length)..])
            {
                Append(point);
            }

            Tell();
        }
    }

    /// <summary>Takes values with the same distance in the place of all points, such as those of a sound. Any thread can call it.</summary>
    /// <param name="start">Where the first one is.</param>
    /// <param name="step">The distance.</param>
    /// <param name="values">The values. Only the last ones have room when there is a <see cref="Capacity"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is not finite, <paramref name="step"/> is not positive, or the last value has no finite place.</exception>
    public void Fill(double start, double step, ReadOnlySpan<double> values)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(double.IsFinite(start), true, nameof(start));
        ArgumentOutOfRangeException.ThrowIfNotEqual(step > 0 && double.IsFinite(start + (step * values.Length)), true, nameof(step));
        lock (_lock)
        {
            _begin = _end;
            for (var i = GetSkipped(values.Length); i < values.Length; i++)
            {
                Append(new ChartPoint(start + (i * step), values[i]));
            }

            Tell();
        }
    }

    /// <summary>Removes all points. Any thread can call it.</summary>
    public void Clear() => Fill([]);

    /// <summary>Copies the points.</summary>
    /// <param name="destination">Gets them, from the left to the right. When it has less room than <see cref="Count"/>, it gets only the last ones.</param>
    /// <returns>The number of points.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the one that shows the points.</exception>
    public int CopyTo(Span<ChartPoint> destination)
    {
        var known = GetKnown();
        return Read(new ChartSpan(known.End - Math.Min(known.Count, destination.Length), known.End), destination);
    }

    /// <summary>Gets the numbers of the points that the readers know: those that have come since are not there yet for anybody, so all that one frame shows belongs together.</summary>
    internal ChartSpan GetKnown()
    {
        var (_, begin, end) = _told.Value;
        if (begin == end)
        {
            // The first points wait for the next frame, as all others do.
            return new ChartSpan(end, end);
        }

        lock (_lock)
        {
            // When all that they know is gone, they get the new ones a frame early, and not an empty chart.
            var first = Math.Max(_begin, _end - _points.Length);
            end = end <= first ? _end : end;
            return new ChartSpan(Math.Max(first, end - (Capacity ?? _points.Length)), end);
        }
    }

    /// <summary>Copies points by their numbers.</summary>
    /// <returns>How many there are. It is 0 when one of them is gone.</returns>
    internal int Read(ChartSpan span, Span<ChartPoint> destination)
    {
        lock (_lock)
        {
            if (!Has(span))
            {
                return 0;
            }

            for (var i = span.First; i < span.End; i++)
            {
                destination[(int)(i - span.First)] = this[i];
            }

            return span.Count;
        }
    }

    /// <summary>Gets the first point that is not to the left of a place, or the end.</summary>
    internal long Find(ChartSpan span, double x)
    {
        lock (_lock)
        {
            return Has(span) ? FindFrom(span.First, span.End, x) : span.End;
        }
    }

    /// <summary>Gets the smallest and the largest value of some points.</summary>
    internal ValueRange GetValues(ChartSpan span)
    {
        lock (_lock)
        {
            return Has(span) ? GetRange(span.First, span.End) : ValueRange.None;
        }
    }

    /// <summary>
    /// Gets the corners of the curve that a display can show: in each column of pixels the first, the smallest, the largest and the last value, so no peak is lost. The columns have
    /// fixed places in the data. So a dense curve that moves keeps its edges, and does not flicker.
    /// </summary>
    /// <param name="span">The points.</param>
    /// <param name="column">The width of a column.</param>
    /// <param name="corners">Gets the corners. It becomes longer when it has to. One without a value ends the line.</param>
    /// <returns>The number of corners.</returns>
    internal int Reduce(ChartSpan span, double column, ref PooledBuffer<ChartPoint> corners)
    {
        lock (_lock)
        {
            if (span.Count == 0 || !Has(span))
            {
                return 0;
            }

            // At most four corners for each column, and never more than there are points. The last four are for the rest, when the numbers are so large that nobody knows how many columns there are.
            var columns = column > 0 ? ((this[span.End - 1].X - this[span.First].X) / column) + 2 : double.PositiveInfinity;
            var room = (int)Math.Min(span.Count, 4 * (columns + 1));
            if (corners.Length < room)
            {
                corners.RentAtLeast(room);
            }

            var count = 0;
            var result = corners.Span;
            for (var first = span.First; first < span.End;)
            {
                var point = this[first];

                var end = column > 0 ? FindFrom(first + 1, span.End, GetNextColumn(point.X, column)) : first + 1;
                if (span.End - first > result.Length - count && count + 8 > result.Length)
                {
                    end = span.End;
                }

                if (end - first <= 4)
                {
                    for (; first < end; first++)
                    {
                        result[count++] = this[first];
                    }

                    first = end;
                    continue;
                }

                var (last, values, middle) = (this[end - 1], GetRange(first, end), point.X + ((this[end - 1].X - point.X) / 2));
                result[count++] = point;
                if (!values.IsEmpty)
                {
                    // The shorter way, so that a curve that goes up is a line and not a zigzag.
                    var isUp = double.IsNaN(point.Y) ? !(last.Y < values.Maximum) : Math.Abs(point.Y - values.Minimum) <= Math.Abs(values.Maximum - point.Y);
                    result[count++] = new ChartPoint(middle, isUp ? values.Minimum : values.Maximum);
                    result[count++] = new ChartPoint(middle, isUp ? values.Maximum : values.Minimum);
                }

                result[count++] = last;
                first = end;
            }

            return count;
        }
    }

    /// <summary>Gets the first number in the column behind the one of a number.</summary>
    private static double GetNextColumn(double x, double column)
    {
        var next = Math.Floor(x / column) + 1;
        var start = next * column;

        // The product is rounded, so the column can begin a few numbers before or behind it.
        for (var i = 0; i < 4 && Math.Floor(Math.BitDecrement(start) / column) >= next; i++)
        {
            start = Math.BitDecrement(start);
        }

        for (var i = 0; i < 4 && Math.Floor(start / column) < next; i++)
        {
            start = Math.BitIncrement(start);
        }

        // Beside a large number the next column can begin at the same one.
        return Math.Max(start, Math.BitIncrement(x));
    }

    private ref ChartPoint this[long number] => ref _points[number & (_points.Length - 1)];

    private static (ChartPoint[] Points, ValueRange[][] Levels) Create(int length)
    {
        var count = 0;
        for (var blocks = length >> BlockBits; blocks >= BlockLength; blocks >>= BlockBits)
        {
            count++;
        }

        var levels = new ValueRange[count][];
        for (var i = 0; i < count; i++)
        {
            levels[i] = new ValueRange[length >> (BlockBits * (i + 1))];
        }

        return (new ChartPoint[length], levels);
    }

    private int GetSkipped(int length) => Capacity is { } capacity ? Math.Max(0, length - capacity) : 0;

    private bool Has(ChartSpan span) => span.First >= Math.Max(_begin, _end - _points.Length) && span.End <= _end;

    // Under the lock, so that of two threads the one with the last point is the last one here, too.
    private void Tell() => _told.Set((++_changes, _begin, _end));

    private void Append(ChartPoint point)
    {
        if (Capacity is null && _end - _begin == _points.Length)
        {
            Grow();
        }

        var value = double.IsFinite(point.Y) ? point.Y : double.NaN;
        this[_end] = point with { Y = value };
        AddToLevels(_end++, new ValueRange(value, value));
    }

    /// <summary>Adds a value to its block, and a block that is full to the one above. A block that is not full is never read.</summary>
    private void AddToLevels(long number, ValueRange values)
    {
        foreach (var level in _levels)
        {
            var isFirst = (number & (BlockLength - 1)) == 0;
            var isLast = (number & (BlockLength - 1)) == BlockLength - 1;
            number >>= BlockBits;
            ref var block = ref level[number & (level.Length - 1)];
            block = isFirst ? values : block.Union(values);
            if (!isLast)
            {
                return;
            }

            values = block;
        }
    }

    private void Grow()
    {
        var old = _points;
        (_points, _levels) = Create(checked(2 * old.Length));
        for (var i = _begin; i < _end; i++)
        {
            var point = old[i & (old.Length - 1)];
            this[i] = point;
            AddToLevels(i, new ValueRange(point.Y, point.Y));
        }
    }

    /// <summary>Gets the first point from a number on that is not to the left of a place. The nearer it is, the faster.</summary>
    private long FindFrom(long first, long end, double x)
    {
        // Steps that become longer, and then the usual search in the last one.
        var step = 1L;
        while (first < end && this[Math.Min(first + step, end) - 1].X < x)
        {
            first = Math.Min(first + step, end);
            step *= 2;
        }

        end = Math.Min(first + step, end);
        while (first < end)
        {
            var middle = first + ((end - first) / 2);
            (first, end) = this[middle].X < x ? (middle + 1, end) : (first, middle);
        }

        return first;
    }

    private ValueRange GetRange(long first, long end)
    {
        var values = ValueRange.None;
        while (first < end)
        {
            // The largest block that begins here and has no point after the end.
            var level = 0;
            while (level < _levels.Length && (first & ((1L << (BlockBits * (level + 1))) - 1)) == 0 && first + (1L << (BlockBits * (level + 1))) <= end)
            {
                level++;
            }

            values = values.Union(level == 0 ? new ValueRange(this[first].Y, this[first].Y) : _levels[level - 1][(first >> (BlockBits * level)) & (_levels[level - 1].Length - 1)]);
            first += 1L << (BlockBits * level);
        }

        return values;
    }
}

/// <summary>Points of a <see cref="ChartData"/> by their numbers. A number stays with its point.</summary>
/// <param name="First">The number of the first one.</param>
/// <param name="End">The number after the last one.</param>
internal readonly record struct ChartSpan(long First, long End)
{
    /// <summary>Gets how many there are.</summary>
    public int Count => (int)(End - First);
}

/// <summary>The smallest and the largest of some values. Both are <see cref="double.NaN"/> when there is none.</summary>
internal readonly record struct ValueRange(double Minimum, double Maximum)
{
    /// <summary>Gets the one without any value.</summary>
    public static ValueRange None => new(double.NaN, double.NaN);

    /// <summary>Gets whether there is no value.</summary>
    public bool IsEmpty => double.IsNaN(Minimum);

    /// <summary>Gets the range with both. A number wins over none.</summary>
    public ValueRange Union(ValueRange other) => new(double.MinNumber(Minimum, other.Minimum), double.MaxNumber(Maximum, other.Maximum));
}
