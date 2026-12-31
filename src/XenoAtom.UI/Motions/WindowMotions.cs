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
/// seen, and tells it with <see cref="ViewMotions.Share"/>. So a motion begins with its first frame, and a new target begins where the user sees the visual.
/// </remarks>
internal sealed class WindowMotions(Window window)
{
    /// <summary>The part of a pixel that nobody sees.</summary>
    private const double Tolerance = .05;

    /// <summary>How much of a fade of a control the first frame shows already. The answer to a press is so in the same frame as without a motion.</summary>
    public const double FirstStep = .25;

    /// <summary>When a spring from rest has made <see cref="FirstStep"/> of its way, in its times.</summary>
    private const double Lead = .153;

    private readonly Dictionary<int, Mover> _movers = [];
    private readonly Dictionary<int, MovingPart> _parts = [];
    private readonly Stack<LookFade> _freeFades = new();

    // What the scene that is made now goes to, or what somebody asks about.
    private ViewMotions _view = new();
    private MotionClock? _all;

    // The motions of one scene that start at the same time are a batch: the clock delays all of it by the same time. What is on its way already starts earlier than the others.
    private UnsafeList<(TimeSpan Start, long Batch)> _batches = new();
    private long _lastBatch;
    private TimeSpan _start;
    private long _scene;

    /// <summary>Gets what lets everything glide that stands around something which opens or closes.</summary>
    public RoomRun Room => field ??= new RoomRun(window);

    /// <summary>Gets whether nothing in the window can move.</summary>
    public bool IsEmpty => _movers.Count == 0;

    /// <summary>Gets what the two threads share about the window itself. A popup with a window of its own has another one.</summary>
    public ViewMotions Main { get; set; } = new();

    /// <summary>Gets what the scene that is made now goes to.</summary>
    public ViewMotions View => _view;

    /// <summary>Gets the time of the last frame that the user has seen, in the window that <see cref="LookAt"/> or <see cref="BeginScene"/> has chosen.</summary>
    public MotionClock Clock => _view.Clock;

    /// <summary>Gets the numbers of the last scene, or of the one that is made now, and of the one before. Also one with only another overlay has its own.</summary>
    public (long Last, long Before) Scenes => _view.Scenes;

    /// <summary>Gets or sets whether the user could not see what has changed for the next scene, such as in a window that was hidden.</summary>
    public bool IsUnseen { get; set; }

    /// <summary>Gets whether everything in this scene is as it should be at once, because the user has seen nothing before.</summary>
    public bool HasNoWays { get; private set; }

    /// <summary>Gets whether the user wants less motion. Then ways become fades.</summary>
    public bool IsReduced { get; private set; }

    /// <summary>Gets whether the next scene for the window is made. Otherwise somebody wants a copy of the last one for a picture, and that moves nothing.</summary>
    public bool IsComposing { get; private set; }

    /// <summary>Gets the last scene for the window. The window thread only reads it, so its pictures can be used again.</summary>
    public Scene? LastScene => _view.LastScene;

    /// <summary>Gets what has left and is still seen, and is in nothing else with effects.</summary>
    public List<LeavingPicture> Leaving => _view.Leaving;

    /// <summary>Gets whether the window has another size than before. What the user does with the hand has no motion.</summary>
    public bool IsResized { get; private set; }

    /// <summary>Called on the UI thread before the pictures are added to a scene.</summary>
    /// <param name="view">What the scene goes to.</param>
    /// <param name="metricsVersion">The version of the metrics for which it is made.</param>
    public void BeginScene(ViewMotions view, long metricsVersion)
    {
        _view = view;
        view.Scenes = (++_scene, view.Scenes.Last);
        IsResized = view.MetricsVersion != metricsVersion;
        view.MetricsVersion = metricsVersion;
        IsComposing = true;
        var application = window.Application!;

        // A popup opens while the user looks. A window appears complete.
        HasNoWays = (!view.Refresh() && ReferenceEquals(view, Main)) || IsUnseen || application.IsStill;
        IsReduced = application.PeekReducedMotion;
        var now = ApplicationInfo.GetTime(application.TimeProvider);

        // The last frame can be one that the user sees in a moment.
        _start = now > Clock.Time ? now : Clock.Time;
        _batches.Clear();
    }

    /// <summary>Counts on from another window, whose place this one takes. The numbers of its motions are still known on the window thread.</summary>
    public void GoOnFrom(WindowMotions other) => (_lastBatch, _scene) = (other._lastBatch, other._scene);

    /// <summary>Takes what the two threads share from the window whose place this one has now.</summary>
    /// <param name="other">Those of the other window. What leaves with it does not come here.</param>
    /// <param name="firstScene">The number of the first scene of this window.</param>
    public void TakeFrom(WindowMotions other, long firstScene)
    {
        (Main, other.Main) = (other.Main, new ViewMotions());
        Main.Begin(firstScene);
    }

    /// <summary>Called on the UI thread when everything of the app is in the scene.</summary>
    public void EndScene(Scene scene) => (IsComposing, _view.LastScene) = (false, scene);

    /// <summary>The window closes. It can open again, and then nobody has seen it.</summary>
    public void Leave()
    {
        Main.Leave();
        IsUnseen = false;
    }

    /// <summary>Asks what the user sees now in the window that shows a visual.</summary>
    public void LookAt(Visual visual)
    {
        _view = GetView(visual);
        _view.Refresh();
    }

    /// <summary>Gets a clock for a picture of the window with all its popups.</summary>
    public MotionClock LookAtAll()
    {
        Main.Refresh();
        var latest = Main;
        foreach (var layer in window.Layers)
        {
            if (layer.View is { } view)
            {
                view.Motions.Refresh();
                latest = view.Motions.Clock.Time > latest.Clock.Time ? view.Motions : latest;
            }
        }

        // What repeats goes by the time alone, so it is the one of the last frame that any of them has shown.
        var all = _all ??= new MotionClock();
        all.CopyFrom(latest.Clock);
        Join(Main);
        foreach (var layer in window.Layers)
        {
            if (layer.View is { } view)
            {
                Join(view.Motions);
            }
        }

        return all;

        void Join(ViewMotions view)
        {
            if (view != latest)
            {
                all.Join(view.Clock);
            }
        }
    }

    private ViewMotions GetView(Visual visual)
    {
        var root = visual;
        while (root.PlaceParent is { } parent)
        {
            root = parent;
        }

        return root is Layer { View: { } view } ? view.Motions : Main;
    }

    public Mover? Find(int number) => _movers.GetValueOrDefault(number);

    /// <summary>A visual that has left can be back. Then it goes on from where its last picture is seen.</summary>
    /// <param name="number">The number of the visual.</param>
    /// <param name="place">Where the picture is.</param>
    /// <returns>Whether it is back.</returns>
    public bool GoOnFrom(int number, in MovingPlace place)
    {
        var mover = Find(number);
        mover?.ComeBackFrom(place);
        return mover is not null;
    }

    /// <summary>Something can have opened a layer again that has just closed. Then this other layer goes on from where the last picture is seen, and a scrim does not get lighter between two dialogs.</summary>
    /// <param name="old">The layer that has closed.</param>
    /// <param name="place">Where the picture is.</param>
    /// <returns>Whether there is another one.</returns>
    public bool GoOnFrom(Layer old, in MovingPlace place)
    {
        foreach (var layer in window.Layers)
        {
            if (old.IsModal && layer is { IsModal: true, IsOfControl: true } && FindPart(layer.Number, Layer.ScrimPart) is { IsNew: true } scrim)
            {
                scrim.ComeBackFrom(place);
                return true;
            }

            if (old.IsAgain(layer) && Find(layer.Number) is { HasPlace: false } mover)
            {
                mover.ComeBackFrom(place);
                return true;
            }
        }

        return false;
    }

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
    public MovingPart GetPart(int number, int part) => FindPart(number, part) ?? (_parts[number] = new MovingPart(this, number, part, _parts.GetValueOrDefault(number)));

    /// <summary>Gets the same, or <see langword="null"/> when nobody has asked for it yet.</summary>
    public MovingPart? FindPart(int number, int part)
    {
        var found = _parts.GetValueOrDefault(number);
        while (found is not null && found.Part != part)
        {
            found = found.Next;
        }

        return found;
    }

    /// <summary>Gets whether a part of a visual is in the last scene, so that the user has seen it. A renderer asks before the next one is made.</summary>
    public bool WasSeen(Visual visual, int part)
    {
        LookAt(visual);
        return !IsUnseen && FindPart(visual.Number, part) is { } found && found.IsIn(Scenes.Last);
    }

    /// <summary>Gets a fade from an old look to a new one. It gives itself back.</summary>
    public LookFade RentFade() => _freeFades.TryPop(out var fade) ? fade : new LookFade(this);

    public void Return(LookFade fade) => _freeFades.Push(fade);

    /// <summary>A visual leaves the window.</summary>
    public void Forget(Visual visual)
    {
        // The last picture of a layer needs one of its parts.
        Find(visual.Number)?.Leave();
        Remove(visual.Number)?.Dispose();
    }

    /// <summary>A visual shows something else from now on. What it was is gone at once.</summary>
    /// <param name="visual">The visual, which has its new number already.</param>
    /// <param name="old">The number that it had.</param>
    public void Renew(Visual visual, int old)
    {
        if (Remove(old) is not { } mover)
        {
            return;
        }

        if (visual.Effects is null && visual.ScrolledBy is null)
        {
            mover.Dispose();
            return;
        }

        // A row in a list shows another item in each frame of a scroll. Its effects stay, and what goes with a scroll viewer still does.
        mover.Renew();
        _movers.Add(visual.Number, mover);
    }

    private Mover? Remove(int number)
    {
        _parts.Remove(number);
        return _movers.Remove(number, out var mover) ? mover : null;
    }

    /// <summary>Gets what a transition does for this user.</summary>
    public Transition Choose(Transition transition) => IsReduced && transition != Transition.None ? Transition.Fade : transition;

    /// <summary>Sends a place somewhere else, from where the user sees it, with the speed that it has there.</summary>
    /// <param name="place">The place.</param>
    /// <param name="target">Where it goes.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="speed">How fast everything moves in the application.</param>
    public void Go(ref MovingPlace place, PointF64 target, Motion motion, double speed)
    {
        Go(ref place.X, target.X, IsReduced ? Motion.None : motion, speed, Tolerance / window.Scale);
        Go(ref place.Y, target.Y, IsReduced ? Motion.None : motion, speed, Tolerance / window.Scale);
    }

    /// <summary>
    /// Sends a place after a value that comes in steps, always with the same speed. It takes as long as the step before was ago and a little more, so it is still on its
    /// way when the next step comes a little late, and a value that comes often is hardly ahead of it.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="target">Where it goes.</param>
    /// <param name="longest">The longest time that it takes.</param>
    /// <param name="lastStep">When the last step came, or <see langword="null"/> when this is the first one. It gets the time of this one.</param>
    public void Follow(ref MovingPlace place, PointF64 target, TimeSpan longest, ref TimeSpan? lastStep)
    {
        if (place.X.Curve.Target == target.X && place.Y.Curve.Target == target.Y)
        {
            return;
        }

        var duration = _start - lastStep is { } step && step < longest ? step * 1.25 : longest;
        lastStep = _start;

        // Some steps can come close together after a pause. What is on its way does not hurry then, and arrives when it would have arrived without them.
        var (restX, restY) = (GetRest(place.X), GetRest(place.Y));
        duration = duration > restX ? duration : restX;
        duration = duration > restY ? duration : restY;
        duration = duration < longest ? duration : longest;
        Follow(ref place.X, target.X, duration);
        Follow(ref place.Y, target.Y, duration);
    }

    /// <summary>Moves the edge up to which something is seen.</summary>
    public void MoveEdge(ref MovingValue edge, double target, Motion motion, double speed) => Go(ref edge, target, motion, speed, Tolerance / window.Scale);

    private void Follow(ref MovingValue value, double target, TimeSpan duration)
    {
        if (value.Curve.Target != target)
        {
            var (now, start) = GetStart(value);
            value = new MovingValue(MotionCurve.Linear(now.Position, target, start, duration), GetBatch(start));
        }
    }

    /// <summary>Gets how long something is still on its way.</summary>
    private TimeSpan GetRest(in MovingValue value)
        => value.HasEnded(Clock) ? TimeSpan.Zero : value.Curve.End - (Clock.IsNew(value.Batch) ? value.Curve.Start : Clock.GetTime(value.Batch));

    /// <summary>Shows more of a visual that has become larger. One that is smaller now has nothing more to show.</summary>
    public void Reveal(ref MovingPlace place, SizeF64 size, Motion motion, double speed)
    {
        Reveal(ref place.Right, size.Width, motion, speed);
        Reveal(ref place.Bottom, size.Height, motion, speed);
    }

    /// <summary>Lets the edges of a visual with a frame go to another size, also to a smaller one: the frame has no hole there.</summary>
    /// <param name="place">Where it is.</param>
    /// <param name="size">The new size.</param>
    /// <param name="motion">How long it takes.</param>
    /// <param name="speed">How fast everything is.</param>
    public void Resize(ref MovingPlace place, SizeF64 size, Motion motion, double speed)
    {
        Go(ref place.Right, size.Width, IsReduced ? Motion.None : motion, speed, Tolerance / window.Scale);
        Go(ref place.Bottom, size.Height, IsReduced ? Motion.None : motion, speed, Tolerance / window.Scale);
    }

    private void Reveal(ref MovingValue edge, double target, Motion motion, double speed)
    {
        if (IsReduced || target < edge.GetPoint(Clock).Position)
        {
            edge = new MovingValue(target);
        }
        else
        {
            Go(ref edge, target, motion, speed, Tolerance / window.Scale);
        }
    }

    /// <summary>Gives a visual another size.</summary>
    public void Grow(ref MovingValue scale, double target, Motion motion, double speed) => Go(ref scale, target, IsReduced ? Motion.None : motion, speed, .0005);

    /// <summary>Lets something fade. It has the same speed all the time.</summary>
    public void Fade(ref MovingValue opacity, double target, Motion motion, double speed)
    {
        if (opacity.Curve.Target == target)
        {
            return;
        }

        var (now, start) = GetStart(opacity);
        opacity = new MovingValue(MotionCurve.Linear(now.Position, target, start, motion.GetDuration(speed)), GetBatch(start));
    }

    private void Go(ref MovingValue value, double target, Motion motion, double speed, double tolerance)
    {
        if (value.Curve.Target == target)
        {
            return;
        }

        var (now, start) = GetStart(value);
        var duration = motion.GetDuration(speed);
        if (motion.HasFirstStep)
        {
            // The first part of the new way is made already. It is added to a way that has not ended, so all that moves for the same reason stays together.
            var way = target - value.Curve.Target;
            var step = MotionCurve.Spring(0, way, 0, TimeSpan.Zero, duration, motion.Bounce, tolerance).GetPoint(duration * Lead);
            now = new MotionPoint(now.Position + step.Position, now.Speed + step.Speed);
        }

        value = new MovingValue(MotionCurve.Spring(now.Position, target, now.Speed, start, duration, motion.Bounce, tolerance), GetBatch(start));
    }

    /// <summary>Gets where a new way starts. What moves already goes on from the frame that the user sees, and what rests begins now.</summary>
    private (MotionPoint Point, TimeSpan Time) GetStart(in MovingValue value)
    {
        var now = value.GetPoint(Clock);
        return (now, now.Speed == 0 ? _start : Clock.IsNew(value.Batch) ? value.Curve.Start : Clock.Time);
    }

    private long GetBatch(TimeSpan start)
    {
        foreach (ref readonly var batch in _batches.AsSpan())
        {
            if (batch.Start == start)
            {
                return batch.Batch;
            }
        }

        _batches.Add((start, ++_lastBatch));
        return _lastBatch;
    }
}
