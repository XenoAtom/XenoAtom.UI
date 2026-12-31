// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Looks;

/// <summary>Shows something, and calls a function again and again while it is in the window and has something to do. In an app, a thread or a service measures instead.</summary>
internal sealed class Measuring : Component
{
    private readonly Visual _content;
    private readonly UITimer _timer;
    private bool _runs = true;

    public Measuring(TimeSpan interval, Action measure, Visual content)
    {
        _content = content;
        _timer = new UITimer(interval, measure) { IsRepeating = true };
    }

    // Without something to do there is no timer, so the computer can rest.
    public Measuring(TimeSpan interval, Action measure, Func<bool> runs, Visual content)
        : this(interval, measure, content) => this.Watch(runs, isRunning =>
        {
            _runs = isRunning;
            SetTimer();
        });

    protected override Visual Build() => _content;

    protected override void OnAttached() => SetTimer();

    protected override void OnDetached() => _timer.Stop();

    private void SetTimer()
    {
        if (_runs)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }
}
