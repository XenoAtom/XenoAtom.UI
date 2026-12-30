// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;

namespace XenoAtom.UI.Mcp.Recordings;

/// <summary>The frames of one window that the inspector has seen, the oldest one first. Their parts come one by one, and in any order.</summary>
internal sealed class FrameHistory(string window)
{
    /// <summary>The largest number of frames, also in a recording. That is almost half an hour in which something always moves.</summary>
    public const int MaxFrames = 100_000;

    // More are never between the window thread and the display.
    private const int MostInFlight = 6;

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

    // For each frame how much rest was taken out before it, the latest end of it and of all before it, and the earliest start of it and of all after it. A
    // frame can end after the next one, and the UI thread can have begun with it before others.
    private readonly List<(long Shift, long End, long Start)> _places = [];
    private int _firstMoved = int.MaxValue;
    private readonly State<int> _version = new(0);
    private readonly State<double?> _lastTime = new(null);
    private long _removed;
    private long _lastScene;
    private bool _tellsGpuTimes;
    private bool _tellsShownTimes;

    /// <summary>Gets the time of the first frame, from which the others are counted.</summary>
    public long Origin { get; private set; }

    /// <summary>Gets the number of frames that were late.</summary>
    public int LateCount { get; private set; }

    /// <summary>Gets the node of the window.</summary>
    public string Window => window;

    /// <summary>Gets or sets the time at the right side of the time line, without rests, or <see langword="null"/> while the newest frame is there.</summary>
    public double? LastTime
    {
        get => _lastTime.Value;
        set => _lastTime.Value = value;
    }

    /// <summary>Gets the number of scenes that can still get a frame.</summary>
    public int WaitingScenes => _scenes.Count;

    public BindableList<FrameRecord> Frames { get; } = [];

    /// <summary>Gets a number that is another one after each change.</summary>
    public int Version => _version.Value;

    /// <summary>Gets the time of the last answer, or 0 for a recording.</summary>
    public long Now { get; private set; }

    /// <summary>Gets where the next call goes on.</summary>
    public FrameQuery Next { get; private set; } = new(window);

    /// <summary>Gets whether the app had already forgotten some frames when somebody asked for them.</summary>
    public bool HasLost { get; private set; }

    /// <summary>Gets whether a time of one of the last frames is still to come.</summary>
    public bool IsWaiting
    {
        get
        {
            // Some computers never tell a time. After a few frames without one nobody waits for it.
            var isNew = Frames.Count + _removed <= 1;
            for (var i = Frames.Count - 1; i >= Math.Max(0, Frames.Count - MostInFlight); i--)
            {
                if (Frames[i] is { Frame.IsShown: true } frame && ((frame.GpuTime is null && (isNew || _tellsGpuTimes)) || (frame.ShownTime is null && (isNew || _tellsShownTimes))))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Adds what the app has told.</summary>
    public void Add(FramePage page)
    {
        HasLost |= page.HasLost && Frames.Count > 0;

        // Of two answers that were on their way together, the later one can be the older one.
        Now = Math.Max(Now, page.Now);
        Next = new FrameQuery(window, Math.Max(Next.Scenes, page.NextScenes), Math.Max(Next.Frames, page.NextFrames), Math.Max(Next.GpuTimes, page.NextGpuTimes), Math.Max(Next.ShownTimes, page.NextShownTimes));
        foreach (var scene in page.Scenes)
        {
            _scenes[scene.Scene] = scene;
        }

        foreach (var frame in page.Frames)
        {
            AddFrame(frame);
        }

        AddScenes(page.Scenes);
        _tellsGpuTimes |= page.GpuTimes.Count > 0;
        _tellsShownTimes |= page.ShownTimes.Count > 0;
        SetTimes(page.GpuTimes, _gpuTimes, static (record, time) => record with { GpuTime = time });
        SetTimes(page.ShownTimes, _shownTimes, static (record, time) => record with { ShownTime = time });
        SetPlaces();
        while (Frames.Count > MaxFrames)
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
    public long GetPlace(int index, long time) => time - _places[index].Shift;

    /// <summary>Finds the first frame that ends after a place.</summary>
    public int FindFirst(double place)
    {
        var (start, end) = (0, Frames.Count);
        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = _places[middle].End < place ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    /// <summary>Gets the earliest place at which a frame or one after it starts.</summary>
    public long GetFirstStart(int index) => _places[index].Start;

    /// <summary>Gets the place at which the last frame ends, which is not always the newest one.</summary>
    public long LastEnd => _places[^1].End;

    /// <summary>Gets whether something rested for a long time before a frame.</summary>
    public bool IsAfterRest(int index) => index > 0 && _places[index].Shift != _places[index - 1].Shift;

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
            frame.IsOfPopup ? null : _scenes.GetValueOrDefault(frame.Scene),
            isFirst,
            _gpuTimes.Remove(frame.Frame, out var gpuTime) ? gpuTime : null,
            _shownTimes.Remove(frame.Frame, out var shownTime) ? shownTime : null);
        LateCount += record.IsLate ? 1 : 0;
        _numbers[frame.Frame] = _removed + Frames.Count;
        _firstMoved = Math.Min(_firstMoved, Frames.Count);
        Frames.Add(record);
    }

    /// <summary>Gives the frames their scenes: a scene can come after its first frame.</summary>
    private void AddScenes(IReadOnlyList<SceneInfo> scenes)
    {
        for (var i = Frames.Count - 1; scenes.Count > 0 && i >= 0 && (Frames[i].Frame.IsOfPopup || Frames[i].Frame.Scene >= scenes[0].Scene); i--)
        {
            if (Frames[i] is { Scene: null, Frame.IsOfPopup: false } record && _scenes.TryGetValue(record.Frame.Scene, out var scene))
            {
                Set(i, record with { Scene = scene });
            }
        }

        // The ones before the last one with a frame will not get another. A hidden window has only scenes.
        var oldest = _scenes.Count > MaxFrames ? _scenes.Keys.Max() : _lastScene;
        foreach (var scene in _scenes.Keys)
        {
            if (scene < oldest)
            {
                _scenes.Remove(scene);
            }
        }
    }

    private void Set(int index, FrameRecord record)
    {
        LateCount += (record.IsLate ? 1 : 0) - (Frames[index].IsLate ? 1 : 0);
        Frames[index] = record;
        _firstMoved = Math.Min(_firstMoved, index);
    }

    /// <summary>Finds the places of the frames from the first one that is new or has another time.</summary>
    private void SetPlaces()
    {
        for (var i = _firstMoved; i < Frames.Count; i++)
        {
            var record = Frames[i];
            var (shift, end) = (0L, long.MinValue);
            if (i > 0)
            {
                (shift, end, _) = _places[i - 1];
                var rest = record.Start - shift - end;
                shift += rest > LongestRest ? rest - Gap : 0;
            }
            else if (_removed == 0)
            {
                Origin = record.Start;
            }
            else
            {
                shift = _places[0].Shift;
            }

            var place = (shift, Math.Max(end, record.End - shift), record.Start - shift);
            if (i < _places.Count)
            {
                _places[i] = place;
            }
            else
            {
                _places.Add(place);
            }
        }

        var first = long.MaxValue;
        for (var i = Frames.Count - 1; i >= 0; i--)
        {
            var (shift, end, start) = _places[i];
            first = Math.Min(first, start);
            if (i < _firstMoved && start == first)
            {
                break;
            }

            _places[i] = (shift, end, first);
        }

        _firstMoved = int.MaxValue;
    }

    private void SetTimes(IReadOnlyList<FrameTime> times, Dictionary<long, long> waiting, Func<FrameRecord, long, FrameRecord> set)
    {
        foreach (var time in times)
        {
            if (IndexOf(time.Frame) is >= 0 and var index)
            {
                Set(index, set(Frames[index], time.Time));
            }
            else
            {
                if (waiting.Count >= MaxFrames)
                {
                    // Their frames were lost.
                    waiting.Clear();
                }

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
        }

        _places.RemoveRange(0, Chunk);
        _removed += Chunk;
        Frames.Clear();
        Frames.AddRange(rest);
    }
}
