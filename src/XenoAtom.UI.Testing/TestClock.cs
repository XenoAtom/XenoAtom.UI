// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Testing;

/// <summary>A clock that stands still until a test moves it.</summary>
/// <remarks>Any thread can read it and create a timer. Only the thread of the test moves it and runs timers.</remarks>
internal sealed class TestClock : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<TestTimer> _timers = [];
    private long _now;
    private long _lastOrder;

    /// <summary>Gets when the test begins. It is the same in each run, so a picture with a date is too.</summary>
    public DateTimeOffset Start { get; init; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Called on any thread when a timer is due at once, so nobody would look after it.</summary>
    public Action? TimerIsDue { get; set; }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <summary>Gets the time since the start.</summary>
    public TimeSpan Now => new(Interlocked.Read(ref _now));

    /// <summary>Gets when the next timer runs, or <see langword="null"/> when there is none.</summary>
    public TimeSpan? NextTimer
    {
        get
        {
            lock (_lock)
            {
                return FindNext() is { } timer ? new TimeSpan(timer.Due) : null;
            }
        }
    }

    public bool HasDueTimer => NextTimer is { } next && next <= Now;

    public override long GetTimestamp() => Interlocked.Read(ref _now);

    public override DateTimeOffset GetUtcNow() => Start + Now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new TestTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Sets the time. The timers until then have run already.</summary>
    public void MoveTo(TimeSpan time) => Interlocked.Exchange(ref _now, time.Ticks);

    /// <summary>
    /// Runs the timers that are due now: the first one first, and of several at the same time the one that was set first. One that they set for now runs in
    /// the next call.
    /// </summary>
    public void RunDueTimers()
    {
        long last;
        lock (_lock)
        {
            last = _lastOrder;
        }

        while (TakeDueTimer(last) is { } timer)
        {
            timer.Run();
        }
    }

    private TestTimer? TakeDueTimer(long lastOrder)
    {
        lock (_lock)
        {
            if (FindNext(lastOrder) is not { } timer || timer.Due > _now)
            {
                return null;
            }

            if (timer.Period > 0)
            {
                (timer.Due, timer.Order) = (Add(timer.Due, timer.Period), ++_lastOrder);
            }
            else
            {
                _timers.Remove(timer);
            }

            return timer;
        }
    }

    /// <summary>A timer can be set for the end of all times.</summary>
    private static long Add(long time, long ticks) => time > long.MaxValue - ticks ? long.MaxValue : time + ticks;

    private TestTimer? FindNext(long lastOrder = long.MaxValue)
    {
        TestTimer? next = null;
        foreach (var timer in _timers)
        {
            if (timer.Order <= lastOrder && (next is null || timer.Due < next.Due || (timer.Due == next.Due && timer.Order < next.Order)))
            {
                next = timer;
            }
        }

        return next;
    }

    private sealed class TestTimer(TestClock clock, TimerCallback callback, object? state) : ITimer
    {
        private readonly ExecutionContext? _context = ExecutionContext.Capture();
        private bool _isDisposed;

        public long Due { get; set; }

        public long Period { get; private set; }

        public long Order { get; set; }

        /// <summary>Runs the callback as a timer of .NET does: with the values of its creator, and in no context to which an await could come back.</summary>
        public void Run()
        {
            var outer = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                if (_context is null)
                {
                    callback(state);
                }
                else
                {
                    ExecutionContext.Run(_context, static timer => ((TestTimer)timer!).Call(), this);
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(outer);
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Verify(dueTime, nameof(dueTime));
            Verify(period, nameof(period));
            lock (clock._lock)
            {
                if (_isDisposed)
                {
                    return false;
                }

                clock._timers.Remove(this);
                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    return true;
                }

                (Due, Period, Order) = (Add(clock._now, dueTime.Ticks), period.Ticks, ++clock._lastOrder);
                clock._timers.Add(this);
            }

            if (dueTime == TimeSpan.Zero)
            {
                clock.TimerIsDue?.Invoke();
            }

            return true;

            static void Verify(TimeSpan time, string name)
            {
                if (time < TimeSpan.Zero && time != Timeout.InfiniteTimeSpan)
                {
                    throw new ArgumentOutOfRangeException(name, time, "A time is not negative.");
                }
            }
        }

        public void Dispose()
        {
            lock (clock._lock)
            {
                _isDisposed = true;
                clock._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return default;
        }

        private void Call() => callback(state);
    }
}
