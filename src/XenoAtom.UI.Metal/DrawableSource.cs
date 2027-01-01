// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Metal;

/// <summary>
/// Gets the images of a layer, so that the thread of the window never waits for one. <c>nextDrawable</c> has no way to ask whether one is free: it waits up to a second, and also when the
/// display has shown all frames before. So a thread calls it, which starts with the second frame.
/// </summary>
/// <remarks>
/// While something moves, the call takes more than a millisecond. So the thread then gets the next image as soon as a frame is given. When no frame takes it, it goes back after a moment:
/// a window at rest holds none, and its thread sleeps without a timer.
/// </remarks>
/// <param name="next">Waits for the next image and gives it with a reference that the caller releases, or 0 when none came.</param>
/// <param name="release">Gives an image back that nobody shows.</param>
/// <param name="end">Called once, when nothing calls <paramref name="next"/> any more. It can come on the thread of this object, some time after <see cref="Dispose"/>.</param>
internal sealed class DrawableSource(Func<(nint Drawable, Size32 Size)> next, Action<nint> release, Action end) : IDisposable
{
    // An image that is free comes from the other thread in some hundredths of a millisecond.
    private static readonly TimeSpan s_handOver = TimeSpan.FromMilliseconds(1);

    // Frames that follow each other so closely are a motion, and a caret that blinks is none.
    private const long MaxMotionStep = 50;

    private readonly object _lock = new();
    private Thread? _thread;
    private (nint Drawable, Size32 Size) _ready;

    // A frame wants an image, and the thread is in the call of the system.
    private bool _isWanted;
    private bool _isAsking;

    // What the running call gets is for a frame that nobody shows any more.
    private bool _isOld;

    // A frame was refused since the last image.
    private bool _isMissed;
    private bool _isFirst = true;
    private long _lastFrame = long.MinValue / 2;
    private bool _isDisposed;

    /// <summary>
    /// Gets or sets what is called when there is an image after <see cref="TryTake"/> had none, or when the system has given none and it is time to ask again. It comes on the thread of this
    /// object.
    /// </summary>
    public Action? Ready { get; set; }

    // The system gives no image after a second, and sometimes at once. The next try comes after this.
    private static readonly TimeSpan s_pause = TimeSpan.FromMilliseconds(100);

    /// <summary>Gets for how long an image waits for a frame that may come.</summary>
    internal TimeSpan Keep { get; init; } = TimeSpan.FromMilliseconds(100);

    /// <summary>Gets whether an image waits for a frame.</summary>
    internal bool HasImage
    {
        get
        {
            lock (_lock)
            {
                return _ready.Drawable != 0;
            }
        }
    }

    /// <summary>Takes the next image. The caller releases it.</summary>
    /// <param name="size">The size that it must have. One with another size goes back.</param>
    /// <param name="patience">How long to wait when none is free. It is at least the time that the other thread needs for one that is free.</param>
    /// <param name="drawable">The image.</param>
    /// <returns>Whether there is one. If not, the frame still wants it, until <see cref="Drop"/>.</returns>
    public bool TryTake(Size32 size, TimeSpan patience, out nint drawable)
    {
        if (_isFirst)
        {
            // All images of a new layer are free. A window with one picture, such as a tooltip, needs no thread.
            _isFirst = false;
            (drawable, var first) = next();
            if (drawable != 0 && first == size)
            {
                return true;
            }

            Release(drawable);
        }

        var start = Environment.TickCount64;
        while (true)
        {
            nint old;
            lock (_lock)
            {
                // A frame that is tried again knows already that no image was free.
                var time = _isMissed || patience > s_handOver ? patience : s_handOver;
                (drawable, var found) = _ready;
                _ready = default;
                if (drawable != 0 && found == size)
                {
                    return true;
                }

                old = drawable;
                Want();
                var rest = Math.Min(start + (long)time.TotalMilliseconds - Environment.TickCount64, int.MaxValue);
                if (old == 0 && (rest <= 0 || !Monitor.Wait(_lock, (int)rest)))
                {
                    _isMissed = true;
                    return false;
                }
            }

            Release(old);
        }
    }

    /// <summary>A frame has used its image. While something moves, the next one will need another soon.</summary>
    /// <param name="now">The time of the frame, in milliseconds.</param>
    public void Prepare(long now)
    {
        var isMoving = now - _lastFrame < MaxMotionStep;
        _lastFrame = now;
        if (isMoving)
        {
            lock (_lock)
            {
                Want();
            }
        }
    }

    /// <summary>No frame wants an image any more, or the next ones are others. One that is ready goes back, and so does the one that the thread still waits for.</summary>
    public void Drop()
    {
        nint drawable;
        lock (_lock)
        {
            drawable = _ready.Drawable;
            (_ready, _isWanted, _isMissed) = (default, false, false);
            _isOld = _isAsking;
        }

        Release(drawable);
    }

    /// <summary>Ends the thread. It does not wait for it: the thread can still be in the call of the system, and gives back what it gets there.</summary>
    public void Dispose()
    {
        bool hasThread;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            hasThread = _thread is not null;
            Monitor.PulseAll(_lock);
        }

        Drop();
        if (!hasThread)
        {
            end();
        }
    }

    // Called with the lock.
    private void Want()
    {
        if (_isDisposed || _isWanted)
        {
            return;
        }

        _isWanted = true;
        if (_thread is null)
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "XenoAtom.UI images" };
            _thread.Start();
        }
        else
        {
            Monitor.PulseAll(_lock);
        }
    }

    private void Release(nint drawable)
    {
        if (drawable != 0)
        {
            release(drawable);
        }
    }

    private void Run()
    {
        while (WaitUntilWanted(out var unused))
        {
            if (unused != 0)
            {
                Release(unused);
                continue;
            }

            var image = next();
            Action? ready = null;
            lock (_lock)
            {
                if (image.Drawable == 0 && !_isOld && !_isDisposed)
                {
                    Monitor.Wait(_lock, s_pause);
                }

                (_isAsking, var isOld) = (false, _isOld);
                _isOld = false;
                if (!isOld)
                {
                    // Without an image, a frame that still waits asks again.
                    _isWanted = false;
                    if (!_isDisposed)
                    {
                        (_ready, image) = (image, default);
                        ready = _isMissed ? Ready : null;
                        _isMissed = false;
                        Monitor.PulseAll(_lock);
                    }
                }
            }

            Release(image.Drawable);
            ready?.Invoke();
        }

        end();
    }

    /// <summary>Sleeps until a frame wants an image, or until nobody has used the last one for some time.</summary>
    /// <param name="unused">The image that goes back, or 0 when one is wanted.</param>
    /// <returns>Whether there is still a window.</returns>
    private bool WaitUntilWanted(out nint unused)
    {
        unused = 0;
        lock (_lock)
        {
            while (!_isWanted && !_isDisposed)
            {
                if (_ready.Drawable == 0)
                {
                    Monitor.Wait(_lock);
                }
                else if (!Monitor.Wait(_lock, Keep) && !_isWanted && !_isDisposed && _ready.Drawable != 0)
                {
                    (unused, _ready) = (_ready.Drawable, default);
                    return true;
                }
            }

            _isAsking = !_isDisposed;
            return _isAsking;
        }
    }
}
