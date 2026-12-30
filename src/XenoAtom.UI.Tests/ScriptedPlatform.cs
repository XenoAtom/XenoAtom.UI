// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Tests;

/// <summary>A window system in memory in which the test decides everything: the features, the answers to a frame, and the time.</summary>
internal sealed class ScriptedPlatform : IWindowPlatform
{
    private volatile bool _isWoken;

    public PlatformFeatures Features { get; init; } = PlatformFeatures.SeveralWindows;

    public AppIdentity? Identity { get; init; }

    /// <summary>Gets the size of a new window for a request, or <see langword="null"/> while there is no screen.</summary>
    public Func<WindowRequest, WindowMetrics?> GetMetrics { get; set; } = static request => CreateMetrics(request.Size);

    /// <summary>Gets what the system does when the application changes a window.</summary>
    public Action<ScriptedWindow, WindowRequest>? Updated { get; init; }

    public Action<IPlatformSink>? Started { get; init; }

    /// <summary>Gets what happens to a new window before its first frame.</summary>
    public Action<ScriptedWindow>? Created { get; init; }

    public Action<ScriptedWindow>? Closed { get; set; }

    public IPlatformSink Sink { get; private set; } = null!;

    public List<ScriptedWindow> Windows { get; } = [];

    public List<string> Log { get; } = [];

    public bool IsWoken => _isWoken;

    public bool IsDisposed { get; private set; }

    public static WindowMetrics CreateMetrics(SizeF64 size) => new(size, new Size32((int)size.Width, (int)size.Height), 1);

    public void Start(IPlatformSink sink)
    {
        Sink = sink;
        Started?.Invoke(sink);
    }

    public IPlatformWindow Create(in WindowRequest request, IWindowSink sink)
    {
        var window = new ScriptedWindow(this, request, sink, GetMetrics(request));
        Windows.Add(window);
        Log.Add($"Create {request.Title}");
        Created?.Invoke(window);
        return window;
    }

    public void Wait(bool mayBlock) => _isWoken = false;

    /// <summary>Gets or sets what the window thread does as soon as it is woken.</summary>
    public Action? Woken { get; set; }

    public void Wake()
    {
        _isWoken = true;
        Woken?.Invoke();
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class ScriptedWindow(ScriptedPlatform platform, WindowRequest request, IWindowSink sink, WindowMetrics? metrics) : IPlatformWindow
{
    public IWindowSink Sink => sink;

    public WindowRequest Request { get; private set; } = request;

    public WindowMetrics? Metrics { get; private set; } = metrics;

    /// <summary>Gets the answers for the next frames. After them, each frame is shown.</summary>
    public Queue<PresentResult> Answers { get; } = new();

    public Exception? Error { get; set; }

    /// <summary>Gets or sets what tells how much work a frame is.</summary>
    public IFrameMeter? Meter { get; set; }

    /// <summary>Gets the parts of the last frame.</summary>
    public WindowPartArea[] Parts { get; private set; } = [];

    /// <summary>Gets or sets what the system does while it takes a frame.</summary>
    public Action? Presenting { get; set; }

    public List<(long Id, WindowMetrics Metrics, bool WantsShown)> Frames { get; } = [];

    /// <summary>Gets or sets whether the display has room for a frame.</summary>
    public bool CanPresent { get; set; } = true;

    public int Requests { get; private set; }

    public bool IsFrameWanted { get; private set; }

    public List<bool> Responding { get; } = [];

    public void Update(in WindowRequest newRequest)
    {
        Request = newRequest;
        platform.Updated?.Invoke(this, newRequest);
    }

    public void SetState(WindowState state) => platform.Log.Add($"State {state}");

    public void Activate() => platform.Log.Add($"Activate {Request.Title}");

    public PresentResult Present(in WindowFrame frame)
    {
        if (Error is not null)
        {
            throw Error;
        }

        Presenting?.Invoke();
        Parts = frame.Parts.ToArray();
        Frames.Add((frame.FrameId, frame.Metrics, frame.WantsShown));
        return Answers.TryDequeue(out var answer) ? answer : PresentResult.Shown;
    }

    public void RequestFrame()
    {
        Requests++;
        IsFrameWanted = true;
    }

    /// <summary>Tells that it is time for the frame that was asked for.</summary>
    public void TellFrame(double milliseconds) => TellFrame(milliseconds, 8);

    /// <summary>Tells that it is time for the frame that was asked for, on a display with an interval in milliseconds.</summary>
    public void TellFrame(double milliseconds, double interval)
    {
        Assert.IsTrue(IsFrameWanted, "Nobody has asked for a frame.");
        IsFrameWanted = false;
        sink.FrameDue(new FrameTiming(TimeSpan.FromMilliseconds(milliseconds), TimeSpan.FromMilliseconds(interval)));
    }

    public void SetCursor(CursorShape cursor)
    {
    }

    public void SetTextInput(in TextInputRequest? textRequest)
    {
    }

    public void SetResponding(bool isResponding) => Responding.Add(isResponding);

    public void Resize(double width, double height)
    {
        var next = ScriptedPlatform.CreateMetrics(new SizeF64(width, height));
        Metrics = next;
        sink.Resized(next);
    }

    public void Dispose()
    {
        platform.Windows.Remove(this);
        platform.Log.Add($"Close {Request.Title}");
        platform.Closed?.Invoke(this);
    }
}

/// <summary>A clock that a test moves. Timers fire inside of <see cref="Advance"/>.</summary>
internal sealed class ManualTime : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<Timer> _timers = [];
    private long _now = 1000;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public int ActiveTimers
    {
        get
        {
            lock (_lock)
            {
                return _timers.Count(static timer => timer.Due != long.MaxValue);
            }
        }
    }

    public override long GetTimestamp() => Volatile.Read(ref _now);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Assert.AreEqual(Timeout.InfiniteTimeSpan, period);
        var timer = new Timer(this, () => callback(state));
        timer.Change(dueTime, period);
        lock (_lock)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    public void Advance(TimeSpan time)
    {
        var now = Interlocked.Add(ref _now, time.Ticks);
        Timer[] due;
        lock (_lock)
        {
            due = [.. _timers.Where(timer => timer.Due <= now)];
        }

        foreach (var timer in due)
        {
            timer.Due = long.MaxValue;
            timer.Fire();
        }
    }

    private sealed class Timer(ManualTime time, Action fire) : ITimer
    {
        public long Due = long.MaxValue;

        public Action Fire => fire;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Due = dueTime < TimeSpan.Zero ? long.MaxValue : time.GetTimestamp() + dueTime.Ticks;
            return true;
        }

        public void Dispose() => Due = long.MaxValue;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return default;
        }
    }
}
