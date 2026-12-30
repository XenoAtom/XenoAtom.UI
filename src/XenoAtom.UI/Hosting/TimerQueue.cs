// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;

namespace XenoAtom.UI.Hosting;

/// <summary>The timers of an application that run. They have one of the system together, which is set to the first time that is due.</summary>
internal sealed class TimerQueue(Application application) : IDisposable
{
    // Few run at the same time: a tooltip, a search, a message. In the order in which they were started.
    private UnsafeList<UITimer> _timers = new();
    private ITimer? _timer;
    private TimeSpan? _due;

    /// <summary>Gets whether no timer runs.</summary>
    public bool IsEmpty => _timers.Count == 0;

    public void Add(UITimer timer)
    {
        application.Dispatcher.VerifyAccess();

        // Of two that are due at the same time, the one that was started first comes first.
        _timers.Remove(timer);
        _timers.Add(timer);
        SetTimer();
    }

    public void Remove(UITimer timer)
    {
        application.Dispatcher.VerifyAccess();
        if (_timers.Remove(timer))
        {
            timer.Forget();
            SetTimer();
        }
    }

    public void Dispose()
    {
        foreach (var timer in _timers.AsSpan())
        {
            timer.Forget();
        }

        _timers.Clear();
        _timer?.Dispose();
    }

    private void Run()
    {
        // One that is started now, or repeats, is due later than this.
        var now = ApplicationInfo.GetTime(application.TimeProvider);
        _due = null;
        try
        {
            while (FindFirst() is { } first && first.Due <= now)
            {
                first.Tick(now);
            }
        }
        finally
        {
            // After one that fails, the others that are due run in the next turn.
            SetTimer();
        }
    }

    private UITimer? FindFirst()
    {
        UITimer? first = null;
        foreach (var timer in _timers.AsSpan())
        {
            if (first is null || timer.Due < first.Due)
            {
                first = timer;
            }
        }

        return first;
    }

    private void SetTimer()
    {
        var due = FindFirst()?.Due;
        if (due == _due)
        {
            return;
        }

        _due = due;
        if (due is not { } next)
        {
            _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        // The timers of the system count whole milliseconds. One that comes too early would only set it again.
        var rest = next - ApplicationInfo.GetTime(application.TimeProvider);
        rest = TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling(rest.TotalMilliseconds), 0, int.MaxValue));
        _timer ??= application.TimeProvider.CreateTimer(static queue => ((TimerQueue)queue!).Post(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timer.Change(rest, Timeout.InfiniteTimeSpan);
    }

    // On a thread of the system. The application can have ended meanwhile, and then nobody runs it.
    private void Post() => application.Loop.Post(static queue => queue.Run(), this);
}
