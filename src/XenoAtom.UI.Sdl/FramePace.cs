// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Says when it is time for the next frame of a window, so that at most one waits for the display. SDL does not tell when the display takes an image, so this follows the
/// clock in the rhythm of the display. After a rest the next frame is due at once.
/// </summary>
internal struct FramePace
{
    /// <summary>
    /// While the pointer moves, the frames come this much slower than the display shows them. Now and then a frame comes shortly after a refresh and the next one shortly
    /// before it. Then two wait, and with the same rate it would stay so. This way the display catches up, and a hand does not notice that one refresh of 50 has no new picture.
    /// </summary>
    private const double Slack = .02;

    // How soon an image can be free after there was none.
    private static readonly TimeSpan s_retry = TimeSpan.FromMilliseconds(1);

    // When nothing gets free for so long, nobody sees the window, and the system does not say so.
    private static readonly TimeSpan s_blocked = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_blockedRetry = TimeSpan.FromMilliseconds(100);

    // A display that is slower than this part of what the system says is none that shows the window.
    private const int MaxSlowness = 8;

    // For how long the frames follow the measured rate. Nothing tells when the display gets faster again.
    private static readonly TimeSpan s_slowTime = TimeSpan.FromSeconds(1);

    // When the last frame was due. The next ones follow it.
    private TimeSpan? _last;

    // When the display has room for the next one.
    private TimeSpan _next;

    // Since when there is no image, and when it is worth a new try.
    private TimeSpan? _lateSince;
    private TimeSpan _retryAt;
    private bool _isFollowingPointer;

    // When the last frame came that had to wait for an image, and how often the display takes one when it is slower than the system says.
    private TimeSpan? _lastWaited;
    private TimeSpan _slowInterval;
    private TimeSpan _slowUntil;

    public FramePace()
    {
    }

    /// <summary>Gets or sets the time between two refreshes of the display.</summary>
    public TimeSpan Interval { get; set; }

    /// <summary>Gets whether a frame that is presented now does not wait behind another one.</summary>
    public readonly bool CanPresent(TimeSpan now) => now >= _next && (_lateSince is null || now >= _retryAt);

    /// <summary>Gets when the next frame is due that something has asked for. A frame that comes between moves it.</summary>
    public readonly TimeSpan GetNext(TimeSpan requested)
        => _lateSince is not null ? _retryAt : Max(Max(requested, _next), _last is { } last ? last + Interval : requested);

    /// <summary>Begins a frame that was due at a time. After a long pause the rhythm starts again.</summary>
    /// <returns>When the frame begins in the rhythm.</returns>
    public TimeSpan Begin(TimeSpan due, TimeSpan now)
    {
        var start = now - due < Interval ? due : now;
        _last = start;
        return start;
    }

    /// <summary>The pointer has moved. The next frames follow it.</summary>
    public void OnPointerMoved() => _isFollowingPointer = true;

    /// <summary>The window system has got a frame.</summary>
    public void OnPresented(TimeSpan now)
    {
        var start = _last is { } last && now >= last && now - last < Interval ? last : now;
        var interval = now < _slowUntil ? _slowInterval : Interval;
        var next = _isFollowingPointer ? interval * (1 + Slack) : interval;
        if (_lateSince is not null)
        {
            // The image came with a refresh of the display, and the one of the last frame too.
            start = now;
            if (_lastWaited is { } waited && now - waited is var time && time > Interval && time < Interval * MaxSlowness)
            {
                // All images wait. One refresh without a new one, and one less waits from then on.
                (_slowInterval, _slowUntil, _lastWaited) = (time, now + s_slowTime, null);
                next = time * 2;
            }
            else
            {
                _lastWaited = now;
            }
        }
        else
        {
            _lastWaited = null;
        }

        _last = start;
        _next = start + next;
        (_lateSince, _isFollowingPointer) = (null, false);
    }

    /// <summary>There was no image for a frame. One gets free with a refresh of the display, and nobody tells when that is.</summary>
    public void OnLate(TimeSpan now)
    {
        _lateSince ??= now;
        var time = now - _lateSince.Value;
        _retryAt = now + (time < Interval * 2 ? s_retry : time < s_blocked ? Interval : s_blockedRetry);
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
