// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Does something at once, and again and again while it is held.</summary>
/// <param name="act">What to do. It is called while the pointer is away too, and does nothing then.</param>
internal sealed class HoldRepeat(Action act)
{
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(60);

    private readonly UITimer _timer = new(s_delay, act) { IsRepeating = true };

    public void Start()
    {
        // The timer runs before the app hears of the press: the app can remove the control, and this stops it.
        _timer.Interval = s_delay;
        _timer.Start();
        _timer.Interval = s_interval;
        act();
    }

    public void Stop() => _timer.Stop();
}
