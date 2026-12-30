// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// The time of a frame for everything that moves in it. The UI thread writes into a scene when a motion starts, but the first frame with it can come much
/// later, such as after a slow frame. A motion that nobody has seen has not started. So all motions of one scene are a batch, and its first frame says how
/// much later they start.
/// </summary>
/// <remarks>
/// The window thread has one for the frame that it draws, and shares what the last frame that was shown has decided. With it the UI thread knows where
/// everything is on the display, and sends a motion somewhere else from there.
/// </remarks>
internal sealed class MotionClock
{
    private UnsafeList<BatchDelay> _delays = new();

    // The batches up to this one were in a frame. While one is drawn, this is of the frames before.
    private long _lastBatch;

    // The time of the frame before.
    private TimeSpan _lastTime;

    /// <summary>Gets how far everything is scrolled.</summary>
    public ScrollPlaces Scrolls { get; } = new();

    /// <summary>Gets when the frame is seen, on the clock of the application.</summary>
    public TimeSpan Time { get; private set; }

    /// <summary>Gets the moment on the formulas of a batch.</summary>
    /// <param name="batch">The number of the batch.</param>
    /// <returns>The time, or the smallest one when no frame had it yet. Then everything in it is where it starts.</returns>
    public TimeSpan GetTime(long batch)
    {
        foreach (ref readonly var delay in _delays.AsSpan())
        {
            if (delay.Batch == batch)
            {
                return Time - delay.Delay;
            }
        }

        // One that is not in the list any more has ended.
        return IsNew(batch) ? TimeSpan.MinValue : Time;
    }

    /// <summary>Gets whether no frame had a batch yet.</summary>
    public bool IsNew(long batch) => batch > _lastBatch;

    public void CopyFrom(MotionClock other)
    {
        CopyTimeFrom(other);
        Scrolls.CopyFrom(other.Scrolls);
    }

    /// <summary>Adds what moves in another window, for a picture with both.</summary>
    public void Join(MotionClock other)
    {
        foreach (ref readonly var delay in other._delays.AsSpan())
        {
            _delays.Add(delay with { Delay = Time - other.Time + delay.Delay });
        }

        Scrolls.Join(other.Scrolls, Time - other.Time);
    }

    /// <summary>Goes back to the time of another one. What the user has scrolled meanwhile stays.</summary>
    public void CopyTimeFrom(MotionClock other)
    {
        (Time, _lastBatch) = (other.Time, other._lastBatch);
        _delays.Clear();
        foreach (ref readonly var delay in other._delays.AsSpan())
        {
            _delays.Add(delay);
        }
    }

    /// <summary>Begins a frame. Each batch in it is given to <see cref="Use"/>, and then comes <see cref="EndFrame"/>.</summary>
    /// <param name="time">When it is seen.</param>
    public void BeginFrame(TimeSpan time)
    {
        (_lastTime, Time) = (Time, time);
        foreach (ref var delay in _delays.AsSpan())
        {
            (delay.IsUsed, delay.IsNew, delay.Delay, delay.Late) = (false, false, delay.Delay + delay.Late, TimeSpan.Zero);
        }
    }

    /// <summary>
    /// The user sees the frame. When drawing it has taken long, such as the first one of a window, what began with it goes on from its first step in the next one.
    /// </summary>
    /// <param name="late">How much later than expected the user sees it, or zero.</param>
    public void MarkShown(TimeSpan late)
    {
        foreach (ref var delay in _delays.AsSpan())
        {
            delay.Late = delay.IsNew ? late : TimeSpan.Zero;
        }

        Scrolls.MarkShown(late);
    }

    /// <summary>Says that something of a batch is in the frame, and starts it when this is the first one.</summary>
    /// <param name="batch">The number of the batch.</param>
    /// <param name="start">When the UI thread wanted to start it.</param>
    /// <param name="latest">The latest start, about one frame before this one, so that the first frame shows the first step already.</param>
    /// <returns>The moment on the formulas of the batch.</returns>
    public TimeSpan Use(long batch, TimeSpan start, TimeSpan latest)
    {
        foreach (ref var delay in _delays.AsSpan())
        {
            if (delay.Batch == batch)
            {
                delay.IsUsed = true;
                return Time - delay.Delay;
            }
        }

        if (!IsNew(batch))
        {
            return Time;
        }

        // Until the frame before, the old motion has gone on, and a new one that begins with its speed is still close to it. Only the time after it is lost.
        var last = _lastTime > start ? _lastTime : start;
        var late = latest > last ? latest - last : TimeSpan.Zero;
        _delays.Add(new BatchDelay { Batch = batch, Delay = late, IsUsed = true, IsNew = true });
        return Time - late;
    }

    /// <summary>Ends the frame, and forgets the batches that are not in it any more.</summary>
    public void EndFrame()
    {
        var count = 0;
        foreach (ref readonly var delay in _delays.AsSpan())
        {
            _lastBatch = Math.Max(_lastBatch, delay.Batch);
            if (delay.IsUsed)
            {
                _delays.UnsafeGetRefAt(count++) = delay;
            }
        }

        while (_delays.Count > count)
        {
            _delays.Pop();
        }
    }

    private struct BatchDelay
    {
        public long Batch;
        public TimeSpan Delay;
        public bool IsUsed;

        /// <summary>Whether this is the first frame with it.</summary>
        public bool IsNew;

        /// <summary>What comes to the delay with the next frame. Until then the user sees the first step.</summary>
        public TimeSpan Late;
    }
}
