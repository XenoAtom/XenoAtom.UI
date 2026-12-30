// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Numerics;
using XenoAtom.Collections;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// Segments that can be used again, sorted by the room that they have. A recorder keeps the memory of the largest picture that it has held, so a small picture
/// must not stay in one that had a large one. Only the UI thread uses it.
/// </summary>
internal sealed class SegmentPool
{
    /// <summary>The bytes of a segment without a picture, about.</summary>
    private const int EmptySize = 1536;

    // The first class has segments that have held less than this, and each next one those with up to twice as much.
    private const int MinClassSize = 1024;
    private const int ClassCount = 20;

    // A picture can stay in a segment that is so many classes too large.
    private const int MaxWaste = 2;
    private const long MinFreeSize = 64 * 1024;

    private readonly UnsafeList<Segment>[] _free = new UnsafeList<Segment>[ClassCount];

    public SegmentPool()
    {
        foreach (ref var segments in _free.AsSpan())
        {
            segments = new UnsafeList<Segment>();
        }
    }

    /// <summary>Gets the bytes of the segments that are in use. What is recorded now counts when it is finished.</summary>
    public long UsedSize { get; private set; }

    /// <summary>Gets the bytes of the segments that wait here.</summary>
    public long FreeSize { get; private set; }

    /// <summary>Gets the largest free segment, for a picture of any size. The caller gives it to <see cref="Fit"/> after the recording, and releases what it gets there.</summary>
    public Segment Rent() => TakeAtMost(ClassCount - 1, 0) ?? Create();

    /// <summary>
    /// Gets an empty segment for a picture that needs about so much room. It is not much larger, so that <see cref="Fit"/> seldom has to move the picture. When a
    /// guess is too small, the segment grows, and the pool gives up a large one later: the same mistake each time allocates each time.
    /// </summary>
    /// <param name="bytes">The bytes that the picture may need, or 0 for a small one.</param>
    public Segment Rent(long bytes) => TakeAtMost(GetClass(bytes) + MaxWaste, 0) ?? Create();

    /// <summary>Moves a finished picture into another segment when its own has much more room than it needs.</summary>
    /// <param name="segment">The segment, which nobody else has yet.</param>
    /// <returns>The segment with the picture.</returns>
    public Segment Fit(Segment segment)
    {
        var used = segment.RecordedBytes;
        SetRoom(segment, used);
        var needed = GetClass(used);
        if (GetClass(segment.Room) <= needed + MaxWaste)
        {
            return segment;
        }

        var fitting = TakeAtMost(needed + MaxWaste, needed) ?? Create();
        fitting.CopyFrom(segment);
        SetRoom(fitting, used);
        segment.Release();
        return fitting;
    }

    /// <summary>Takes back an empty segment.</summary>
    /// <param name="segment">The segment.</param>
    /// <param name="used">The bytes that it held.</param>
    public void Return(Segment segment, long used)
    {
        SetRoom(segment, used);
        var size = EmptySize + segment.Room;
        UsedSize -= size;
        FreeSize += size;
        _free[GetClass(segment.Room)].Push(segment);

        // As much as is in use can all be needed again, such as for another theme. More is left to the garbage collector, the largest first: a window that was
        // full of text once must not keep its memory.
        for (var i = ClassCount - 1; i >= 0 && FreeSize > Math.Max(MinFreeSize, UsedSize);)
        {
            if (_free[i].Count == 0)
            {
                i--;
                continue;
            }

            FreeSize -= EmptySize + _free[i].Pop().Room;
        }
    }

    /// <summary>Takes the largest segment of some classes.</summary>
    private Segment? TakeAtMost(int largest, int smallest)
    {
        for (var i = Math.Min(largest, ClassCount - 1); i >= smallest; i--)
        {
            if (_free[i].Count > 0)
            {
                var segment = _free[i].Pop();
                segment.AddUse();
                FreeSize -= EmptySize + segment.Room;
                UsedSize += EmptySize + segment.Room;
                return segment;
            }
        }

        return null;
    }

    private Segment Create()
    {
        var segment = new Segment(this);
        segment.AddUse();
        UsedSize += EmptySize;
        return segment;
    }

    /// <summary>A segment that is in use has held so many bytes.</summary>
    private void SetRoom(Segment segment, long used)
    {
        if (used > segment.Room)
        {
            UsedSize += used - segment.Room;
            segment.Room = used;
        }
    }

    private static int GetClass(long bytes) => bytes < MinClassSize ? 0 : Math.Min(BitOperations.Log2((ulong)bytes / MinClassSize) + 1, ClassCount - 1);
}
