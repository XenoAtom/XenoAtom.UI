// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;
using System.Diagnostics;
using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Inspection;

/// <summary>Writes down what each frame of an application costs, while somebody listens. It keeps the last 1,000 scenes and frames of each window.</summary>
/// <remarks>
/// <code>
/// var frames = AppInspector.Get(app).Frames;
/// using var listening = frames.Listen();
/// // Later, on any thread:
/// FrameStatistics last = frames.GetStatistics(window, TimeSpan.FromSeconds(2));
/// Console.WriteLine($"{last.Frames} frames, 99 of 100 in {last.FrameTime.P99.TotalMilliseconds} ms");
/// </code>
/// <para>
/// The UI thread writes one entry for each scene that it makes, and the window thread one for each frame that it draws. Neither waits for the other one
/// or for a reader, and neither allocates memory.
/// </para>
/// </remarks>
public sealed class FrameLog
{
    private readonly Application _application;
    private Recorder? _recorder;
    private int _listeners;

    /// <summary>Creates the log of an application. There is one for each.</summary>
    internal FrameLog(Application application) => _application = application;

    /// <summary>Starts the log, unless somebody listens already.</summary>
    /// <returns>Dispose it on the UI thread to stop listening. The last one ends the log and frees its memory.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the application has ended.</exception>
    public IDisposable Listen()
    {
        _application.Dispatcher.VerifyAccess();
        if (_listeners++ == 0)
        {
            Debug.Assert(_application.Frames is null, "An application has one log.");
            _recorder = new Recorder(_application);
            _application.Frames = _recorder;
            foreach (var window in _application.Windows)
            {
                window.Frames = _recorder.Open(window);
            }
        }

        return new Listener(this);
    }

    /// <summary>Calculates what the scenes and frames of a window have cost. Any thread can call this.</summary>
    /// <param name="window">The window.</param>
    /// <param name="span">How far to look back from now. A scene or a frame counts when it was finished in this time.</param>
    /// <returns>The statistics. They know at most the last 1,000 scenes and the last 1,000 frames since the start of the log.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Nobody listens, or the window is not open in this application.</exception>
    public FrameStatistics GetStatistics(Window window, TimeSpan span)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(span, TimeSpan.Zero);
        if (window.Frames is not WindowRecorder recorder || !ReferenceEquals(recorder.Application, _application))
        {
            throw new InvalidOperationException($"There are no statistics of {window}. Call {nameof(Listen)} first, while the window is open.");
        }

        return recorder.GetStatistics(span);
    }

    /// <summary>Copies the times of the last frames of a window that were shown.</summary>
    /// <param name="window">The window.</param>
    /// <param name="span">How far to look back from now.</param>
    /// <param name="times">Room for the times.</param>
    /// <returns>How many there are. The newest one is the last.</returns>
    internal int CopyFrameTimes(Window window, TimeSpan span, Span<TimeSpan> times) => window.Frames is WindowRecorder recorder ? recorder.CopyFrameTimes(span, times) : 0;

    /// <summary>Gets the number of frames of a window since the start of the log.</summary>
    internal long GetFrameCount(Window window) => window.Frames is WindowRecorder recorder ? recorder.FrameCount : 0;

    /// <summary>Starts to listen also for a window that is about to open, and which the application does not know yet.</summary>
    internal IDisposable ListenTo(Window window)
    {
        var listening = Listen();
        window.Frames ??= _recorder!.Open(window);
        return listening;
    }

    private void Leave()
    {
        // After the end of the application no thread writes any more, so each one can come here.
        _application.Loop.Dispatcher?.VerifyAccess();
        if (Interlocked.Decrement(ref _listeners) > 0)
        {
            return;
        }

        _recorder = null;
        _application.Frames = null;
        foreach (var window in _application.Windows)
        {
            window.Frames = null;
        }
    }

    /// <summary>What the UI thread did for a scene. Times are those of the clock.</summary>
    private readonly record struct SceneEntry(
        long Scene, long End, TimeSpan Time, TimeSpan MeasureTime, TimeSpan ArrangeTime, TimeSpan RecordTime, int Rounds, int Measured, int Arranged, int RecordedGroups, int Groups, long AllocatedBytes);

    /// <summary>What the window thread did for a frame.</summary>
    private readonly record struct FrameEntry(long Scene, long End, TimeSpan DrawTime, TimeSpan PresentTime, TimeSpan Interval, long AllocatedBytes, bool IsShown);

    private sealed class Listener(FrameLog log) : IDisposable
    {
        private FrameLog? _log = log;

        public void Dispose()
        {
            // After the end of the application each thread can come here.
            Interlocked.Exchange(ref _log, null)?.Leave();
        }
    }

    private sealed class Recorder(Application application) : FrameRecorder
    {
        public Application Application => application;

        // One clock for the whole log, so that all its times can be compared.
        public TimeProvider Clock { get; } = application.TimeProvider;

        public override WindowFrameRecorder Open(Window window) => new WindowRecorder(this, window.View!);
    }

    private sealed class WindowRecorder(Recorder owner, WindowView view) : WindowFrameRecorder(view)
    {
        private Action? _frameCame;

        private readonly FrameRing<SceneEntry> _scenes = new();
        private readonly FrameRing<FrameEntry> _frames = new();

        // Of the UI thread, for the scene that it makes.
        private int _rounds;
        private int _measured;
        private int _arranged;
        private int _recorded;
        private int _groups;
        private bool _hasArranged;

        // Whether its runs were seen from their start to their end.
        private bool _hasUpdate;
        private long _updateStart;
        private TimeSpan _updateTime;
        private long _allocatedBeforeUpdate;

        // What runs, since when, and how long each step took until now.
        private Step _step;
        private long _stepStart;
        private TimeSpan _measureTime;
        private TimeSpan _arrangeTime;
        private TimeSpan _recordTime;

        // All since the start. The UI thread writes it, and each thread reads it.
        private readonly Lock _allLock = new();
        private UpdateStatistics _allUpdates;
        private long _allScenes;
        private long _lastScene;

        // Of the window thread, for the frame that it draws.
        private long _scene;
        private long _drawStart;
        private long _presentStart;
        private long _allocatedBefore;
        private TimeSpan _interval;
        private bool _isOfOverlay;

        public Application Application => owner.Application;

        public override void BeginUpdate()
        {
            (_rounds, _measured, _arranged, _recorded, _groups) = (0, 0, 0, 0, 0);
            (_hasArranged, _hasUpdate) = (false, false);
            _allocatedBeforeUpdate = GC.GetAllocatedBytesForCurrentThread();
            _updateStart = _stepStart = owner.Clock.GetTimestamp();
            _step = Step.Other;
            (_measureTime, _arrangeTime, _recordTime) = (default, default, default);
        }

        public override void EndUpdate()
        {
            Enter(Step.Other);
            _updateTime = owner.Clock.GetElapsedTime(_updateStart, _stepStart);
            _hasUpdate = true;
            AddToAll(new SceneEntry(_lastScene, 0, _updateTime, _measureTime, _arrangeTime, _recordTime, _rounds, _measured, _arranged, _recorded, 0, GC.GetAllocatedBytesForCurrentThread() - _allocatedBeforeUpdate), scenes: 0);
        }

        public override void Measured(bool isAsked)
        {
            Enter(Step.Measure);
            if (_rounds == 0 || _hasArranged && !isAsked)
            {
                _rounds++;
                _hasArranged = false;
            }

            _measured++;
        }

        public override void Arranged(Visual visual)
        {
            Enter(Step.Arrange);
            _rounds = Math.Max(_rounds, 1);
            _hasArranged = true;

            // This also runs after each measure of a visual that has nothing in it, and then nothing gets a place.
            _arranged += visual.UntrackedChildren.IsEmpty ? 0 : 1;
        }

        public override void Recorded()
        {
            Enter(Step.Record);
            _recorded++;
        }

        public override void Added() => _groups++;

        public override void Published(long scene)
        {
            if (!_hasUpdate)
            {
                // Somebody has begun to listen in the middle of this frame.
                return;
            }

            // The update itself is counted already.
            _lastScene = scene;
            AddToAll(new SceneEntry(scene, 0, default, default, default, default, 0, 0, 0, 0, Math.Max(0, _groups - _recorded), 0), scenes: 1);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - _allocatedBeforeUpdate;
            _scenes.Add(new SceneEntry(scene, owner.Clock.GetTimestamp(), _updateTime, _measureTime, _arrangeTime, _recordTime, _rounds, _measured, _arranged, _recorded, _groups, allocated));
        }

        public override void BeginFrame(long scene, bool isOfOverlay, TimeSpan interval)
        {
            (_scene, _isOfOverlay, _interval) = (scene, isOfOverlay, interval);
            _allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            _drawStart = owner.Clock.GetTimestamp();
        }

        public override Action? FrameCame
        {
            set => Interlocked.Exchange(ref _frameCame, value);
        }

        public long FrameCount => _frames.Count;

        public override void BeginPresent() => _presentStart = owner.Clock.GetTimestamp();

        public override void EndFrame(bool isShown)
        {
            var end = owner.Clock.GetTimestamp();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - _allocatedBefore;
            if (!_isOfOverlay)
            {
                _frames.Add(new FrameEntry(
                    _scene, end, owner.Clock.GetElapsedTime(_drawStart, _presentStart), owner.Clock.GetElapsedTime(_presentStart, end), _interval, allocated, isShown));
                if (Volatile.Read(ref _frameCame) is not null)
                {
                    Interlocked.Exchange(ref _frameCame, null)?.Invoke();
                }
            }
        }

        public FrameStatistics GetStatistics(TimeSpan span)
        {
            using var sceneBuffer = new PooledBuffer<SceneEntry>(FrameRing<SceneEntry>.Capacity);
            using var frameBuffer = new PooledBuffer<FrameEntry>(FrameRing<FrameEntry>.Capacity);
            using var timeBuffer = new PooledBuffer<TimeSpan>(FrameRing<FrameEntry>.Capacity);

            // The frames first: each scene that they name is then among the scenes, unless it is too old.
            var now = owner.Clock.GetTimestamp();
            var allFrames = _frames.CopyTo(frameBuffer.Span, out var hasLostFrames);
            var allScenes = _scenes.CopyTo(sceneBuffer.Span, out _);
            var frames = allFrames[GetStart(allFrames, static (in FrameEntry entry) => entry.End, now, span)..];
            var scenes = allScenes[GetStart(allScenes, static (in SceneEntry entry) => entry.End, now, span)..];

            var all = GetAll();
            long allocatedByFrames = 0;
            long allocatedByUpdates = 0;
            var (shown, late) = (0, 0);
            var interval = TimeSpan.Zero;
            foreach (ref readonly var frame in frames)
            {
                allocatedByFrames += frame.AllocatedBytes;
                shown += frame.IsShown ? 1 : 0;
                if (frame.IsShown && frame.Interval > TimeSpan.Zero)
                {
                    interval = frame.Interval;
                    late += frame.DrawTime + frame.PresentTime > interval ? 1 : 0;
                }
            }

            foreach (ref readonly var scene in scenes)
            {
                allocatedByUpdates += scene.AllocatedBytes;
            }

            return new FrameStatistics
            {
                Frames = shown,
                HiddenFrames = frames.Length - shown,
                RefreshInterval = interval > TimeSpan.Zero ? interval : null,
                LateFrames = interval > TimeSpan.Zero ? late : null,
                FrameTime = GetTimes(frames, timeBuffer.Span, static (in FrameEntry entry) => entry.IsShown ? entry.DrawTime + entry.PresentTime : null),
                DrawTime = GetTimes(frames, timeBuffer.Span, static (in FrameEntry entry) => entry.IsShown ? entry.DrawTime : null),
                PresentTime = GetTimes(frames, timeBuffer.Span, static (in FrameEntry entry) => entry.IsShown ? entry.PresentTime : null),
                Scenes = scenes.Length,
                ReplacedScenes = CountReplaced(scenes, allFrames, hasLostFrames),
                UpdateTime = GetTimes(scenes, timeBuffer.Span, static (in SceneEntry entry) => entry.Time),
                LastUpdate = scenes.IsEmpty ? null : Describe(scenes[^1]),
                AllUpdates = all.Updates,
                AllScenes = all.Scenes,
                AllocatedByUpdates = allocatedByUpdates,
                AllocatedByFrames = allocatedByFrames,
            };
        }

        /// <summary>Ends the step that ran. The runs come in the order of the steps, so the clock is read a few times for an update, and not for each run.</summary>
        private void Enter(Step step)
        {
            if (step == _step && step != Step.Other)
            {
                return;
            }

            var now = owner.Clock.GetTimestamp();
            var time = owner.Clock.GetElapsedTime(_stepStart, now);
            switch (_step)
            {
                case Step.Measure:
                    _measureTime += time;
                    break;
                case Step.Arrange:
                    _arrangeTime += time;
                    break;
                case Step.Record:
                    _recordTime += time;
                    break;
            }

            (_step, _stepStart) = (step, now);
        }

        /// <summary>Copies the times of the last frames that were shown.</summary>
        /// <returns>How many there are. The newest one is the last.</returns>
        public int CopyFrameTimes(TimeSpan span, Span<TimeSpan> times)
        {
            using var buffer = new PooledBuffer<FrameEntry>(FrameRing<FrameEntry>.Capacity);
            var frames = _frames.CopyTo(buffer.Span, out _);
            frames = frames[GetStart(frames, static (in FrameEntry entry) => entry.End, owner.Clock.GetTimestamp(), span)..];
            var start = times.Length;
            for (var i = frames.Length - 1; i >= 0 && start > 0; i--)
            {
                if (frames[i].IsShown)
                {
                    times[--start] = frames[i].DrawTime + frames[i].PresentTime;
                }
            }

            times[start..].CopyTo(times);
            return times.Length - start;
        }

        private static UpdateStatistics Describe(in SceneEntry entry) => new()
        {
            Scene = entry.Scene,
            Time = entry.Time,
            MeasureTime = entry.MeasureTime,
            ArrangeTime = entry.ArrangeTime,
            RecordTime = entry.RecordTime,
            Rounds = entry.Rounds,
            Measured = entry.Measured,
            Arranged = entry.Arranged,
            RecordedGroups = entry.RecordedGroups,
            ReusedGroups = Math.Max(0, entry.Groups - entry.RecordedGroups),
            AllocatedBytes = entry.AllocatedBytes,
        };

        private void AddToAll(in SceneEntry entry, int scenes)
        {
            lock (_allLock)
            {
                _allUpdates = Add(_allUpdates, Describe(entry));
                _allScenes += scenes;
            }
        }

        private (UpdateStatistics Updates, long Scenes) GetAll()
        {
            lock (_allLock)
            {
                return (_allUpdates, _allScenes);
            }
        }

        private static UpdateStatistics Add(in UpdateStatistics sum, in UpdateStatistics next) => new()
        {
            Scene = next.Scene,
            Time = sum.Time + next.Time,
            MeasureTime = sum.MeasureTime + next.MeasureTime,
            ArrangeTime = sum.ArrangeTime + next.ArrangeTime,
            RecordTime = sum.RecordTime + next.RecordTime,
            Rounds = sum.Rounds + next.Rounds,
            Measured = sum.Measured + next.Measured,
            Arranged = sum.Arranged + next.Arranged,
            RecordedGroups = sum.RecordedGroups + next.RecordedGroups,
            ReusedGroups = sum.ReusedGroups + next.ReusedGroups,
            AllocatedBytes = sum.AllocatedBytes + next.AllocatedBytes,
        };

        /// <summary>Finds the first entry in the time that counts.</summary>
        private int GetStart<T>(ReadOnlySpan<T> entries, Getter<T, long> getEnd, long now, TimeSpan span)
        {
            var start = entries.Length;
            while (start > 0 && owner.Clock.GetElapsedTime(getEnd(entries[start - 1]), now) <= span)
            {
                start--;
            }

            return start;
        }

        private static TimeDistribution GetTimes<T>(ReadOnlySpan<T> entries, Span<TimeSpan> buffer, Getter<T, TimeSpan?> getTime)
        {
            var count = 0;
            foreach (ref readonly var entry in entries)
            {
                if (getTime(entry) is { } time)
                {
                    buffer[count++] = time;
                }
            }

            return TimeDistribution.Create(buffer[..count]);
        }

        /// <summary>
        /// Counts the scenes without a frame. The window thread takes scenes in their order, so one before the newest that has a frame will never get its
        /// own. A newer one can still get it. When the log has lost frames, nobody knows about the scenes before its oldest one.
        /// </summary>
        private static int CountReplaced(ReadOnlySpan<SceneEntry> scenes, ReadOnlySpan<FrameEntry> frames, bool hasLostFrames)
        {
            var count = 0;
            var next = 0;
            foreach (ref readonly var scene in scenes)
            {
                while (next < frames.Length && frames[next].Scene < scene.Scene)
                {
                    next++;
                }

                if (next == frames.Length)
                {
                    break;
                }

                count += frames[next].Scene != scene.Scene && (next > 0 || !hasLostFrames) ? 1 : 0;
            }

            return count;
        }

        private enum Step
        {
            Other,
            Measure,
            Arrange,
            Record,
        }

        private delegate TResult Getter<T, out TResult>(in T entry);
    }
}
