// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI.Inspection;

partial class FrameLog
{
    /// <summary>What the window thread did for a frame.</summary>
    internal readonly record struct FrameEntry(long Scene, long End, TimeSpan DrawTime, TimeSpan PresentTime, TimeSpan Interval, long AllocatedBytes, bool IsShown)
    {
        // In the frames of popups the upper bits have the number of the popup, because each window counts its frames itself.
        public const int ViewShift = 40;

        public long Frame { get; init; }

        public long View => Frame >> ViewShift;

        public bool IsOfPopup => View != 0;

        // When it will be seen, and whether another one should follow directly.
        public TimeSpan Time { get; init; }
        public bool IsMoving { get; init; }

        // How many refreshes since the frame before needed none.
        public int LeftOut { get; init; }

        // Whether a list was scrolled to where it had no rows yet.
        public bool MissesRows { get; init; }

        // Whether nobody could see the window before it.
        public bool IsAfterPause { get; init; }

        // Whether the frame before it had another scene.
        public bool IsFirstOfScene { get; init; }

        // What the renderer did, when the window system tells it. Without frames in it, nothing was drawn.
        public bool KnowsDrawing { get; init; }
        public DrawStatistics Drawing { get; init; }
        public bool HasNewOverlay { get; init; }

        // The inputs that the window thread has answered itself with this frame.
        public FrameInput? Input { get; init; }
    }

    /// <summary>When the display has shown a frame, or how long the GPU took for it.</summary>
    internal readonly record struct TimeEntry(long Frame, TimeSpan Time);

    /// <summary>The part of the window thread. A window has one view, and one more for each popup with a window of its own.</summary>
    private sealed partial class WindowRecorder
    {
        private readonly FrameRing<FrameEntry> _frames = new();
        private readonly FrameRing<TimeEntry> _shown = new();
        private readonly FrameRing<TimeEntry> _gpuTimes = new();
        private Action? _frameCame;
        private long _popups;

        // All since the start. The window thread writes it, and each thread reads it.
        private readonly Lock _drawingLock = new();
        private DrawStatistics _allDrawings;

        public override Action? FrameCame
        {
            set => Interlocked.Exchange(ref _frameCame, value);
        }

        public long FrameCount => _frames.Count;

        public override ViewFrameRecorder OpenView(WindowView view) => new ViewRecorder(this, ReferenceEquals(view, View) ? 0 : ++_popups);

        private void TellFrame() => owner.TellFrame();

        private void AddDrawing(in DrawStatistics drawing)
        {
            lock (_drawingLock)
            {
                _allDrawings += drawing;
            }
        }

        private void SetMemory(in RendererMemory memory) => owner.Memory = memory;

        private DrawStatistics GetAllDrawings()
        {
            lock (_drawingLock)
            {
                return _allDrawings;
            }
        }

        private static ReadOnlySpan<TimeEntry> CopySorted(FrameRing<TimeEntry> ring, Span<TimeEntry> buffer)
        {
            var times = ring.CopyTo(buffer, out _);
            times.Sort(static (a, b) => a.Frame.CompareTo(b.Frame));
            return times;
        }

        /// <summary>Finds the time that belongs to a frame, or <see langword="null"/> when nobody has told it.</summary>
        private static TimeSpan? FindTime(ReadOnlySpan<TimeEntry> times, long frame)
        {
            var (start, end) = (0, times.Length);
            while (start < end)
            {
                var middle = (start + end) / 2;
                (start, end) = times[middle].Frame < frame ? (middle + 1, end) : (start, middle);
            }

            return start < times.Length && times[start].Frame == frame ? times[start].Time : null;
        }

        private static bool IsLate(in FrameEntry frame, TimeSpan? gpuTime)
            => frame.Interval > TimeSpan.Zero && (frame.DrawTime + frame.PresentTime > frame.Interval || gpuTime > frame.Interval);

        /// <summary>
        /// Counts the pictures of the display that came again while something moved. What the display has told counts more than the plan. Each window has frames
        /// of its own. When the display has changed between two frames, nobody knows which of its pictures needed one.
        /// </summary>
        private static int CountMissed(ReadOnlySpan<FrameEntry> frames, ReadOnlySpan<TimeEntry> shown)
        {
            var missed = 0;
            for (long? view = GetNextView(frames, -1); view is { } number; view = GetNextView(frames, number))
            {
                var (last, lastSeen, isAfterPause) = (default(FrameEntry), default(TimeSpan?), false);
                foreach (ref readonly var frame in frames)
                {
                    if (frame.View != number)
                    {
                        continue;
                    }

                    isAfterPause |= frame.IsAfterPause;
                    if (frame.IsShown)
                    {
                        var seen = FindTime(shown, frame.Frame);
                        if (last.IsMoving && frame.Interval > TimeSpan.Zero && frame.Interval == last.Interval && !isAfterPause)
                        {
                            var time = seen is { } to && lastSeen is { } from ? to - from : frame.Time - last.Time;
                            missed += Math.Max(0, (int)Math.Round(time / frame.Interval) - 1 - frame.LeftOut);
                        }

                        (last, lastSeen, isAfterPause) = (frame, seen, false);
                    }
                }
            }

            return missed;
        }

        private static int CountWithoutRows(ReadOnlySpan<FrameEntry> frames)
        {
            var count = 0;
            foreach (ref readonly var frame in frames)
            {
                count += frame is { MissesRows: true, IsShown: true } ? 1 : 0;
            }

            return count;
        }

        private static long? GetNextView(ReadOnlySpan<FrameEntry> frames, long after)
        {
            long? next = null;
            foreach (ref readonly var frame in frames)
            {
                next = frame.View > after && !(frame.View >= next) ? frame.View : next;
            }

            return next;
        }

        private sealed class ViewRecorder(WindowRecorder owner, long number) : ViewFrameRecorder(owner)
        {
            private readonly Lock _changesLock = new();
            private PixelArea? _lastChanges;
            private long _sceneOfChanges;
            private Size32 _lastSize;

            // The GPU is done after two or three frames. When it says nothing for longer, there is no time to wait for.
            private const int MaxTries = 10;

            private readonly TimeProvider _clock = owner.Clock;
            private IFrameMeter? _meter;
            private IPlatformWindow? _window;
            private int _tries;

            private long _frame;

            // For each of the last 64 frames, the newest one in the lowest bit, whether it was only for the overlay. The times of these do not count.
            private ulong _framesOfOverlay;
            private TimeSpan _time;
            private bool _isMoving;

            // The refreshes before the frame that needed none, and the ones up to the last frame that was only for the overlay.
            private int _leftOut;
            private int _overlayRefreshes;
            private TimeSpan _shownTime;
            private bool _missesRows;

            // Whether nobody has seen the window since the last frame, and before the one that is drawn.
            private bool _isAfterPause;
            private bool _startsAfterPause;
            private long _scene;
            private long _shownScene;
            private long _drawStart;
            private long _presentStart;
            private long _allocatedBefore;
            private TimeSpan _interval;
            private OverlayPart _overlay;
            private FrameInput? _input;

            public override void BeginFrame(IPlatformWindow window, long scene, OverlayPart overlay, TimeSpan interval)
            {
                if (!ReferenceEquals(window, _window))
                {
                    (_window, _meter) = (window, window.Meter);
                    _meter?.IsOn = true;
                }

                ReadGpuTimes();
                (_scene, _overlay, _interval, _input) = (scene, overlay, interval, null);
                if (overlay != OverlayPart.All)
                {
                    (_startsAfterPause, _isAfterPause) = (_isAfterPause, false);
                }

                _allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                _drawStart = _clock.GetTimestamp();
            }

            public override void AddInput(in FrameInput input) => _input = input;

            public override void BeginPresent(long frame, TimeSpan time, int leftOut, bool isMoving, bool missesRows)
            {
                var passed = frame - _frame;
                _framesOfOverlay = (passed < 64 ? _framesOfOverlay << (int)passed : 0) | (_overlay == OverlayPart.All ? 1UL : 0);
                (_frame, _time, _leftOut, _isMoving, _missesRows) = (frame, time, leftOut, isMoving, missesRows);
                _presentStart = _clock.GetTimestamp();
            }

            public override bool EndFrame(PresentResult result)
            {
                var end = _clock.GetTimestamp();
                var allocated = GC.GetAllocatedBytesForCurrentThread() - _allocatedBefore;
                var isShown = result == PresentResult.Shown;
                if (_overlay != OverlayPart.All)
                {
                    owner._frames.Add(new FrameEntry(_scene, end, _clock.GetElapsedTime(_drawStart, _presentStart), _clock.GetElapsedTime(_presentStart, end), _interval, allocated, isShown)
                    {
                        Frame = GetKey(_frame),
                        Time = _time,
                        IsMoving = _isMoving,
                        LeftOut = _leftOut + _overlayRefreshes,
                        MissesRows = _missesRows,
                        IsAfterPause = _startsAfterPause,
                        IsFirstOfScene = _scene != _shownScene,
                        KnowsDrawing = _meter is not null,
                        Drawing = result == PresentResult.Hidden ? default : GetDrawing(),
                        HasNewOverlay = _overlay != OverlayPart.None,
                        Input = _input,
                    });
                    _shownScene = isShown ? _scene : _shownScene;
                    if (Volatile.Read(ref owner._frameCame) is not null)
                    {
                        Interlocked.Exchange(ref owner._frameCame, null)?.Invoke();
                    }

                    owner.TellFrame();
                }

                if (_overlay == OverlayPart.All)
                {
                    if (isShown && _interval > TimeSpan.Zero)
                    {
                        // What moves has gone on in this one too.
                        _overlayRefreshes += (int)Math.Round((_time - _shownTime) / _interval);
                        _shownTime = _time;
                    }

                    // Nobody wants its time. The call for a frame of the app before it still comes.
                    return false;
                }

                if (isShown)
                {
                    (_overlayRefreshes, _shownTime) = (0, _time);
                }

                _tries = 0;
                return _meter is { AwaitsGpuTimes: true };
            }

            public override bool FrameDue()
            {
                if (_meter is not { AwaitsGpuTimes: true } meter)
                {
                    return false;
                }

                ReadGpuTimes();
                return meter.AwaitsGpuTimes && ++_tries < MaxTries;
            }

            public override void Pause() => _isAfterPause = true;

            public override void Shown(long frame, TimeSpan time) => AddTime(owner._shown, frame, time);

            public override void End()
            {
                _meter?.IsOn = false;
                (_meter, _window) = (null, null);
            }

            public override PixelArea? GetLastChanges(out Size32 size)
            {
                lock (_changesLock)
                {
                    size = _lastSize;
                    return _lastChanges;
                }
            }

            private void AddTime(FrameRing<TimeEntry> ring, long frame, TimeSpan time)
            {
                if (_frame - frame is not (>= 0 and < 64 and var age) || (_framesOfOverlay >> (int)age & 1) == 0)
                {
                    ring.Add(new TimeEntry(GetKey(frame), time));
                }
            }

            private long GetKey(long frame) => (number << FrameEntry.ViewShift) | frame;

            private void ReadGpuTimes()
            {
                if (_meter is not { AwaitsGpuTimes: true } meter)
                {
                    return;
                }

                Span<FrameGpuTime> times = stackalloc FrameGpuTime[8];
                int count;
                do
                {
                    count = meter.ReadGpuTimes(times);
                    foreach (var time in times[..count])
                    {
                        AddTime(owner._gpuTimes, time.FrameId, time.Time);
                    }
                }
                while (count == times.Length);
            }

            private DrawStatistics GetDrawing()
            {
                if (_meter is not { LastFrame: { DrawnPixels: > 0 } frame } meter)
                {
                    if (_scene != _sceneOfChanges)
                    {
                        // The app has changed something in another window.
                        SetChanges(null, default);
                    }

                    return default;
                }

                var drawing = new DrawStatistics
                {
                    Frames = 1,
                    DrawnPixels = frame.DrawnPixels,
                    ChangedPixels = (frame with { Area = meter.LastChanges }).DrawnPixels,
                    WindowPixels = frame.TargetPixels,
                    DrawCalls = frame.DrawCalls,
                    Layers = frame.Layers,
                    NewGlyphs = frame.NewGlyphs,
                    NewShapes = frame.NewShapes,
                };
                if (_overlay == OverlayPart.None)
                {
                    SetChanges(meter.LastChanges, frame.TargetSize);
                }

                owner.AddDrawing(drawing);
                owner.SetMemory(new RendererMemory(frame.ImageCache, frame.ShapeCache, frame.LayerCache));
                return drawing;
            }

            private void SetChanges(PixelArea? changes, Size32 size)
            {
                lock (_changesLock)
                {
                    (_lastChanges, _lastSize) = (changes, size);
                }

                _sceneOfChanges = _scene;
            }
        }
    }
}
