// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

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

    // What the user sees now. The window thread writes it.
    private readonly Lock _lock = new();
    private readonly MotionClock _shared = new();
    private bool _isSharedShown;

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

    /// <summary>Gets whether everything in this scene is where it belongs at once: the user has seen nothing before, or wants less motion.</summary>
    public bool HasNoWays { get; private set; }

    /// <summary>Gets whether the window has another size than before. What the user does with the hand has no motion.</summary>
    public bool IsResized { get; private set; }

    /// <summary>Called on the UI thread before the pictures are added to a scene.</summary>
    public void BeginScene(long metricsVersion)
    {
        Scene++;
        IsResized = _metricsVersion != metricsVersion;
        _metricsVersion = metricsVersion;
        if (IsEmpty)
        {
            return;
        }

        var application = window.Application!;
        HasNoWays = !Refresh() || IsUnseen || application.HasReducedMotion;
        var now = ApplicationInfo.GetTime(application.TimeProvider);

        // The last frame can be one that the user sees in a moment.
        _start = now > Clock.Time ? now : Clock.Time;
        if (_isBatchUsed)
        {
            (_batch, _isBatchUsed) = (_batch + 1, false);
        }
    }

    /// <summary>Takes the place of another window. The numbers of its motions are still known on the window thread.</summary>
    public void GoOnFrom(WindowMotions other) => (_batch, Scene, _metricsVersion) = (other._batch + 1, other.Scene, other._metricsVersion);

    /// <summary>The window closes. It can open again, and then nobody has seen it.</summary>
    public void Leave()
    {
        IsUnseen = false;
        lock (_lock)
        {
            _isSharedShown = false;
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
            clock.CopyFrom(_shared);
        }
    }

    public Mover? Find(int number) => _movers.GetValueOrDefault(number);

    /// <summary>Gets what remembers where a visual is, and creates it for one that begins to have effects.</summary>
    public Mover Get(Visual visual, VisualEffects effects)
    {
        if (!_movers.TryGetValue(visual.Number, out var mover))
        {
            _movers.Add(visual.Number, mover = new Mover(window, visual, effects));
            window.Queue.Enqueue(mover);
        }

        return mover;
    }

    /// <summary>A visual leaves the window.</summary>
    public void Forget(Visual visual)
    {
        if (_movers.Remove(visual.Number, out var mover))
        {
            mover.Dispose();
        }
    }

    /// <summary>Sends a place somewhere else, from where the user sees it, with the speed that it has there.</summary>
    /// <param name="value">The place.</param>
    /// <param name="target">Where it goes.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="tempo">The tempo of the theme.</param>
    public void Go(ref MovingValue value, double target, Motion motion, double tempo)
    {
        if (value.Curve.Target == target)
        {
            return;
        }

        var duration = motion.GetDuration(tempo);
        if (duration == TimeSpan.Zero)
        {
            value = new MovingValue(target);
            return;
        }

        // What moves already goes on from the frame that the user sees, and what rests begins now.
        var now = value.GetPoint(Clock);
        var start = now.Speed == 0 ? _start : Clock.IsNew(value.Batch) ? value.Curve.Start : Clock.Time;
        _isBatchUsed = true;
        value = new MovingValue(MotionCurve.Spring(now.Position, target, now.Speed, start, duration, motion.Bounce, Tolerance / window.Scale), _batch);
    }
}

/// <summary>One number that can move: its formula, and the motions with which it has started.</summary>
internal struct MovingValue
{
    public MovingValue(double target) => Curve = MotionCurve.Rest(target);

    public MovingValue(in MotionCurve curve, long batch) => (Curve, Batch) = (curve, batch);

    public MotionCurve Curve { get; private set; }

    public long Batch { get; }

    /// <summary>Gets where it is in a frame.</summary>
    public readonly MotionPoint GetPoint(MotionClock clock) => Curve.GetPoint(clock.GetTime(Batch));

    /// <summary>Puts the whole way somewhere else.</summary>
    public void MoveTo(double target) => Curve = Curve.MoveTo(target);

    /// <summary>Writes it into the group that has just begun, when it moves.</summary>
    public void AddTo(Scene scene, MovingParts part, MotionClock clock)
    {
        if (Curve.End == Curve.Start)
        {
            return;
        }

        if (clock.GetTime(Batch) >= Curve.End)
        {
            Curve = MotionCurve.Rest(Curve.Target);
            return;
        }

        scene.AddCurve(part, new SceneCurve(Curve, Batch));
    }
}
