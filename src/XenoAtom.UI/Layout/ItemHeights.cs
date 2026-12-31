// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI;

/// <summary>
/// The heights of very many items that stand below each other, of which most were never measured: these have an estimate. It finds the place of an item, and the
/// item at a place.
/// </summary>
/// <remarks>
/// <para>
/// All heights are in pixels, so a sum of millions of them is exact. It knows nothing of visuals.
/// </para>
/// <para>
/// Neighbors with the same height are one run, so a million rows of one height take no memory. Where the heights differ, a block has them one by one. A search goes
/// through the runs and blocks, which are some thousands for a million items of different heights.
/// </para>
/// </remarks>
internal sealed class ItemHeights : ItemLayout
{
    // The number of heights in a block. Larger blocks move more when an item comes, and smaller ones are more to search.
    internal const int BlockSize = 256;

    private readonly List<Part> _parts = [];

    // The items of which the height is known, and the sum of these.
    private long _knownCount;
    private long _knownTotal;

    // How many were known when the estimate was made.
    private long _estimateCount;

    private int _count;
    private int _estimate = 1;
    private bool _hasEstimate;

    /// <inheritdoc/>
    public override int Count => _count;

    /// <inheritdoc/>
    public override int Estimate => _estimate;

    /// <inheritdoc/>
    public override bool HasEstimate => _hasEstimate;

    /// <inheritdoc/>
    public override long Total => _knownTotal + ((Count - _knownCount) * Estimate);

    /// <summary>Gets the number of runs and blocks, for a test.</summary>
    internal int PartCount => _parts.Count;

    /// <summary>Begins again with items of which no height is known.</summary>
    /// <param name="count">How many.</param>
    /// <param name="estimate">Their height, or 0 to keep the estimate.</param>
    public override void Reset(int count, int estimate = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        _parts.Clear();
        (_count, _knownCount, _knownTotal, _estimateCount) = (count, 0, 0, 0);
        _estimate = estimate > 0 ? estimate : Estimate;
        _hasEstimate |= estimate > 0;
        if (count > 0)
        {
            _parts.Add(new Part { Count = count });
        }
    }

    /// <summary>
    /// Makes the estimate better when much more is known than the last time. The places of all items that nobody has measured change, so whoever shows some keeps the place of one
    /// of them.
    /// </summary>
    /// <remarks>Items that were hidden with <see cref="Insert(int, int, int)"/> say nothing about the others.</remarks>
    public override void Improve()
    {
        if (_knownCount < 2 * _estimateCount || _knownCount == 0)
        {
            return;
        }

        _estimateCount = _knownCount;
        var count = _knownCount;
        foreach (ref readonly var part in CollectionsMarshal.AsSpan(_parts))
        {
            count -= part is { IsKnown: true, Heights: null, Height: 0 } ? part.Count : 0;
        }

        if (count > 0)
        {
            _hasEstimate = true;
            _estimate = (int)Math.Max(1, (_knownTotal + (count / 2)) / count);
        }
    }

    /// <summary>Gets where an item begins. After the last one it is the end.</summary>
    public override long GetTop(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)Count, nameof(index));
        var top = 0L;
        foreach (ref readonly var part in CollectionsMarshal.AsSpan(_parts))
        {
            if (index < part.Count)
            {
                if (part.Heights is null)
                {
                    return top + ((long)index * GetRunHeight(part));
                }

                foreach (var height in part.Heights.AsSpan(0, index))
                {
                    top += height;
                }

                return top;
            }

            index -= part.Count;
            top += GetHeight(part);
        }

        return top;
    }

    /// <summary>Gets the height of an item.</summary>
    public override int GetHeight(int index)
    {
        var part = _parts[FindPart(index, out var inside)];
        return part.Heights is { } heights ? heights[inside] : GetRunHeight(part);
    }

    /// <summary>Gets whether somebody has measured an item.</summary>
    public override bool IsKnown(int index) => _parts[FindPart(index, out _)] is { IsKnown: true };

    /// <summary>Finds the item at a place. Before the first one it is the first one, and after the last one it is the last one. Without items it is -1.</summary>
    /// <remarks>An item without a height is at no place, except when all are so.</remarks>
    public override int Find(long y)
    {
        if (y < 0)
        {
            return Count > 0 ? 0 : -1;
        }

        var first = 0;
        foreach (ref readonly var part in CollectionsMarshal.AsSpan(_parts))
        {
            var height = GetHeight(part);
            if (y < height)
            {
                if (part.Heights is null)
                {
                    return first + (int)(y / GetRunHeight(part));
                }

                foreach (var one in part.Heights.AsSpan(0, part.Count))
                {
                    if (y < one)
                    {
                        break;
                    }

                    y -= one;
                    first++;
                }

                return first;
            }

            y -= height;
            first += part.Count;
        }

        return Count - 1;
    }

    /// <inheritdoc/>
    public override void Measured(ItemRow row, int index, int height) => Set(index, height);

    /// <inheritdoc/>
    public override void SetKnown(int index, int height) => Set(index, height);

    /// <inheritdoc/>
    public override void StartFrom(ItemLayout other, ReadOnlySpan<ItemRow> rows)
    {
        foreach (var row in rows)
        {
            var index = row.Bind.Index.Peek();
            Set(index, other.GetHeight(index));
        }
    }

    /// <summary>Says how high an item is.</summary>
    /// <returns>Whether it is another height than before.</returns>
    public bool Set(int index, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        var at = FindPart(index, out var inside);
        ref var part = ref CollectionsMarshal.AsSpan(_parts)[at];
        if (part.Heights is { } heights)
        {
            var old = heights[inside];
            heights[inside] = height;
            part.Total += height - old;
            _knownTotal += height - old;
            return old != height;
        }

        var last = GetRunHeight(part);
        if (part.IsKnown && last == height)
        {
            return false;
        }

        _knownTotal += height - (part.IsKnown ? last : 0);
        _knownCount += part.IsKnown ? 0 : 1;
        TakeOut(at, inside);
        PutIn(at, inside, height);
        return last != height;
    }

    /// <summary>Makes room for items that nobody has measured.</summary>
    public override void Insert(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)Count, nameof(index));
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0)
        {
            return;
        }

        checked
        {
            _count += count;
        }

        var at = SplitAt(index);
        if (at > 0 && !_parts[at - 1].IsKnown)
        {
            CollectionsMarshal.AsSpan(_parts)[at - 1].Count += count;
        }
        else if (at < _parts.Count && !_parts[at].IsKnown)
        {
            CollectionsMarshal.AsSpan(_parts)[at].Count += count;
        }
        else
        {
            _parts.Insert(at, new Part { Count = count });
        }
    }

    /// <summary>Makes room for items that all have the same height, such as 0 for those that are hidden.</summary>
    public void Insert(int index, int count, int height)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)index, (uint)Count, nameof(index));
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        if (count == 0)
        {
            return;
        }

        checked
        {
            _count += count;
        }

        _knownCount += count;
        _knownTotal += (long)count * height;
        var at = SplitAt(index);
        _parts.Insert(at, new Part { Count = count, IsKnown = true, Height = height });
        Join(at + 1);
        Join(at);
    }

    /// <summary>Forgets items.</summary>
    public override void Remove(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Count - index);
        if (count == 0)
        {
            return;
        }

        // Only one block is copied when a few go out of it, which is what happens all the time.
        var at = FindPart(index, out var inside);
        ref var part = ref CollectionsMarshal.AsSpan(_parts)[at];
        if (part.Count > count && inside + count <= part.Count)
        {
            Forget(ref part, inside, count);
        }
        else
        {
            var first = SplitAt(index);
            var end = SplitAt(index + count);
            foreach (ref var gone in CollectionsMarshal.AsSpan(_parts)[first..end])
            {
                _knownCount -= gone.IsKnown ? gone.Count : 0;
                _knownTotal -= gone.IsKnown ? GetHeight(gone) : 0;
            }

            _parts.RemoveRange(first, end - first);
            Join(first);
        }

        _count -= count;
        _estimateCount = Math.Min(_estimateCount, _knownCount);
    }

    private void Forget(ref Part part, int inside, int count)
    {
        if (part.Heights is { } heights)
        {
            var total = 0L;
            foreach (var height in heights.AsSpan(inside, count))
            {
                total += height;
            }

            heights.AsSpan(inside + count, part.Count - inside - count).CopyTo(heights.AsSpan(inside));
            part.Total -= total;
            _knownTotal -= total;
            _knownCount -= count;
        }
        else if (part.IsKnown)
        {
            _knownTotal -= (long)count * part.Height;
            _knownCount -= count;
        }

        part.Count -= count;
    }

    /// <summary>Takes one item out of a run, which can become two runs or none. The number of items is one less until <see cref="PutIn"/>.</summary>
    private void TakeOut(int at, int inside)
    {
        ref var part = ref CollectionsMarshal.AsSpan(_parts)[at];
        var after = part.Count - inside - 1;
        if (inside > 0 && after > 0)
        {
            part.Count = inside;
            _parts.Insert(at + 1, part with { Count = after });
        }
        else if (--part.Count == 0)
        {
            _parts.RemoveAt(at);
        }
    }

    /// <summary>Puts an item with a height where <see cref="TakeOut"/> has taken one out.</summary>
    /// <param name="at">The run that it was in.</param>
    /// <param name="inside">Its place in it.</param>
    /// <param name="height">The height.</param>
    private void PutIn(int at, int inside, int height)
    {
        // It stands between these two now.
        var next = inside > 0 ? at + 1 : at;
        var parts = CollectionsMarshal.AsSpan(_parts);
        if (next > 0 && parts[next - 1] is { IsKnown: true } before)
        {
            if (before.Heights is null && before.Height == height)
            {
                parts[next - 1].Count++;
                Join(next);
                return;
            }

            if (before.Heights is not null && before.Count < BlockSize)
            {
                Add(ref parts[next - 1], before.Count, height);
                return;
            }
        }

        if (next < parts.Length && parts[next] is { IsKnown: true } after)
        {
            if (after.Heights is null && after.Height == height)
            {
                parts[next].Count++;
                return;
            }

            if (after.Heights is not null && after.Count < BlockSize)
            {
                Add(ref parts[next], 0, height);
                return;
            }
        }

        // A single run of a known height that ends here and is short becomes a block, so that many of them do not stay.
        if (next > 0 && parts[next - 1] is { IsKnown: true, Heights: null, Count: < BlockSize / 8 } run)
        {
            var heights = new int[BlockSize];
            heights.AsSpan(0, run.Count).Fill(run.Height);
            heights[run.Count] = height;
            parts[next - 1] = new Part { Count = run.Count + 1, IsKnown = true, Heights = heights, Total = GetHeight(run) + height };
            return;
        }

        _parts.Insert(next, new Part { Count = 1, IsKnown = true, Height = height });
    }

    private static void Add(ref Part block, int inside, int height)
    {
        var heights = block.Heights!;
        heights.AsSpan(inside, block.Count - inside).CopyTo(heights.AsSpan(inside + 1));
        heights[inside] = height;
        block.Count++;
        block.Total += height;
    }

    /// <summary>Makes one run of two neighbors when they are of one kind.</summary>
    /// <param name="at">The second one.</param>
    private void Join(int at)
    {
        if (at <= 0 || at >= _parts.Count)
        {
            return;
        }

        var parts = CollectionsMarshal.AsSpan(_parts);
        ref var first = ref parts[at - 1];
        ref var second = ref parts[at];
        if (first.IsKnown != second.IsKnown || (first.Heights is null) != (second.Heights is null))
        {
            return;
        }

        if (first.Heights is { } heights)
        {
            if (first.Count + second.Count > BlockSize)
            {
                return;
            }

            second.Heights.AsSpan(0, second.Count).CopyTo(heights.AsSpan(first.Count));
            first.Total += second.Total;
        }
        else if (first.IsKnown && first.Height != second.Height)
        {
            return;
        }

        first.Count += second.Count;
        _parts.RemoveAt(at);
    }

    /// <summary>Makes sure that a part begins at an item.</summary>
    /// <returns>The part.</returns>
    private int SplitAt(int index)
    {
        var first = 0;
        for (var i = 0; i < _parts.Count; i++)
        {
            if (first == index)
            {
                return i;
            }

            var part = _parts[i];
            if (index < first + part.Count)
            {
                var inside = index - first;
                var rest = part with { Count = part.Count - inside };
                part.Count = inside;
                if (part.Heights is { } heights)
                {
                    rest.Heights = new int[BlockSize];
                    heights.AsSpan(inside, rest.Count).CopyTo(rest.Heights);
                    rest.Total = 0;
                    foreach (var height in rest.Heights.AsSpan(0, rest.Count))
                    {
                        rest.Total += height;
                    }

                    part.Total -= rest.Total;
                }

                _parts[i] = part;
                _parts.Insert(i + 1, rest);
                return i + 1;
            }

            first += part.Count;
        }

        return _parts.Count;
    }

    private int FindPart(int index, out int inside)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Count, nameof(index));
        var parts = CollectionsMarshal.AsSpan(_parts);
        var at = 0;
        while (index >= parts[at].Count)
        {
            index -= parts[at++].Count;
        }

        inside = index;
        return at;
    }

    private int GetRunHeight(in Part part) => part.IsKnown ? part.Height : Estimate;

    private long GetHeight(in Part part) => part.Heights is null ? (long)part.Count * GetRunHeight(part) : part.Total;

    /// <summary>A run of items with one height or without a known one, or a block of items with different heights.</summary>
    private struct Part
    {
        public int Count;

        public bool IsKnown;

        /// <summary>The height of each item of a run.</summary>
        public int Height;

        /// <summary>The heights of a block, or <see langword="null"/> for a run. It has room for <see cref="BlockSize"/>.</summary>
        public int[]? Heights;

        /// <summary>The height of a block.</summary>
        public long Total;
    }
}
