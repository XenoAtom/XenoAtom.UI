// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>
/// Everything that moves in a window. This is the one place that makes a motion of a new target, so it is also the one that knows whether the user wants less of them.
/// </summary>
/// <remarks>
/// The UI thread writes complete formulas into the scene, and both threads calculate the same places from them. Only the window thread knows when a frame is
/// seen, and tells it with <see cref="Share"/>. So a motion begins with its first frame, and a new target begins where the user sees the visual.
/// </remarks>
internal sealed class WindowMotions(Window window)
{
    /// <summary>The part of a pixel that nobody sees.</summary>
    private const double Tolerance = .05;

    private readonly Dictionary<int, Mover> _movers = [];
    private readonly Dictionary<int, MovingPart> _parts = [];
    private readonly Stack<LookFade> _freeFades = new();

    // What the user sees now. The window thread writes it.
    private readonly Lock _lock = new();
    private readonly MotionClock _shared = new();
    private bool _isSharedShown;

    // Where the user has scrolled what, for the UI thread. While it works, only the last place counts.
    private UnsafeList<(int Number, long Version, PointF64 Offset)> _told = new();
    private UnsafeList<(int Number, long Version, PointF64 Offset)> _heard = new();

    // The motions of one scene start together.
    private long _batch = 1;
    private bool _isBatchUsed;
    private TimeSpan _start;
    private long _metricsVersion;

    /// <summary>Gets whether nothing in the window can move.</summary>
    public bool IsEmpty => _movers.Count == 0;

    /// <summary>Gets the time of the last frame that the user has seen, as <see cref="Refresh"/> has found it.</summary>
    public MotionClock Clock { get; } = new();

    /// <summary>Gets the number of the scene that is made now. Also one with only another overlay has its own.</summary>
    public long Scene { get; private set; }

    /// <summary>Gets or sets whether the user could not see what has changed for the next scene, such as in a window that was hidden.</summary>
    public bool IsUnseen { get; set; }

    /// <summary>Gets whether everything in this scene is as it should be at once, because the user has seen nothing before.</summary>
    public bool HasNoWays { get; private set; }

    /// <summary>Gets whether the user wants less motion. Then ways become fades.</summary>
    public bool IsReduced { get; private set; }

    /// <summary>Gets whether the next scene for the window is made. Otherwise somebody wants a copy of the last one for a picture, and that moves nothing.</summary>
    public bool IsComposing { get; private set; }

    /// <summary>Gets the last scene for the window. The window thread only reads it, so its pictures can be used again.</summary>
    public Scene? LastScene { get; private set; }

    /// <summary>Gets the layers that have closed and are still seen.</summary>
    public List<LeavingPicture> Leaving { get; } = [];

    /// <summary>Gets whether the window has another size than before. What the user does with the hand has no motion.</summary>
    public bool IsResized { get; private set; }

    /// <summary>Called on the UI thread before the pictures are added to a scene.</summary>
    public void BeginScene(long metricsVersion)
    {
        Scene++;
        IsResized = _metricsVersion != metricsVersion;
        _metricsVersion = metricsVersion;
        IsComposing = true;
        var application = window.Application!;
        HasNoWays = !Refresh() || IsUnseen;
        IsReduced = application.HasReducedMotion;
        var now = ApplicationInfo.GetTime(application.TimeProvider);

        // The last frame can be one that the user sees in a moment.
        _start = now > Clock.Time ? now : Clock.Time;
        if (_isBatchUsed)
        {
            (_batch, _isBatchUsed) = (_batch + 1, false);
        }
    }

    /// <summary>Called on the UI thread when everything of the app is in the scene.</summary>
    public void EndScene(Scene scene) => (IsComposing, LastScene) = (false, scene);

    /// <summary>The window closes. It can open again, and then nobody has seen it.</summary>
    public void Leave()
    {
        LastScene = null;
        Leaving.Clear();
        IsUnseen = false;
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
        lock (_lock)
        {
            _shared.CopyFrom(clock);
            _isSharedShown = true;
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
    public void Hear()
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

    public Mover? Find(int number) => _movers.GetValueOrDefault(number);

    /// <summary>Gets what remembers where a visual is, and creates it for one that begins to have effects.</summary>
    /// <param name="visual">The visual.</param>
    /// <param name="owner">What decides how it comes and goes, or <see langword="null"/>.</param>
    public Mover Get(Visual visual, Visual? owner)
    {
        if (!_movers.TryGetValue(visual.Number, out var mover))
        {
            _movers.Add(visual.Number, mover = new Mover(window, visual));
            window.Queue.Enqueue(mover);
        }

        mover.SetSources(visual.Effects, owner);
        return mover;
    }

    /// <summary>Gets what remembers where a part of a visual is.</summary>
    public MovingPart GetPart(int number, int part)
    {
        _parts.TryGetValue(number, out var first);
        for (var found = first; found is not null; found = found.Next)
        {
            if (found.Part == part)
            {
                return found;
            }
        }

        return _parts[number] = new MovingPart(this, number, part, first);
    }

    /// <summary>Gets a fade from an old look to a new one. It gives itself back.</summary>
    public LookFade RentFade() => _freeFades.TryPop(out var fade) ? fade : new LookFade(this);

    public void Return(LookFade fade) => _freeFades.Push(fade);

    /// <summary>A visual leaves the window.</summary>
    public void Forget(Visual visual)
    {
        _parts.Remove(visual.Number);
        if (_movers.Remove(visual.Number, out var mover))
        {
            if (!HasSecret(visual))
            {
                mover.Leave();
            }

            mover.Dispose();
        }
    }

    /// <summary>Gets what a transition does for this user.</summary>
    public Transition Choose(Transition transition) => IsReduced && transition != Transition.None ? Transition.Fade : transition;

    /// <summary>Sends a place somewhere else, from where the user sees it, with the speed that it has there.</summary>
    /// <param name="place">The place.</param>
    /// <param name="target">Where it goes.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="tempo">The tempo of the theme.</param>
    public void Go(ref MovingPlace place, PointF64 target, Motion motion, double tempo)
    {
        Go(ref place.X, target.X, IsReduced ? Motion.None : motion, tempo, Tolerance / window.Scale);
        Go(ref place.Y, target.Y, IsReduced ? Motion.None : motion, tempo, Tolerance / window.Scale);
    }

    /// <summary>Shows more of a visual that has become larger. One that is smaller now has nothing more to show.</summary>
    public void Reveal(ref MovingPlace place, SizeF64 size, Motion motion, double tempo)
    {
        Reveal(ref place.Right, size.Width, motion, tempo);
        Reveal(ref place.Bottom, size.Height, motion, tempo);
    }

    private void Reveal(ref MovingValue edge, double target, Motion motion, double tempo)
    {
        if (IsReduced || target < edge.GetPoint(Clock).Position)
        {
            edge = new MovingValue(target);
        }
        else
        {
            Go(ref edge, target, motion, tempo, Tolerance / window.Scale);
        }
    }

    /// <summary>Gives a visual another size.</summary>
    public void Grow(ref MovingValue scale, double target, Motion motion, double tempo) => Go(ref scale, target, IsReduced ? Motion.None : motion, tempo, .0005);

    /// <summary>Lets something fade. It has the same speed all the time.</summary>
    public void Fade(ref MovingValue opacity, double target, Motion motion, double tempo)
    {
        if (opacity.Curve.Target == target)
        {
            return;
        }

        var (now, start) = GetStart(opacity);
        _isBatchUsed = true;
        opacity = new MovingValue(MotionCurve.Linear(now.Position, target, start, motion.GetDuration(tempo)), _batch);
    }

    private void Go(ref MovingValue value, double target, Motion motion, double tempo, double tolerance)
    {
        if (value.Curve.Target == target)
        {
            return;
        }

        var (now, start) = GetStart(value);
        _isBatchUsed = true;
        value = new MovingValue(MotionCurve.Spring(now.Position, target, now.Speed, start, motion.GetDuration(tempo), motion.Bounce, tolerance), _batch);
    }

    /// <summary>Gets where a new way starts. What moves already goes on from the frame that the user sees, and what rests begins now.</summary>
    private (MotionPoint Point, TimeSpan Time) GetStart(in MovingValue value)
    {
        var now = value.GetPoint(Clock);
        return (now, now.Speed == 0 ? _start : Clock.IsNew(value.Batch) ? value.Curve.Start : Clock.Time);
    }

    /// <summary>Gets whether nobody may see something in a visual. Then its picture does not stay for a moment when the visual has gone.</summary>
    private static bool HasSecret(Visual visual)
    {
        try
        {
            var semantics = new Semantics();
            visual.Describe(ref semantics);
            if (semantics.IsSecret)
            {
                return true;
            }
        }
        catch (Exception)
        {
            // Code of the app. Nobody knows what it would have said.
            return true;
        }

        foreach (var child in visual.UntrackedChildren)
        {
            if (HasSecret(child))
            {
                return true;
            }
        }

        return false;
    }
}
