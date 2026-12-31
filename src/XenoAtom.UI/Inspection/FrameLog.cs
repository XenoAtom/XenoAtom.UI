// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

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
public sealed partial class FrameLog
{
    private readonly Application _application;
    private volatile Recorder? _recorder;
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
            _recorder = new Recorder(this, _application);
            _application.Frames = _recorder;
            foreach (var window in _application.SystemWindows)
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
    public FrameStatistics GetStatistics(Window window, TimeSpan span) => GetRecorder(window, span).GetStatistics(span);

    private WindowRecorder GetRecorder(Window window, TimeSpan span)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(span, TimeSpan.Zero);
        if (window.Frames is not WindowRecorder recorder || !ReferenceEquals(recorder.Application, _application))
        {
            throw new InvalidOperationException($"There are no statistics of {window}. Call {nameof(Listen)} first, while the window is open.");
        }

        return recorder;
    }

    /// <summary>Gets each frame of a window that took longer than the display waits between two frames, the oldest one first. Any thread can call this.</summary>
    /// <param name="window">The window.</param>
    /// <param name="span">How far to look back from now.</param>
    /// <returns>The frames. There are none while nobody knows how often the display shows one, see <see cref="FrameStatistics.RefreshInterval"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="window"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Nobody listens, or the window is not open in this application.</exception>
    public LateFrame[] GetLateFrames(Window window, TimeSpan span) => GetRecorder(window, span).GetLateFrames(span);

    /// <summary>Counts how often the UI thread has woken, and why. Any thread can call this.</summary>
    /// <param name="span">How far to look back from now.</param>
    /// <returns>The counts. They know at most the last 1,000 wakes since the start of the log. What the overlay does itself is not in them.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="span"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">Nobody listens.</exception>
    public WakeStatistics GetWakes(TimeSpan span)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(span, TimeSpan.Zero);
        return _recorder is { } recorder ? recorder.GetWakes(span) : throw new InvalidOperationException($"Nobody listens. Call {nameof(Listen)} first.");
    }

    /// <summary>Called on the window thread after each frame of the app, and not after those that are only for the overlay. Who listens must not throw.</summary>
    internal event Action? FrameDrawn;

    /// <summary>Called on the UI thread when code has woken the app, and no tool.</summary>
    internal event Action? CodeRan;

    /// <summary>Says who hears of each group of a window that was recorded, or that nobody does any more.</summary>
    internal void WatchGroups(Window window, Action<Visual>? watcher)
    {
        if (window.Frames is WindowRecorder recorder)
        {
            recorder.Watcher = watcher;
        }
    }

    /// <summary>Copies the times of the last frames of a window that were shown.</summary>
    /// <param name="window">The window.</param>
    /// <param name="span">How far to look back from now.</param>
    /// <param name="times">Room for the times.</param>
    /// <returns>How many there are. The newest one is the last.</returns>
    internal int CopyFrameTimes(Window window, TimeSpan span, Span<TimeSpan> times) => window.Frames is WindowRecorder recorder ? recorder.CopyFrameTimes(span, times) : 0;

    /// <summary>Gets what can have changed on the screen with the last frame of the app in a window of the system.</summary>
    /// <param name="window">The window of the application.</param>
    /// <param name="view">The one of the system: its own, or the one of a popup.</param>
    /// <param name="size">The size of the window in this frame, in pixels.</param>
    /// <returns>The pixels, or <see langword="null"/> when nobody knows them.</returns>
    internal static PixelArea? GetLastChanges(Window window, WindowView view, out Size32 size)
    {
        size = default;

        // Until the next frame, the view can still have the recorder of a log that has ended.
        return view.Recorder is { } recorder && ReferenceEquals(recorder.Owner, window.Frames) ? recorder.GetLastChanges(out size) : null;
    }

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
        foreach (var window in _application.SystemWindows)
        {
            window.Frames = null;
            window.View?.EndRecording();
            foreach (var layer in window.Layers)
            {
                layer.View?.EndRecording();
            }
        }
    }

    /// <summary>What the UI thread did for a scene. Times are those of the clock.</summary>
    internal readonly record struct SceneEntry(
        long Scene, long End, TimeSpan Time, TimeSpan MeasureTime, TimeSpan ArrangeTime, TimeSpan RecordTime, int Rounds, int Measured, int Arranged, int RecordedGroups, int Groups, long AllocatedBytes)
    {
        public RecordedGroup SlowestGroup { get; init; }

        // The input that has led to it.
        public bool HasInput { get; init; }
        public InputEventKind? Input { get; init; }
        public TimeSpan InputTime { get; init; }
        public TimeSpan NewestInputTime { get; init; }
        public TimeSpan HandlerStart { get; init; }
        public TimeSpan HandlerTime { get; init; }

        // Since the start of the process.
        public int Collections { get; init; }
        public TimeSpan PauseTime { get; init; }
    }

    /// <summary>A turn of the UI thread.</summary>
    private readonly record struct WakeEntry(long End, WakeReasons Reasons);

    private sealed class Listener(FrameLog log) : IDisposable
    {
        private FrameLog? _log = log;

        public void Dispose()
        {
            // After the end of the application each thread can come here.
            Interlocked.Exchange(ref _log, null)?.Leave();
        }
    }

    private sealed class Recorder(FrameLog log, Application application) : FrameRecorder
    {
        public Application Application => application;

        // One clock for the whole log, so that all its times can be compared.
        public TimeProvider Clock { get; } = application.TimeProvider;

        private readonly FrameRing<WakeEntry> _wakes = new();
        private readonly long _start = application.TimeProvider.GetTimestamp();

        // What the renderer has now, which all windows share. The window thread writes it, and each thread reads it.
        private readonly Lock _memoryLock = new();

        public RendererMemory? Memory
        {
            get
            {
                lock (_memoryLock)
                {
                    return field;
                }
            }
            set
            {
                lock (_memoryLock)
                {
                    field = value;
                }
            }
        }

        // The windows by their number, for a reader on another thread. One that has closed goes with its log.
        private volatile (NodeRef Window, WeakReference<WindowRecorder> Recorder)[] _windows = [];

        public override WindowFrameRecorder Open(Window window)
        {
            var recorder = new WindowRecorder(this, window.View!);
            _windows = [.. _windows.Where(static known => known.Recorder.TryGetTarget(out _)), (window.GetNodeRef(), new WeakReference<WindowRecorder>(recorder))];
            return recorder;
        }

        public override void Replace(Window old, Window window)
        {
            var (before, now) = (old.GetNodeRef(), window.GetNodeRef());
            _windows = [.. _windows.Select(known => known.Window == before ? (now, known.Recorder) : known)];
        }

        public WindowRecorder? Find(NodeRef window)
        {
            // The newest one: a window that is opened again keeps its number.
            var windows = _windows;
            for (var i = windows.Length - 1; i >= 0; i--)
            {
                if (windows[i].Window == window)
                {
                    return windows[i].Recorder.TryGetTarget(out var recorder) ? recorder : null;
                }
            }

            return null;
        }

        public long CountFrames()
        {
            var count = 0L;
            foreach (var (_, reference) in _windows)
            {
                count += reference.TryGetTarget(out var recorder) ? recorder.FrameCount : 0;
            }

            return count;
        }

        public void TellFrame() => log.FrameDrawn?.Invoke();

        public override void EndTurn(WakeReasons reasons)
        {
            // Without a reason only a tool has done something.
            if (reasons != WakeReasons.None)
            {
                _wakes.Add(new WakeEntry(Clock.GetTimestamp(), reasons));
                if ((reasons & WakeReasons.Code) != 0)
                {
                    log.CodeRan?.Invoke();
                }
            }

            var windows = application.SystemWindows;
            for (var i = 0; i < windows.Count; i++)
            {
                (windows[i].Frames as WindowRecorder)?.ForgetInput();
            }
        }

        public WakeStatistics GetWakes(TimeSpan span)
        {
            using var buffer = new PooledBuffer<WakeEntry>(FrameRing<WakeEntry>.Capacity);
            var now = Clock.GetTimestamp();
            var wakes = _wakes.CopyTo(buffer.Span, out _);
            var (count, input, window, code) = (0, 0, 0, 0);
            for (var i = wakes.Length - 1; i >= 0 && Clock.GetElapsedTime(wakes[i].End, now) <= span; i--)
            {
                count++;
                input += (wakes[i].Reasons & WakeReasons.Input) != 0 ? 1 : 0;
                window += (wakes[i].Reasons & WakeReasons.Window) != 0 ? 1 : 0;
                code += (wakes[i].Reasons & WakeReasons.Code) != 0 ? 1 : 0;
            }

            return new WakeStatistics
            {
                Wakes = count,
                ByInput = input,
                ByWindow = window,
                ByCode = code,
                Quiet = Clock.GetElapsedTime(wakes.IsEmpty ? _start : wakes[^1].End, now),
            };
        }
    }

    private sealed partial class WindowRecorder(Recorder owner, WindowView view) : WindowFrameRecorder(view)
    {
        private readonly FrameRing<SceneEntry> _scenes = new();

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

        private Visual? _slowestRoot;
        private int _slowestVisuals;
        private TimeSpan _slowestTime;
        private long _groupStart;

        // The first input of this turn.
        private bool _hasInput;
        private InputEventKind? _input;
        private TimeSpan _inputTime;
        private TimeSpan _newestInputTime;
        private TimeSpan _handlerStart;

        // The time of all handlers of this turn, and since when one runs.
        private TimeSpan _handlerTime;
        private TimeSpan _currentStart;

        public Application Application => owner.Application;

        public TimeProvider Clock => owner.Clock;

        public Action<Visual>? Watcher { get; set; }

        public override void BeginInput(InputEventKind? kind, TimeSpan time, TimeSpan newest)
        {
            _currentStart = Now();
            if (!_hasInput)
            {
                (_handlerStart, _handlerTime) = (_currentStart, default);
                (_hasInput, _input) = (true, kind);
                _inputTime = time > TimeSpan.Zero && time < _handlerStart ? time : _handlerStart;
            }

            newest = newest > TimeSpan.Zero && newest < _currentStart ? newest : _currentStart;
            _newestInputTime = newest > _inputTime ? newest : _inputTime;
        }

        public override void EndInput() => _handlerTime += Now() - _currentStart;

        /// <summary>What comes later is not because of this input.</summary>
        public void ForgetInput() => _hasInput = false;

        public override void BeginUpdate()
        {
            (_slowestRoot, _slowestVisuals, _slowestTime) = (null, 0, default);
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
            _groupStart = owner.Clock.GetTimestamp();
        }

        public override void EndGroup(Visual root, int visuals)
        {
            if (visuals == 0)
            {
                // It is hidden, and was not counted.
                return;
            }

            var time = owner.Clock.GetElapsedTime(_groupStart);
            if ((time > _slowestTime || _slowestRoot is null))
            {
                (_slowestRoot, _slowestVisuals, _slowestTime) = (root, visuals, time);
            }

            Watcher?.Invoke(root);
        }

        public override void Added() => _groups++;

        public override void Finished(long scene)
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
            _scenes.Add(new SceneEntry(scene, owner.Clock.GetTimestamp(), _updateTime, _measureTime, _arrangeTime, _recordTime, _rounds, _measured, _arranged, _recorded, _groups, allocated)
            {
                // Its first number needs memory, which is not a cost of the app. A layer can have closed since it was recorded.
                SlowestGroup = _slowestRoot is { SystemWindow: not null } root ? new RecordedGroup(root.GetNodeRef(), _slowestVisuals, _slowestTime) : default,
                HasInput = _hasInput,
                Input = _input,
                InputTime = _inputTime,
                NewestInputTime = _newestInputTime,
                HandlerStart = _handlerStart,
                HandlerTime = _handlerTime,
                Collections = GC.CollectionCount(0),
                PauseTime = GC.GetTotalPauseDuration(),
            });
            _hasInput = false;
            _slowestRoot = null;
        }

        private TimeSpan Now() => ToTime(owner.Clock.GetTimestamp());

        private TimeSpan ToTime(long timestamp) => owner.Clock.GetElapsedTime(0, timestamp);

        public FrameStatistics GetStatistics(TimeSpan span)
        {
            using var sceneBuffer = new PooledBuffer<SceneEntry>(FrameRing<SceneEntry>.Capacity);
            using var frameBuffer = new PooledBuffer<FrameEntry>(FrameRing<FrameEntry>.Capacity);
            using var timeBuffer = new PooledBuffer<TimeSpan>(FrameRing<FrameEntry>.Capacity);

            // The frames first: each scene that they name is then among the scenes, unless it is too old.
            var now = owner.Clock.GetTimestamp();
            var allFrames = _frames.CopyTo(frameBuffer.Span, out var hasLostFrames);
            var allScenes = _scenes.CopyTo(sceneBuffer.Span, out var hasLostScenes);
            var frames = allFrames[GetStart(allFrames, static (in FrameEntry entry) => entry.End, now, span)..];
            var scenes = allScenes[GetStart(allScenes, static (in SceneEntry entry) => entry.End, now, span)..];

            var all = GetAll();
            long allocatedByFrames = 0;
            long allocatedByUpdates = 0;
            var (shown, late) = (0, 0);
            var interval = TimeSpan.Zero;

            // Both are told later, and nobody says in which order.
            using var shownBuffer = new PooledBuffer<TimeEntry>(FrameRing<TimeEntry>.Capacity);
            using var gpuBuffer = new PooledBuffer<TimeEntry>(FrameRing<TimeEntry>.Capacity);
            var shownFrames = CopySorted(_shown, shownBuffer.Span);
            var gpuTimes = CopySorted(_gpuTimes, gpuBuffer.Span);
            var gpuCount = 0;
            var (drawings, lastDrawing) = (default(DrawStatistics?), default(DrawStatistics?));
            foreach (ref readonly var frame in frames)
            {
                allocatedByFrames += frame.AllocatedBytes;
                shown += frame.IsShown ? 1 : 0;
                if (frame.IsShown && frame.Interval > TimeSpan.Zero)
                {
                    interval = frame.Interval;
                    late += IsLate(frame, FindTime(gpuTimes, frame.Frame)) ? 1 : 0;
                }

                if (frame.IsShown && FindTime(gpuTimes, frame.Frame) is { } gpuTime)
                {
                    timeBuffer.Span[gpuCount++] = gpuTime;
                }

                if (frame.KnowsDrawing)
                {
                    drawings = (drawings ?? default) + frame.Drawing;
                    lastDrawing = frame.Drawing.Frames > 0 && !frame.HasNewOverlay ? frame.Drawing : lastDrawing;
                }
            }

            var gpuDistribution = TimeDistribution.Create(timeBuffer.Span[..gpuCount]);
            var displayCount = 0;
            foreach (ref readonly var frame in frames)
            {
                if (frame.IsShown && FindTime(shownFrames, frame.Frame) is { } seen)
                {
                    timeBuffer.Span[displayCount++] = seen - ToTime(frame.End) is var time && time > TimeSpan.Zero ? time : TimeSpan.Zero;
                }
            }

            var displayDistribution = TimeDistribution.Create(timeBuffer.Span[..displayCount]);

            foreach (ref readonly var scene in scenes)
            {
                allocatedByUpdates += scene.AllocatedBytes;
            }

            var nextFrame = 0;
            InputTiming? lastInput = null;
            var slowest = default(RecordedGroup);

            // A frame can answer the inputs of several scenes, and one that has scrolled something. It counts once, with its oldest and its newest input.
            using var inputBuffer = new PooledBuffer<TimeSpan>(FrameRing<FrameEntry>.Capacity);
            using var newestBuffer = new PooledBuffer<TimeSpan>(FrameRing<FrameEntry>.Capacity);
            var inputTimes = inputBuffer.Span[..allFrames.Length];
            var newestTimes = newestBuffer.Span[..allFrames.Length];
            inputTimes.Fill(TimeSpan.MinValue);
            foreach (ref readonly var scene in scenes)
            {
                slowest = scene.SlowestGroup.Time > slowest.Time || slowest.Target.IsNone ? scene.SlowestGroup : slowest;
                if (GetTiming(scene, allFrames, hasLostFrames, shownFrames, gpuTimes, ref nextFrame) is { } timing)
                {
                    lastInput = timing;
                    Count(timing, ref inputTimes[nextFrame], ref newestTimes[nextFrame]);
                }
            }

            for (var i = allFrames.Length - frames.Length; i < allFrames.Length; i++)
            {
                if (GetTiming(allFrames[i], shownFrames, gpuTimes) is { } timing)
                {
                    lastInput = lastInput is { } last && last.Scene > timing.Scene ? last : timing;
                    Count(timing, ref inputTimes[i], ref newestTimes[i]);
                }
            }

            var inputs = 0;
            for (var i = 0; i < inputTimes.Length; i++)
            {
                if (inputTimes[i] != TimeSpan.MinValue)
                {
                    (inputTimes[inputs], newestTimes[inputs++]) = (inputTimes[i], newestTimes[i]);
                }
            }

            static void Count(in InputTiming timing, ref TimeSpan oldest, ref TimeSpan newest)
            {
                newest = oldest == TimeSpan.MinValue || timing.Newest < newest ? timing.Newest : newest;
                oldest = timing.Total > oldest ? timing.Total : oldest;
            }

            return new FrameStatistics
            {
                IsCut = (hasLostFrames && frames.Length == allFrames.Length) || (hasLostScenes && scenes.Length == allScenes.Length),
                MissedFrames = interval > TimeSpan.Zero ? CountMissed(frames, shownFrames) : null,
                FramesWithoutRows = CountWithoutRows(frames),
                GpuTime = gpuCount > 0 ? gpuDistribution : null,
                DisplayTime = displayCount > 0 ? displayDistribution : null,
                Drawings = drawings,
                LastDrawing = lastDrawing,
                AllDrawings = GetAllDrawings(),
                RendererMemory = owner.Memory,
                InputTime = TimeDistribution.Create(inputTimes[..inputs]),
                NewestInputTime = TimeDistribution.Create(newestTimes[..inputs]),
                LastInput = lastInput,
                SlowestGroup = slowest.Target.IsNone ? null : slowest,
                Collections = scenes.IsEmpty ? 0 : GC.CollectionCount(0) - scenes[0].Collections,
                PauseTime = scenes.IsEmpty ? TimeSpan.Zero : GC.GetTotalPauseDuration() - scenes[0].PauseTime,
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

        public LateFrame[] GetLateFrames(TimeSpan span)
        {
            using var buffer = new PooledBuffer<FrameEntry>(FrameRing<FrameEntry>.Capacity);
            var now = owner.Clock.GetTimestamp();
            var frames = _frames.CopyTo(buffer.Span, out _);
            using var gpuBuffer = new PooledBuffer<TimeEntry>(FrameRing<TimeEntry>.Capacity);
            var gpuTimes = CopySorted(_gpuTimes, gpuBuffer.Span);
            var late = new List<LateFrame>();
            foreach (ref readonly var frame in frames[GetStart(frames, static (in FrameEntry entry) => entry.End, now, span)..])
            {
                var gpuTime = FindTime(gpuTimes, frame.Frame);
                if (frame.IsShown && IsLate(frame, gpuTime))
                {
                    late.Add(new LateFrame(frame.Scene, owner.Clock.GetElapsedTime(frame.End, now), frame.DrawTime, frame.PresentTime, frame.Interval) { GpuTime = gpuTime });
                }
            }

            return [.. late];
        }

        /// <summary>Puts together what the two threads and the display know about an input. The scenes come in their order, so nothing is searched twice.</summary>
        /// <returns>The way, or <see langword="null"/> without an input, or while its frame has not come yet.</returns>
        private InputTiming? GetTiming(
            in SceneEntry scene, ReadOnlySpan<FrameEntry> frames, bool hasLostFrames, ReadOnlySpan<TimeEntry> shown, ReadOnlySpan<TimeEntry> gpuTimes, ref int nextFrame)
        {
            // When the oldest frame that is known has shown the scene, one before it can have been the first.
            if (!scene.HasInput || (hasLostFrames && (frames.IsEmpty || frames[0].Scene >= scene.Scene)))
            {
                return null;
            }

            // A newer scene shows the change too, when this one was replaced.
            while (nextFrame < frames.Length && (!frames[nextFrame].IsShown || frames[nextFrame].IsOfPopup || frames[nextFrame].Scene < scene.Scene))
            {
                nextFrame++;
            }

            if (nextFrame == frames.Length)
            {
                return null;
            }

            ref readonly var first = ref frames[nextFrame];
            ref readonly var last = ref first;
            var (draw, present, gpu) = (first.DrawTime, first.PresentTime, FindTime(gpuTimes, first.Frame));

            // The change can be in a popup with a window of its own, whose frame comes after this one, and later when it had to wait.
            for (var i = nextFrame + 1; i < frames.Length && frames[i].Scene == first.Scene; i++)
            {
                if (frames[i] is { IsOfPopup: true, IsShown: true, IsFirstOfScene: true })
                {
                    last = ref frames[i];
                    (draw, present) = (draw + last.DrawTime, present + last.PresentTime);
                    gpu = FindTime(gpuTimes, last.Frame) is { } time ? (gpu ?? default) + time : gpu;
                }
            }

            var end = ToTime(last.End);
            TimeSpan? display = FindTime(shown, last.Frame) is { } seen ? (seen > end ? seen - end : TimeSpan.Zero) : null;

            var published = ToTime(scene.End);

            // All that is not drawing, also between the frames of two windows.
            var wait = end - published - draw - present;
            return new InputTiming
            {
                Kind = scene.Input,
                Scene = scene.Scene,
                Queue = scene.HandlerStart - scene.InputTime,
                Handler = scene.HandlerTime,
                Update = published - scene.HandlerStart - scene.HandlerTime,
                Wait = wait > TimeSpan.Zero ? wait : TimeSpan.Zero,
                Draw = draw,
                Present = present,
                Display = display,
                Gpu = gpu,
                Gathered = scene.NewestInputTime - scene.InputTime,
            };
        }

        /// <summary>Gets the way of the inputs that the window thread has answered itself.</summary>
        private InputTiming? GetTiming(in FrameEntry frame, ReadOnlySpan<TimeEntry> shown, ReadOnlySpan<TimeEntry> gpuTimes)
        {
            if (frame is not { IsShown: true, Input: { } input })
            {
                return null;
            }

            var end = ToTime(frame.End);
            var start = end - frame.DrawTime - frame.PresentTime;
            var first = input.First > TimeSpan.Zero && input.First < start ? input.First : start;
            var newest = input.Newest < start ? input.Newest : start;
            return new InputTiming
            {
                Kind = input.Kind,
                Scene = frame.Scene,
                Wait = start - first,
                Draw = frame.DrawTime,
                Present = frame.PresentTime,
                Display = FindTime(shown, frame.Frame) is { } seen ? (seen > end ? seen - end : TimeSpan.Zero) : null,
                Gpu = FindTime(gpuTimes, frame.Frame),
                Gathered = newest > first ? newest - first : TimeSpan.Zero,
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

            // Whether a frame before the next one is known. Those of popups say nothing about it.
            var hasEarlier = !hasLostFrames;
            foreach (ref readonly var scene in scenes)
            {
                while (next < frames.Length && (frames[next].IsOfPopup || frames[next].Scene < scene.Scene))
                {
                    hasEarlier |= !frames[next].IsOfPopup;
                    next++;
                }

                if (next == frames.Length)
                {
                    break;
                }

                count += frames[next].Scene != scene.Scene && hasEarlier ? 1 : 0;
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
