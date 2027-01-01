// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;

namespace XenoAtom.UI.Metal;

/// <summary>Notes when the display shows the frames of a window. Metal tells it on a thread of its own, also after the window has gone.</summary>
internal sealed class ShownFrames : IDisposable
{
    // More frames never wait for the display, and nobody needs the times of so many old ones.
    private const int MaxCount = 16;

    private readonly object _lock = new();
    private readonly (nuint Drawable, long Frame, long FrameId)[] _given = new (nuint, long, long)[MaxCount];
    private readonly Queue<(long Frame, long FrameId, long Timestamp)> _shown = new(MaxCount);
    private readonly MTLDrawablePresentedHandler _handler;
    private long _last;

    public ShownFrames() => _handler = new MTLDrawablePresentedHandler(drawable => OnShown(drawable.DrawableID(), drawable.PresentedTime()));

    /// <summary>Gets how many frames the display has not shown yet. One that the system has left out does not count.</summary>
    public int Waiting
    {
        get
        {
            lock (_lock)
            {
                var count = 0;
                foreach (ref readonly var given in _given.AsSpan())
                {
                    count += given.Frame != 0 ? 1 : 0;
                }

                return count;
            }
        }
    }

    /// <summary>Called before a frame is presented.</summary>
    /// <param name="drawable">Its image.</param>
    /// <param name="frame">The number of the frame for <see cref="TryRead"/>.</param>
    /// <param name="frameId">The number that the application has given it.</param>
    public void Watch(MTLDrawableProtocol drawable, long frame, long frameId)
    {
        Add(drawable.DrawableID(), frame, frameId);
        drawable.AddPresentedHandler(_handler);
    }

    internal void Add(nuint drawable, long frame, long frameId)
    {
        lock (_lock)
        {
            _given[frame % MaxCount] = (drawable, frame, frameId);
        }
    }

    /// <summary>The device of the frames is lost, or one of them has failed. Nobody may ever tell that the display has shown them.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            _given.AsSpan().Clear();
        }
    }

    /// <summary>The display has shown an image, or the system has left it out.</summary>
    /// <param name="drawable">The number of the image, which each one has once.</param>
    /// <param name="time">The seconds on the clock of the system, or 0 when nobody has seen it.</param>
    internal void OnShown(nuint drawable, double time)
    {
        lock (_lock)
        {
            foreach (ref var given in _given.AsSpan())
            {
                if (given.Frame != 0 && given.Drawable == drawable)
                {
                    // Who reads gets them in their order, so one that comes too late is left out.
                    if (time > 0 && given.Frame > _last)
                    {
                        _last = given.Frame;
                        if (_shown.Count == MaxCount)
                        {
                            _shown.Dequeue();
                        }

                        // Both clocks count from the start of the computer.
                        _shown.Enqueue((given.Frame, given.FrameId, (long)(time * Stopwatch.Frequency)));
                    }

                    given = default;
                    return;
                }
            }
        }
    }

    /// <summary>Reads the next frame that the display has shown, without waiting.</summary>
    public bool TryRead(out long frame, out long frameId, out long timestamp)
    {
        lock (_lock)
        {
            var isRead = _shown.TryDequeue(out var shown);
            (frame, frameId, timestamp) = shown;
            return isRead;
        }
    }

    /// <summary>Lets the handler go. Metal keeps it for the frames that it still has, and what it says then goes nowhere.</summary>
    public void Dispose() => _handler.Dispose();
}
