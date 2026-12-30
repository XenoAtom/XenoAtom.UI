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

    // So many of the smallest ones always stay. They need little memory, and their number changes much from frame to frame.
    private const int MinSmallCount = 16;

    // About a second of a window that changes in each frame.
    private const int ScenesOfPeak = 64;

    // A state cuts a picture into up to five, so the next one that is the same can be some places further.
    private const int MaxSkipped = 8;

    private readonly SizeClass[] _classes = new SizeClass[ClassCount];

    // What the group that is recorded had before, and the first one of it that can come next.
    private UnsafeList<Segment> _last = new();
    private int _nextLast;

    // Since the last count of what was in use together.
    private int _scenes;

    public SegmentPool()
    {
        foreach (ref var sizeClass in _classes.AsSpan())
        {
            sizeClass.Free = new UnsafeList<Segment>();
        }
    }

    /// <summary>Gets the bytes of the segments that are in use. What is recorded now counts when it is finished.</summary>
    public long UsedSize { get; private set; }

    /// <summary>Gets the bytes of the segments that wait here.</summary>
    public long FreeSize { get; private set; }

    /// <summary>Gets the largest free segment, for a picture of any size. The caller gives it to <see cref="Fit"/> after the recording, and releases what it gets there.</summary>
    public Segment Rent() => TakeAtMost(ClassCount - 1, 0) ?? Create();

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
            Keep(segment);
            return segment;
        }

        // One that was smaller grows, which takes less than a new one.
        var fitting = TakeAtMost(needed + MaxWaste, 0) ?? Create();
        fitting.CopyFrom(segment);
        SetRoom(fitting, used);
        Keep(fitting);
        segment.Release();
        return fitting;
    }

    /// <summary>A finished picture stays in a segment. One that was only rented for a recording is the largest one, and is no reason to keep it.</summary>
    private void Keep(Segment segment)
    {
        ref var sizeClass = ref _classes[GetClass(segment.Room)];
        sizeClass.Peak = Math.Max(sizeClass.Peak, sizeClass.Used);
    }

    /// <summary>Keeps a segment that a group had until <see cref="EndGroup"/>, so that <see cref="Share"/> finds it.</summary>
    public void AddLast(Segment segment)
    {
        segment.AddUse();
        _last.Add(segment);
    }

    /// <summary>
    /// Finds the last picture that is the same as a finished one. When one visual of a group changes, most pictures of the group stay the same, and each scene that
    /// is still in use would keep a copy of them.
    /// </summary>
    /// <param name="segment">The segment, which nobody else has yet. It is released when it is not needed.</param>
    /// <returns>The segment with the picture. When there is no other one, it fits like one of <see cref="Fit"/>.</returns>
    public Segment Share(Segment segment)
    {
        var end = Math.Min(_last.Count, _nextLast + MaxSkipped);
        for (var i = _nextLast; i < end; i++)
        {
            var last = _last[i];
            if (last.HasSameContent(segment))
            {
                _nextLast = i + 1;
                last.AddUse();
                SetRoom(segment, segment.RecordedBytes);
                segment.Release();
                return last;
            }
        }

        return Fit(segment);
    }

    /// <summary>The group is recorded.</summary>
    public void EndGroup()
    {
        foreach (var segment in _last.AsSpan())
        {
            segment.Release();
        }

        _last.Clear();
        _nextLast = 0;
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
        ref var sizeClass = ref _classes[GetClass(segment.Room)];
        sizeClass.Used--;
        sizeClass.Free.Push(segment);
        GiveBack();
    }

    /// <summary>The window has made a scene. After some of them, what was in use long ago does not count any more.</summary>
    public void EndScene()
    {
        if (++_scenes < ScenesOfPeak)
        {
            return;
        }

        _scenes = 0;
        foreach (ref var sizeClass in _classes.AsSpan())
        {
            (sizeClass.LastPeak, sizeClass.Peak) = (sizeClass.Peak, sizeClass.Used);
        }

        GiveBack();
    }

    /// <summary>
    /// Leaves to the garbage collector what is not needed again soon, the largest first: a window that was full of text once must not keep its memory.
    /// </summary>
    /// <remarks>
    /// As much as is in use can always be needed again, such as for another theme. And so can what was in use together in the last scenes: the groups and several scenes have pictures at the
    /// same time. When all pictures change in some frames, there are three or four times as many as in a window at rest, and the next such frames need them again. This counts for each
    /// size alone, so that the small pictures of the frames between do not take the place of large ones. One more of the largest size stays for a recording, which finds out only at its
    /// end that its picture is there already.
    /// </remarks>
    private void GiveBack()
    {
        var most = Math.Max(MinFreeSize, UsedSize);
        var forRecording = 1;
        for (var i = ClassCount - 1; i >= 0 && FreeSize > most;)
        {
            ref var sizeClass = ref _classes[i];
            var needed = Math.Max(sizeClass.Peak, sizeClass.LastPeak);
            if (needed > 0)
            {
                needed += forRecording;
            }

            if (sizeClass.Free.Count <= Math.Max(i == 0 ? MinSmallCount : 0, needed - sizeClass.Used))
            {
                forRecording = needed > 0 ? 0 : forRecording;
                i--;
                continue;
            }

            FreeSize -= EmptySize + sizeClass.Free.Pop().Room;
        }
    }

    /// <summary>Takes the largest segment of some classes.</summary>
    private Segment? TakeAtMost(int largest, int smallest)
    {
        for (var i = Math.Min(largest, ClassCount - 1); i >= smallest; i--)
        {
            ref var sizeClass = ref _classes[i];
            if (sizeClass.Free.Count > 0)
            {
                var segment = sizeClass.Free.Pop();
                segment.AddUse();
                sizeClass.Used++;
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
        _classes[0].Used++;
        UsedSize += EmptySize;
        return segment;
    }

    /// <summary>A segment that is in use has held so many bytes.</summary>
    private void SetRoom(Segment segment, long used)
    {
        if (used > segment.Room)
        {
            UsedSize += used - segment.Room;
            _classes[GetClass(segment.Room)].Used--;
            _classes[GetClass(used)].Used++;
            segment.Room = used;
        }
    }

    private static int GetClass(long bytes) => bytes < MinClassSize ? 0 : Math.Min(BitOperations.Log2((ulong)bytes / MinClassSize) + 1, ClassCount - 1);

    /// <summary>The segments that have about the same room.</summary>
    private struct SizeClass
    {
        public UnsafeList<Segment> Free;

        public int Used;

        // The most that finished pictures had in use at the same time: since the last count of the scenes, and in the scenes before it.
        public int Peak;
        public int LastPeak;
    }
}
