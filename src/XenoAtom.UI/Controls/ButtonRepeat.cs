// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// Presses a <see cref="Button"/> again and again while the pointer holds it. Only <see cref="Button.IsRepeating"/> makes one, so an app without such a button has none of
/// this code. A held key needs none of it: the system repeats it.
/// </summary>
internal sealed class ButtonRepeat
{
    private static readonly TimeSpan s_delay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(60);

    private readonly Button _button;
    private readonly UITimer _timer;

    public ButtonRepeat(Button button)
    {
        _button = button;
        _timer = new UITimer(s_delay, Tick) { IsRepeating = true };
    }

    public void Start()
    {
        // The timer runs before the app hears of the press: the app can remove the button, and this stops it.
        _timer.Interval = s_delay;
        _timer.Start();
        _timer.Interval = s_interval;
        _button.Act();
    }

    public void Stop() => _timer.Stop();

    private void Tick()
    {
        // A pointer that has left the button can come back.
        if (_button.IsPressed)
        {
            _button.Act();
        }
    }
}
