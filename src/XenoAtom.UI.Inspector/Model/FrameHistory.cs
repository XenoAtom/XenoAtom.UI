// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Mcp;

namespace XenoAtom.UI.Inspector.Model;

/// <summary>The frames of one window that the inspector has seen, the oldest one first. Their parts come one by one, and in any order.</summary>
internal sealed class FrameHistory(string window)
{
    /// <summary>The largest number of frames, also in a recording. That is almost half an hour in which something always moves.</summary>
    public const int MaxFrames = 100_000;

    // Many leave at once, because the rest moves in memory.
    private const int Chunk = 10_000;

    /// <summary>A longer time in which nothing happens is only a gap of <see cref="Gap"/> in the time line.</summary>
    private const long LongestRest = 50_000;

    private const long Gap = 10_000;

    private readonly Dictionary<long, SceneInfo> _scenes = [];
    private readonly Dictionary<long, long> _numbers = [];

    // Times whose frame is not here yet.
    private readonly Dictionary<long, long> _gpuTimes = [];
    private readonly Dictionary<long, long> _shownTimes = [];

    // How much rest was taken out before each frame.
    private readonly List<long> _shifts = [];
    private readonly State<int> _version = new(0);
    private long _removed;
    private long _lastScene;

    /// <summary>Gets the time of the first frame, from which the others are counted.</summary>
    public long Origin { get; private set; }

    /// <summary>Gets the number of frames that were late.</summary>
    public int LateCount { get; private set; }

    /// <summary>Gets the node of the window.</summary>
    public string Window => window;

    public BindableList<FrameRecord> Frames { get; } = [];

    /// <summary>Gets a number that is another one after each change.</summary>
    public int Version => _version.Value;

    /// <summary>Gets where the next call goes on.</summary>
    public FrameQuery Next { get; private set; } = new(window);

    /// <summary>Gets whether the app had already forgotten some frames when somebody asked for them.</summary>
    public bool HasLost { get; private set; }

    /// <summary>Gets whether a time of one of the last frames is still to come.</summary>
    public bool IsWaiting
    {
        get
        {
            // When the one before has none either, this computer does not tell it.
            var count = Frames.Count;
            return count > 0 && Frames[count - 1] is { Frame.IsShown: true } last
                && ((last.GpuTime is null && (count == 1 || Frames[count - 2].GpuTime is not null)) || (last.ShownTime is null && (count == 1 || Frames[count - 2].ShownTime is not null)));
        }
    }

    /// <summary>Adds what the app has told.</summary>
    public void Add(FramePage page)
    {
        HasLost |= page.HasLost && Frames.Count > 0;
        Next = new FrameQuery(window, page.NextScenes, page.NextFrames, page.NextGpuTimes, page.NextShownTimes);
        foreach (var scene in page.Scenes)
        {
            _scenes[scene.Scene] = scene;
        }

        foreach (var frame in page.Frames)
        {
            AddFrame(frame);
        }

        // The scene of a frame can be in the page after it.
        if (page.Scenes.Count > 0)
        {
            for (var i = Frames.Count - 1; i >= 0 && Frames[i].Frame.Scene >= page.Scenes[0].Scene; i--)
            {
                if (Frames[i] is { Scene: null } record && _scenes.TryGetValue(record.Frame.Scene, out var scene))
                {
                    Frames[i] = record with { Scene = scene };
                }
            }
        }

        SetTimes(page.GpuTimes, _gpuTimes, static (record, time) => record with { GpuTime = time });
        SetTimes(page.ShownTimes, _shownTimes, static (record, time) => record with { ShownTime = time });
        if (Frames.Count > MaxFrames)
        {
            RemoveOldest();
        }

        if (page.Scenes.Count + page.Frames.Count + page.GpuTimes.Count + page.ShownTimes.Count > 0)
        {
            _version.Value++;
        }
    }

    /// <summary>Finds the index of a frame, or -1.</summary>
    public int IndexOf(long key) => _numbers.TryGetValue(key, out var number) ? (int)(number - _removed) : -1;

    /// <summary>Gets a time without the long rests before it.</summary>
    /// <param name="index">The frame to which the time belongs.</param>
    /// <param name="time">The time.</param>
    public long GetPlace(int index, long time) => time - _shifts[index];

    /// <summary>Finds the first frame that ends after a place.</summary>
    public int FindFirst(double place)
    {
        var (start, end) = (0, Frames.Count);
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = GetPlace(middle, Frames[middle].End) < place ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    /// <summary>Gets whether something rested for a long time before a frame.</summary>
    public bool IsAfterRest(int index) => index > 0 && _shifts[index] != _shifts[index - 1];

    private void AddFrame(FrameInfo frame)
    {
        if (_numbers.ContainsKey(frame.Frame))
        {
            // Two calls were on their way at the same time, such as when somebody saves a recording.
            return;
        }

        // A popup with a window of its own has another count of scenes in the same list, so each frame says what is new in it.
        var isFirst = !frame.IsOfPopup && frame.Scene != _lastScene;
        if (isFirst)
        {
            _lastScene = frame.Scene;
        }

        var record = new FrameRecord(
            frame,
            _scenes.GetValueOrDefault(frame.Scene),
            isFirst,
            _gpuTimes.Remove(frame.Frame, out var gpuTime) ? gpuTime : null,
            _shownTimes.Remove(frame.Frame, out var shownTime) ? shownTime : null);
        var shift = 0L;
        if (Frames.Count > 0)
        {
            var rest = record.Start - Frames[^1].End;
            shift = _shifts[^1] + (rest > LongestRest ? rest - Gap : 0);
        }

        if (Frames.Count + _removed == 0)
        {
            Origin = record.Start;
        }

        LateCount += record.IsLate ? 1 : 0;
        _numbers[frame.Frame] = _removed + Frames.Count;
        _shifts.Add(shift);
        Frames.Add(record);
    }

    private void SetTimes(IReadOnlyList<FrameTime> times, Dictionary<long, long> waiting, Func<FrameRecord, long, FrameRecord> set)
    {
        foreach (var time in times)
        {
            if (IndexOf(time.Frame) is >= 0 and var index)
            {
                var (before, after) = (Frames[index], set(Frames[index], time.Time));
                LateCount += (after.IsLate ? 1 : 0) - (before.IsLate ? 1 : 0);
                Frames[index] = after;
            }
            else if (waiting.Count < MaxFrames)
            {
                waiting[time.Frame] = time.Time;
            }
        }
    }

    private void RemoveOldest()
    {
        var rest = Frames.Skip(Chunk).ToArray();
        foreach (var record in Frames.Take(Chunk))
        {
            _numbers.Remove(record.Key);
            LateCount -= record.IsLate ? 1 : 0;
            if (record.Frame.Scene < rest[0].Frame.Scene)
            {
                _scenes.Remove(record.Frame.Scene);
            }
        }

        // The times of frames that never came are as old.
        _gpuTimes.Clear();
        _shownTimes.Clear();
        _shifts.RemoveRange(0, Chunk);
        _removed += Chunk;
        Frames.Clear();
        Frames.AddRange(rest);
    }
}
