// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Sdl;

/// <summary>
/// Says when it is time for the next frame of a window, so that at most one waits for the display. SDL does not tell when the display takes an image, so this follows the
/// clock in the rhythm of the display. Some drivers tell when a frame was shown, which is later: then this finds the frames that wait. After a rest the next frame is due at once.
/// </summary>
internal sealed class FramePace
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

    // A display that is a little slower than the system says needs no other rate. One that is much slower is none that shows the window.
    private const double MinSlowness = 1.25;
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

    // So many frames in a row have to say that the display is slower than the system says. The GPU can also need long for one or two.
    private const int MinSlowFrames = 3;

    // The clock is a little off the display. So a frame that is late by nearly a refresh has left one out.
    private const double LateTolerance = .1;

    // When the frame that comes next was due.
    private TimeSpan? _due;

    // When the display has shown the last frame that somebody has told about, and the frames that said that it is slow, with the shortest time of them.
    private TimeSpan? _shown;
    private long _shownFrame;
    private int _slowFrames;
    private TimeSpan _slowest;

    // How many frames waited behind the first of these, how much later they were shown than the window has given them, and when it has given the last one.
    private int _firstWaiting;
    private TimeSpan _behind;
    private TimeSpan _shownPresented;

    // Frames that follow a measured rate are shown at this rate, also when it was wrong. So it ends, and the next frames measure it again. A rate that is right is found again at once, and
    // then holds for longer and longer.
    private TimeSpan _slowEnd;
    private TimeSpan _slowPause = s_slowTime;

    // What a frame needs that waits for no other one. With a compositor this can be more than one refresh.
    private TimeSpan _usual;

    // A driver that takes this part of an interval for a frame has waited for an image.
    private const double LongWait = .25;

    // When the next refresh can be left out because the driver waits. Some drivers wait as long after it: then it comes less and less often, because a motion shows it.
    private const int MinFramesWithoutWait = 5;
    private static readonly TimeSpan s_maxPause = TimeSpan.FromSeconds(64);
    private TimeSpan _nextCatchUp;
    private TimeSpan _catchUpPause = s_slowTime;
    private int _framesSinceCatchUp = MinFramesWithoutWait;

    // A window system that asks for a frame nearly when it was expected is in the same rhythm, which follows it by this part of the difference.
    private const double MaxUneven = .25;
    private const double Correction = .125;

    /// <summary>Gets or sets the time between two refreshes of the display. What was measured belongs to the one before.</summary>
    public TimeSpan Interval
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                (_slowUntil, _slowEnd, _slowPause, _slowFrames, _shown, _lastWaited) = (default, default, s_slowTime, 0, null, null);
                (_nextCatchUp, _catchUpPause, _framesSinceCatchUp) = (default, s_slowTime, MinFramesWithoutWait);
                _next = _last is { } last ? last + value : default;
            }
        }
    }

    /// <summary>Gets whether a frame that is presented now does not wait behind another one.</summary>
    public bool CanPresent(TimeSpan now) => now >= _next && (_lateSince is null || now >= _retryAt);

    /// <summary>Gets when the next frame is due that something has asked for. A frame that comes between moves it.</summary>
    public TimeSpan GetNext(TimeSpan requested)
        => _lateSince is not null ? Max(_retryAt, _next) : Max(Max(requested, _next), _last is { } last ? last + Interval : requested);

    /// <summary>
    /// Gets how many refreshes the last frame was after the one before. This can be more than one, because the window leaves out what nobody needs. Such frames say
    /// nothing about how fast the display is. What moves in each refresh finds out.
    /// </summary>
    public int Refreshes { get; private set; } = 1;

    /// <summary>Begins a frame that was due at a time, also when the window then needs none. After a long pause the rhythm starts again.</summary>
    /// <returns>When the frame begins in the rhythm.</returns>
    public TimeSpan Begin(TimeSpan due, TimeSpan now)
    {
        var start = now - due < Interval ? due : now;
        _last = start;

        // A new try for a frame that got no image is still the same frame.
        _due = _lateSince is null ? start : _due;
        return start;
    }

    /// <summary>The window has had its turn after <see cref="Begin"/>. Without a frame by now it needs none for this refresh, and one that comes later has a time of its own.</summary>
    public void EndTurn() => _due = _lateSince is null ? null : _due;

    /// <summary>The pointer has moved. The next frames follow it.</summary>
    public void OnPointerMoved() => _isFollowingPointer = true;

    /// <summary>The window system has got a frame.</summary>
    /// <param name="given">When the window gave the frame, before it was drawn.</param>
    /// <param name="now">The time now.</param>
    /// <param name="wait">How long the frame has waited in the driver.</param>
    /// <param name="waiting">How many frames before this one the display has not shown yet, or <see langword="null"/> when nobody knows it.</param>
    public void OnPresented(TimeSpan given, TimeSpan now, TimeSpan wait, int? waiting = null)
    {
        if (waiting is 0 or 1 && _lateSince is { } since)
        {
            // Metal has no image for a millisecond now and then, also when the display has shown all frames before. This is no refresh, so the rhythm stays, as with a driver that waits itself.
            (wait, _last, _lateSince) = (wait + (given - since), _due, null);
        }

        var hasWaited = wait > Interval * LongWait;

        // It counts from when there was room for a frame, because a drag leaves some time before that. Less than a whole refresh is a thread that woke up late.
        Refreshes = 1 + Math.Max(0, (int)((((_due ?? given) - _next) / GetInterval(_next)) + LateTolerance));
        _due = null;
        var start = _last is { } last && now >= last && now - last < Interval ? last : now;
        var interval = GetInterval(now);
        var next = _isFollowingPointer ? interval * (1 + Slack) : interval;
        if (Refreshes > 1)
        {
            // An image that was free later came with a refresh of the display.
            (start, _lastWaited) = (_lateSince is null ? start : now, null);
        }
        else if (_lateSince is null && hasWaited)
        {
            // The driver has waited for an image itself. It came with a refresh, as below, but some drivers wait each time, whatever this does. So the rhythm stays until a refresh is
            // left out.
            if (_framesSinceCatchUp < MinFramesWithoutWait)
            {
                _catchUpPause = GetLongerPause(_catchUpPause);
                (_nextCatchUp, _framesSinceCatchUp) = (now + _catchUpPause, MinFramesWithoutWait);
            }

            if (_lastWaited is { } waited && now - waited is var time && time > Interval * (2 - MinSlowness) && time < Interval * MaxSlowness && now >= _nextCatchUp)
            {
                if (time > Interval * MinSlowness)
                {
                    FollowRate(time, now);
                }

                (_lastWaited, _nextCatchUp, _framesSinceCatchUp) = (null, now + s_slowTime, 0);
                (start, next) = (now, time * 2);
            }
            else
            {
                _lastWaited = now;
            }
        }
        else if (_lateSince is not null)
        {
            // The image came with a refresh of the display, and the one of the last frame too.
            start = now;
            if (_lastWaited is { } waited && now - waited is var time && time > Interval && time < Interval * MaxSlowness)
            {
                // All images wait. One refresh without a new one, and one less waits from then on.
                FollowRate(time, now);
                _lastWaited = null;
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
            if (_framesSinceCatchUp < MinFramesWithoutWait && ++_framesSinceCatchUp == MinFramesWithoutWait)
            {
                _catchUpPause = s_slowTime;
            }
        }

        _last = start;
        _next = start + next;
        (_lateSince, _isFollowingPointer) = (null, false);
    }

    /// <summary>
    /// The window system asks for the next frame, which it does with a refresh. So this is the rhythm, and not the clock: a frame that waits for both comes too late for a refresh again
    /// and again.
    /// </summary>
    public void OnWanted(TimeSpan now)
    {
        if (_last is not { } last)
        {
            return;
        }

        // The thread hears of it a little later each time. What moves follows the rhythm without that.
        var expected = last + (Interval * Math.Max(1, Math.Round((now - last) / Interval)));
        var late = now - expected;
        var start = late.Duration() < Interval * MaxUneven ? expected + (late * Correction) : now;

        // One that asks at once and without an end has no display.
        _next = Max(start, last + (Interval * .5));
        _last = _next - Interval;
    }

    /// <summary>Nothing waits for an image any more: the window is hidden, or its picture is the one that it shows already.</summary>
    public void EndLate() => (_lateSince, _due) = (null, null);

    /// <summary>There was no image for a frame. One gets free with a refresh of the display, and nobody tells when that is.</summary>
    /// <param name="given">When the window gave the frame.</param>
    /// <param name="now">The time now.</param>
    public void OnLate(TimeSpan given, TimeSpan now)
    {
        _lateSince ??= given;
        _due ??= given;
        var time = now - _lateSince.Value;
        _retryAt = now + (time < Interval * 2 ? s_retry : time < s_blocked ? Interval : s_blockedRetry);
    }

    /// <summary>An image is free after there was none. Not each surface tells it, and with one that does, no time is lost until the next try.</summary>
    public void OnImageReady(TimeSpan now) => _retryAt = now;

    /// <summary>
    /// The display has shown a frame. Nobody has to tell this, and it can come some frames later. When the display is slower than the system says, this finds it before all images
    /// wait.
    /// </summary>
    /// <param name="frame">The number of the frame. One can be missing, because no driver has to tell about each.</param>
    /// <param name="waiting">How many frames the window system has got after it.</param>
    /// <param name="refreshes">The <see cref="Refreshes"/> of the frame.</param>
    /// <param name="presented">When the window system got the frame.</param>
    /// <param name="shown">When the display showed it.</param>
    /// <param name="now">The time now.</param>
    public void OnShown(long frame, int waiting, int refreshes, TimeSpan presented, TimeSpan shown, TimeSpan now)
    {
        var (last, delay, isNext) = (_shown, shown - presented, frame == _shownFrame + 1);
        var given = presented - _shownPresented;
        (_shown, _shownFrame, _shownPresented) = (shown, frame, presented);
        if (last is not { } before || presented - before > Interval * 1.5)
        {
            // After a rest nothing waits.
            (_usual, _slowFrames) = (delay, 0);
            return;
        }

        _usual = delay < _usual ? delay : _usual;
        var time = shown - before;
        if (!isNext || refreshes > 1 || presented >= before || time < Interval * MinSlowness || time > Interval * MaxSlowness)
        {
            _slowFrames = 0;
            return;
        }

        // This one was there when the display showed the one before. So the time between them is the one of the display.
        if (_slowFrames++ == 0)
        {
            (_slowest, _behind, _firstWaiting) = (time, default, waiting);
        }

        _slowest = time < _slowest ? time : _slowest;
        _behind += time - given;
        if (_slowFrames < MinSlowFrames)
        {
            return;
        }

        if (now >= _slowUntil)
        {
            // A slow display falls behind what it is given, and more and more frames wait. An uneven one shows some frames late, and some drivers tell when a later frame has replaced one,
            // which is the rate of the window.
            if (_behind < Interval || waiting <= _firstWaiting)
            {
                return;
            }

            // It was not known. Some refreshes without a new frame, and nothing waits any more.
            _next = Max(_next, (_last ?? now) + (_slowest * (1 + Math.Clamp((int)Math.Round((delay - _usual) / _slowest), 0, 3))));
        }

        FollowRate(_slowest, now);
        _slowFrames = 0;
    }

    /// <summary>Follows a measured rate for a time. The same one again makes this longer, until it is time to measure without it.</summary>
    private void FollowRate(TimeSpan interval, TimeSpan now)
    {
        if (now >= _slowUntil)
        {
            _slowPause = now - _slowEnd < s_slowTime ? GetLongerPause(_slowPause) : s_slowTime;
            _slowEnd = now + _slowPause;
        }

        (_slowInterval, _slowUntil) = (interval, now + s_slowTime < _slowEnd ? now + s_slowTime : _slowEnd);
    }

    private static TimeSpan GetLongerPause(TimeSpan pause) => pause * 2 < s_maxPause ? pause * 2 : s_maxPause;

    private TimeSpan GetInterval(TimeSpan now) => now < _slowUntil ? _slowInterval : Interval;

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
