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

    // The last scene that the user has seen, and the first one of the window that is here now.
    private long _shownScene;
    private long _firstScene = 1;

    // Where the user has scrolled what, for the UI thread. While it works, only the last place counts.
    private UnsafeList<ToldScroll> _told = new();
    private UnsafeList<ToldScroll> _heard = new();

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
    /// Another window of the application comes into the place of the one before. The clock goes on, also with a frame of the old one that is drawn at this
    /// moment, but nobody has seen the new one yet.
    /// </summary>
    /// <param name="firstScene">The number of the first scene of the new window.</param>
    public void Begin(long firstScene)
    {
        (LastScene, Scenes) = (null, (0, -1));
        Leaving.Clear();
        lock (_lock)
        {
            _firstScene = firstScene;
        }
    }

    /// <summary>The window closes. It can open again, and then nobody has seen it.</summary>
    public void Leave()
    {
        LastScene = null;
        Leaving.Clear();
        lock (_lock)
        {
            _shownScene = 0;
            _told.Clear();
        }
    }

    /// <summary>Asks what the user sees now. Called on the UI thread.</summary>
    /// <returns>Whether the user has seen a frame of this window.</returns>
    public bool Refresh()
    {
        lock (_lock)
        {
            Clock.CopyFrom(_shared);
            return _shownScene >= _firstScene;
        }
    }

    /// <summary>Called on the window thread when the user sees a frame.</summary>
    /// <param name="clock">Its time.</param>
    /// <param name="scene">The number of its scene.</param>
    public void Share(MotionClock clock, long scene)
    {
        lock (_lock)
        {
            _shared.CopyFrom(clock);
            _shownScene = scene;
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
    /// <param name="scroll">Where the content goes.</param>
    public void Tell(UILoop ui, WindowView view, in ToldScroll scroll)
    {
        lock (_lock)
        {
            foreach (ref var told in _told.AsSpan())
            {
                if (told.Number == scroll.Number)
                {
                    told = scroll;
                    return;
                }
            }

            _told.Add(scroll);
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
                window.FindTarget(heard.Number)?.Scroller?.OnScrolled(heard);
            }
        }
        finally
        {
            _heard.Clear();
        }
    }
}

/// <summary>Where the user has scrolled something.</summary>
/// <param name="Number">The number of the scroll viewer.</param>
/// <param name="Version">The last write of the app that the window thread knows.</param>
/// <param name="Serial">The number of the scroll.</param>
/// <param name="Offset">Where the content goes.</param>
internal readonly record struct ToldScroll(int Number, long Version, long Serial, PointF64 Offset)
{
    /// <summary>Gets the <see cref="SceneScroll.Origin"/> from which the offset counts.</summary>
    public SizeF64 Origin { get; init; }
}
