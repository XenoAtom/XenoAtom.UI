// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Does something at once, and again and again while it is held.</summary>
internal sealed class HoldRepeat
{
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(60);

    private readonly Visual _owner;
    private readonly Action _act;
    private readonly UITimer _timer;

    // When the person has pressed, or null for a program.
    private TimeSpan? _actedAt;

    /// <summary>Initializes a new instance of the <see cref="HoldRepeat"/> class.</summary>
    /// <param name="owner">The visual that is held.</param>
    /// <param name="act">What to do. It is called while the pointer is away too, and does nothing then.</param>
    public HoldRepeat(Visual owner, Action act)
    {
        (_owner, _act) = (owner, act);
        _timer = new UITimer(s_delay, Repeat) { IsRepeating = true };
    }

    public void Start()
    {
        // The timer runs before the app hears of the press: the app can remove the control, and this stops it.
        _actedAt = _owner.SystemWindow?.PersonActedAt;
        _timer.Interval = s_delay;
        _timer.Start();
        _timer.Interval = s_interval;
        _act();
    }

    public void Stop() => _timer.Stop();

    private void Repeat()
    {
        if (_owner.SystemWindow is not { } window)
        {
            return;
        }

        // Who holds the button does this, and not the timer.
        var actedAt = window.PersonActedAt;
        window.PersonActedAt = _actedAt;
        try
        {
            _act();
        }
        finally
        {
            window.PersonActedAt = actedAt;
        }
    }
}
