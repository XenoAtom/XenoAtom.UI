// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using XenoAtom.UI.Mcp.Agents;

namespace XenoAtom.UI.Mcp.Offline;

/// <summary>
/// The clock of an application without a window. It goes with the real time, so that the network, files and timers of others work as always. A gesture of an agent moves it forward
/// besides that: the application sees the whole time of the gesture, and nobody waits for it.
/// </summary>
internal sealed class OfflineClock : PlayedClock, IPlayedClock, IDisposable
{
    // What comes later is looked at again then. A timer of .NET takes no longer time than 49 days.
    private static readonly TimeSpan s_longestWait = TimeSpan.FromHours(1);

    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly DateTimeOffset _startDate = DateTimeOffset.UtcNow;
    private readonly Lock _lock = new();
    private readonly Timer _timer;
    private long _skipped;

    public OfflineClock()
    {
        _timer = new Timer(static clock => ((OfflineClock)clock!).Run(), this, Timeout.Infinite, Timeout.Infinite);
        TimerSet = _ => Schedule();
    }

    /// <summary>Gets or sets what is called on any thread after the clock was moved.</summary>
    public Action? Moved { get; set; }

    public override TimeSpan Now => Stopwatch.GetElapsedTime(_start) + new TimeSpan(Interlocked.Read(ref _skipped));

    public override DateTimeOffset GetUtcNow() => _startDate + Now;

    /// <summary>Rounded up to what a wait can measure: one that ends too early would look at the clock again and again.</summary>
    public override TimeSpan? GetWait(TimeSpan time)
    {
        var wait = time - Now;
        return wait <= TimeSpan.Zero ? TimeSpan.Zero : wait >= s_longestWait ? s_longestWait : TimeSpan.FromMilliseconds(Math.Ceiling(wait.TotalMilliseconds));
    }

    public void Skip(TimeSpan time)
    {
        Interlocked.Add(ref _skipped, time.Ticks);
        Moved?.Invoke();
        Run();
    }

    public void Dispose() => _timer.Dispose();

    private void Run()
    {
        RunDueTimers();
        Schedule();
    }

    private void Schedule()
    {
        // Together, or an older answer could take the place of an earlier time.
        lock (_lock)
        {
            _timer.Change(NextTimer is { } next ? GetWait(next)!.Value : Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }
}
