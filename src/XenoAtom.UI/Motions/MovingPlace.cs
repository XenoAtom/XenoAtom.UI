// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Scenes;

namespace XenoAtom.UI;

/// <summary>One number that can move: its formula, and the motions with which it has started.</summary>
internal struct MovingValue
{
    public MovingValue(double target) => Curve = MotionCurve.Rest(target);

    public MovingValue(in MotionCurve curve, long batch) => (Curve, Batch) = (curve, batch);

    public MotionCurve Curve { get; private set; }

    public long Batch { get; }

    /// <summary>Gets where it is in a frame.</summary>
    public readonly MotionPoint GetPoint(MotionClock clock) => Curve.GetPoint(clock.GetTime(Batch));

    /// <summary>Gets whether it is at its target.</summary>
    public readonly bool HasEnded(MotionClock clock) => Curve.End == Curve.Start || clock.GetTime(Batch) >= Curve.End;

    /// <summary>Puts the whole way somewhere else.</summary>
    public void MoveTo(double target) => Curve = Curve.MoveTo(target);

    /// <summary>Writes it into the group that has just begun, when it moves.</summary>
    public readonly void AddTo(Scene scene, MovingParts part, MotionClock clock, bool isAlways = false)
    {
        if (isAlways || !HasEnded(clock))
        {
            scene.AddCurve(part, new SceneCurve(Curve, Batch));
        }
    }
}

/// <summary>Where something is that moves, how visible and how large.</summary>
internal struct MovingPlace(PointF64 offset)
{
    public MovingValue X = new(offset.X);
    public MovingValue Y = new(offset.Y);
    public MovingValue Fade = new(1);
    public MovingValue Scale = new(1);

    /// <summary>The size of what is seen, while the visual grows. When it does not, nothing is cut off.</summary>
    public MovingValue Right;
    public MovingValue Bottom;

    public readonly bool HasEnded(MotionClock clock) => X.HasEnded(clock) && Y.HasEnded(clock) && Fade.HasEnded(clock) && Scale.HasEnded(clock)
        && Right.HasEnded(clock) && Bottom.HasEnded(clock);

    /// <summary>Puts everything where a transition begins.</summary>
    public void Start(PointF64 offset, Transition transition)
    {
        X = new MovingValue(offset.X + transition.Way.Width);
        Y = new MovingValue(offset.Y + transition.Way.Height);
        Fade = new MovingValue(transition.Fades ? 0 : 1);
        Scale = new MovingValue(transition.Scale);
    }

    /// <summary>Writes what moves into the group that has just begun.</summary>
    public readonly void AddTo(Scene scene, MotionClock clock, bool hasEdges = false, bool isSmall = false)
    {
        X.AddTo(scene, MovingParts.X, clock);
        Y.AddTo(scene, MovingParts.Y, clock);
        Fade.AddTo(scene, MovingParts.Opacity, clock);
        Scale.AddTo(scene, MovingParts.Scale, clock, isSmall);
        Right.AddTo(scene, MovingParts.Right, clock, hasEdges);
        Bottom.AddTo(scene, MovingParts.Bottom, clock, hasEdges);
    }
}
