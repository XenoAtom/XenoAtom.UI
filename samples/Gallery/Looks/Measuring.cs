// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Gallery.Looks;

/// <summary>Shows something, and calls a function again and again while it is in the window. In an app, a thread or a service measures instead.</summary>
internal sealed class Measuring : Component
{
    private readonly Visual _content;
    private readonly UITimer _timer;

    public Measuring(TimeSpan interval, Action measure, Visual content)
    {
        _content = content;
        _timer = new UITimer(interval, measure) { IsRepeating = true };
    }

    protected override Visual Build() => _content;

    protected override void OnAttached() => _timer.Start();

    protected override void OnDetached() => _timer.Stop();
}
