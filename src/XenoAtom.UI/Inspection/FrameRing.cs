// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Inspection;

/// <summary>The last entries that one thread has written. Other threads can copy them meanwhile, and the writer never waits for them.</summary>
/// <typeparam name="T">The entry. It has no references, so a copy of one that is just written does no harm. It is thrown away.</typeparam>
internal sealed class FrameRing<T> where T : unmanaged
{
    /// <summary>The number of entries that are kept.</summary>
    public const int Capacity = 1000;

    // More than the capacity: a copy stays complete when some entries are written meanwhile. It is a power of two.
    private const int SlotCount = 1024;

    private readonly T[] _slots = new T[SlotCount];
    private long _count;

    /// <summary>Gets the number of entries that were ever added.</summary>
    public long Count => Volatile.Read(ref _count);

    /// <summary>Adds an entry. Only one thread calls this.</summary>
    public void Add(in T entry)
    {
        var count = _count;

        // Who sees a part of the new entry also sees the count of the last call, and so knows that the old entry in this slot is gone.
        Volatile.WriteBarrier();
        _slots[count & (SlotCount - 1)] = entry;
        Volatile.Write(ref _count, count + 1);
    }

    /// <summary>Copies the entries, the oldest one first. Any thread can call this.</summary>
    /// <param name="entries">Room for <see cref="Capacity"/> entries.</param>
    /// <param name="hasLost">Whether there were older ones.</param>
    /// <returns>The entries, in a part of <paramref name="entries"/>.</returns>
    public Span<T> CopyTo(Span<T> entries, out bool hasLost) => CopyTo(entries, after: 0, out _, out hasLost);

    /// <summary>Copies the entries that have come after some others, the oldest one first. Any thread can call this.</summary>
    /// <param name="entries">Room for the entries. When it is too small, the newest ones are left for the next call.</param>
    /// <param name="after">The number of entries that the caller has seen, as <paramref name="next"/> has told it. When there were never so many, it starts again.</param>
    /// <param name="next">The number for the next call.</param>
    /// <param name="hasLost">Whether there were older ones that the caller has not seen, and that are not kept any more.</param>
    /// <returns>The entries, in a part of <paramref name="entries"/>.</returns>
    public Span<T> CopyTo(Span<T> entries, long after, out long next, out bool hasLost)
    {
        var end = Volatile.Read(ref _count);
        var seen = after > end ? 0 : after;
        var start = Math.Max(seen, end - Capacity);
        end = next = Math.Min(end, start + entries.Length);
        for (var i = start; i < end; i++)
        {
            entries[(int)(i - start)] = _slots[i & (SlotCount - 1)];
        }

        // The writer can have used some slots again, and can be in the middle of the next one.
        Volatile.ReadBarrier();
        var first = Math.Min(end, Math.Max(start, Volatile.Read(ref _count) - SlotCount + 1));
        hasLost = first > seen;
        return entries[(int)(first - start)..(int)(end - start)];
    }
}
