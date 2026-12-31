// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>Calls a function on the UI thread after a time, once or again and again.</summary>
/// <remarks>
/// <code>
/// var search = new UITimer(TimeSpan.FromMilliseconds(300), Search);
/// search.Start();                                                 // A second call begins the time again
/// </code>
/// <para>What it does is an act of a program, not of a person. An exception goes to <see cref="Application.Failed"/>, and the other timers go on.</para>
/// <para>
/// The application keeps a timer while it runs, and what its function uses. So a visual with a timer that repeats stops it when it leaves the window. All
/// timers together have one of the system, and nothing runs while none of them does.
/// </para>
/// </remarks>
public sealed class UITimer
{
    private readonly Action _tick;
    private TimerQueue? _queue;

    /// <summary>Initializes a new instance of the <see cref="UITimer"/> class. <see cref="Start"/> starts it.</summary>
    /// <param name="interval">The time until it calls the function.</param>
    /// <param name="tick">The function.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tick"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="interval"/> is not positive.</exception>
    public UITimer(TimeSpan interval, Action tick)
    {
        ArgumentNullException.ThrowIfNull(tick);
        _tick = tick;
        Interval = interval;
    }

    /// <summary>Gets or sets the time until it calls the function, and between two calls. A timer that runs uses a new value from its next start or call on.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public TimeSpan Interval
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            field = value;
        }
    }

    /// <summary>
    /// Gets whether it calls the function again and again. When the application was busy for longer than <see cref="Interval"/>, it is called once for this time. By
    /// default <see langword="false"/>.
    /// </summary>
    public bool IsRepeating { get; init; }

    /// <summary>Gets whether it runs.</summary>
    public bool IsRunning => _queue is not null;

    /// <summary>Gets when it calls the function next, on the clock of the application.</summary>
    internal TimeSpan Due { get; private set; }

    /// <summary>Starts the timer. When it runs already, its time begins again.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread of an application.</exception>
    public void Start()
    {
        var application = Application.Current;
        if (_queue is not null && !ReferenceEquals(_queue, application.Timers))
        {
            throw new InvalidOperationException("The timer runs in another application.");
        }

        Due = ApplicationInfo.GetTime(application.TimeProvider) + Interval;
        _queue = application.Timers;
        _queue.Add(this);
    }

    /// <summary>Stops the timer. The function is not called any more, also when it was due.</summary>
    /// <exception cref="InvalidOperationException">The timer runs, and the calling thread is not its UI thread.</exception>
    public void Stop() => _queue?.Remove(this);

    /// <summary>It is due. A timer that repeats goes on from the time at which it was due, so it does not become late little by little.</summary>
    internal void Tick(TimeSpan now)
    {
        if (IsRepeating)
        {
            var late = now - Due;
            Due += Interval * (Math.Floor(late / Interval) + 1);
            if (Due <= now)
            {
                // Rounding must not give a second call for the same time.
                Due = now + Interval;
            }
        }
        else
        {
            _queue!.Remove(this);
        }

        _tick();
    }

    internal void Forget() => _queue = null;
}
