// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// What moves in one window of the system, and what its two threads tell each other about it. A popup with a window of its own has another one than the
/// window of its owner, because its frames come at other times.
/// </summary>
internal sealed class ViewMotions
{
    // What the user sees now. The window thread writes it.
    private readonly Lock _lock = new();
    private readonly MotionClock _shared = new();
    private bool _isSharedShown;

    // The one that has come into the place of this one.
    private ViewMotions? _next;

    // Where the user has scrolled what, for the UI thread. While it works, only the last place counts.
    private UnsafeList<(int Number, long Version, PointF64 Offset)> _told = new();
    private UnsafeList<(int Number, long Version, PointF64 Offset)> _heard = new();

    /// <summary>Gets the time of the last frame that the user has seen, as <see cref="Refresh"/> has found it. Only the UI thread uses it.</summary>
    public MotionClock Clock { get; } = new();

    /// <summary>Gets or sets the number of the last scene, and of the one before. No two scenes of a window and its popups have the same.</summary>
    public (long Last, long Before) Scenes { get; set; } = (0, -1);

    /// <summary>Gets or sets the last scene. The window thread only reads it, so its pictures can be used again.</summary>
    public Scene? LastScene { get; set; }

    /// <summary>Gets or sets the version of the metrics of the last scene.</summary>
    public long MetricsVersion { get; set; }

    /// <summary>Gets what has left and is still seen, and is in nothing else with effects.</summary>
    public List<LeavingPicture> Leaving { get; } = [];

    /// <summary>
    /// Takes the place of another window. The clock on the window thread goes on, also when the first frame of this window is not shown.
    /// </summary>
    public void GoOnFrom(ViewMotions other)
    {
        (Scenes, MetricsVersion) = (other.Scenes, other.MetricsVersion);
        lock (other._lock)
        {
            _shared.CopyFrom(other._shared);

            // The window thread can be in the middle of a frame of the other one.
            other._next = this;
        }
    }

    /// <summary>The window closes. It can open again, and then nobody has seen it.</summary>
    public void Leave()
    {
        LastScene = null;
        Leaving.Clear();
        lock (_lock)
        {
            _isSharedShown = false;
            _told.Clear();
        }
    }

    /// <summary>Asks what the user sees now. Called on the UI thread.</summary>
    /// <returns>Whether the user has seen a frame.</returns>
    public bool Refresh()
    {
        lock (_lock)
        {
            Clock.CopyFrom(_shared);
            return _isSharedShown;
        }
    }

    /// <summary>Called on the window thread when the user sees a frame.</summary>
    public void Share(MotionClock clock)
    {
        ViewMotions? next;
        lock (_lock)
        {
            _shared.CopyFrom(clock);
            _isSharedShown = true;
            next = _next;
        }

        next?.GoOnAt(clock);
    }

    private void GoOnAt(MotionClock clock)
    {
        lock (_lock)
        {
            _shared.CopyFrom(clock);
        }
    }

    /// <summary>Called on the window thread when a frame was not shown. The clock is that of the last one again.</summary>
    public void Restore(MotionClock clock)
    {
        lock (_lock)
        {
            clock.CopyTimeFrom(_shared);
        }
    }

    /// <summary>Called on the window thread when the user has scrolled something.</summary>
    /// <param name="ui">The UI thread.</param>
    /// <param name="view">The side of the window on the window thread.</param>
    /// <param name="number">The number of the scroll viewer.</param>
    /// <param name="version">The last write of the app that the window thread knows.</param>
    /// <param name="offset">Where the content goes.</param>
    public void Tell(UILoop ui, WindowView view, int number, long version, PointF64 offset)
    {
        lock (_lock)
        {
            foreach (ref var told in _told.AsSpan())
            {
                if (told.Number == number)
                {
                    told = (number, version, offset);
                    return;
                }
            }

            _told.Add((number, version, offset));
            if (_told.Count > 1)
            {
                // The message for the first one is on its way.
                return;
            }
        }

        ui.Post(new UIMessage(view, UIMessageKind.Scrolled));
    }

    /// <summary>Called on the UI thread after <see cref="Tell"/>.</summary>
    public void Hear(Window window)
    {
        lock (_lock)
        {
            (_told, _heard) = (_heard, _told);
        }

        try
        {
            foreach (ref readonly var heard in _heard.AsSpan())
            {
                window.FindTarget(heard.Number)?.Scroller?.OnScrolled(heard.Version, heard.Offset);
            }
        }
        finally
        {
            _heard.Clear();
        }
    }
}
