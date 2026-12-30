// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>The clock of a <see cref="PlayedPlatform"/>. It keeps the timers, and somebody else says when they run.</summary>
/// <remarks>Any thread can read it and create a timer.</remarks>
internal abstract class PlayedClock : TimeProvider
{
    private readonly Lock _lock = new();
    private readonly List<PlayedTimer> _timers = [];
    private long _lastOrder;

    /// <summary>Called on any thread when a timer was set. It is due after this time.</summary>
    public Action<TimeSpan>? TimerSet { get; set; }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Gets the time since the start.</summary>
    public abstract TimeSpan Now { get; }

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

    /// <summary>Gets how long it takes in real time until a time of this clock, or <see langword="null"/> when it does not go by itself.</summary>
    public virtual TimeSpan? GetWait(TimeSpan time) => null;

    public override long GetTimestamp() => Now.Ticks;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new PlayedTimer(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>
    /// Runs the timers that are due now: the first one first, and of several at the same time the one that was set first. One that they set for now runs in
    /// the next call.
    /// </summary>
    public void RunDueTimers()
    {
        var last = LastOrder;
        while (TakeDueTimer(last) is { } timer)
        {
            timer.Run();
        }
    }

    /// <summary>Takes the same timers one after the other. What one does can still set or end those after it.</summary>
    protected IEnumerable<Action> TakeDueTimers()
    {
        var last = LastOrder;
        while (TakeDueTimer(last) is { } timer)
        {
            yield return timer.Run;
        }
    }

    private long LastOrder
    {
        get
        {
            lock (_lock)
            {
                return _lastOrder;
            }
        }
    }

    private PlayedTimer? TakeDueTimer(long lastOrder)
    {
        lock (_lock)
        {
            if (FindNext(lastOrder) is not { } timer || timer.Due > Now.Ticks)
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

    private PlayedTimer? FindNext(long lastOrder = long.MaxValue)
    {
        PlayedTimer? next = null;
        foreach (var timer in _timers)
        {
            if (timer.Order <= lastOrder && (next is null || timer.Due < next.Due || (timer.Due == next.Due && timer.Order < next.Order)))
            {
                next = timer;
            }
        }

        return next;
    }

    private sealed class PlayedTimer(PlayedClock clock, TimerCallback callback, object? state) : ITimer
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
                    ExecutionContext.Run(_context, static timer => ((PlayedTimer)timer!).Call(), this);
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

                (Due, Period, Order) = (Add(clock.Now.Ticks, dueTime.Ticks), period.Ticks, ++clock._lastOrder);
                clock._timers.Add(this);
            }

            clock.TimerSet?.Invoke(dueTime);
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
