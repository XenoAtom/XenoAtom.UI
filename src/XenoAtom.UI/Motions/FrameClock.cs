// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;

namespace XenoAtom.UI;

/// <summary>Asks a window for frames while something reads <see cref="Clock.Seconds"/>. When nobody has read it since the last frame, nobody asks for the next.</summary>
internal sealed class FrameClock(Application application)
{
    private readonly TimeSpan _start = ApplicationInfo.GetTime(application.TimeProvider);
    private readonly State<double> _seconds = new(0);
    private bool _isWanted;

    // The one that was asked, until it answers.
    private WindowView? _asked;

    public double Read()
    {
        // The setting is a dependency too, so everything goes on when the user wants motion again.
        if (Run.Current is not null && !application.TracksReducedMotion)
        {
            _isWanted = true;
        }

        return _seconds.Value;
    }

    /// <summary>Lets the current run go again in the next frame, also when the user wants less motion: for what follows a scroll of the hand.</summary>
    public void Follow()
    {
        _isWanted = true;
        _ = _seconds.Value;
    }

    /// <summary>Called at the end of a turn.</summary>
    public void Update()
    {
        if (!_isWanted || (_asked is { Window: { IsHidden: false } window } asked && ReferenceEquals(window.View, asked)))
        {
            return;
        }

        _asked = null;
        for (var i = 0; i < application.Windows.Count; i++)
        {
            if (application.Windows[i] is { IsHidden: false, View: { } view })
            {
                _asked = view;
                view.RequestTick();
                break;
            }
        }
    }

    /// <summary>It is time for the next frame.</summary>
    public void Tick(TimeSpan time)
    {
        // When the time is still the same, nobody hears of it and asks again.
        var seconds = Math.Max(_seconds.Value, (time - _start).TotalSeconds);
        (_isWanted, _asked) = (_isWanted && seconds == _seconds.Value, null);
        _seconds.Value = seconds;
    }
}
