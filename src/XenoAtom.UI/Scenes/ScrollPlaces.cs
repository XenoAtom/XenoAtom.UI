// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Collections;

namespace XenoAtom.UI.Scenes;

/// <summary>
/// How far everything in a window is scrolled. The window thread owns it, because a scroll must not wait for the app. The UI thread gets a copy with the
/// <see cref="MotionClock"/> of the last frame.
/// </summary>
internal sealed class ScrollPlaces
{
    /// <summary>The part of a pixel that nobody sees.</summary>
    private const double Tolerance = .05;

    private UnsafeList<ScrollPlace> _places = new();

    public void CopyFrom(ScrollPlaces other)
    {
        _places.Clear();
        Join(other);
    }

    /// <summary>Adds the places of another window.</summary>
    public void Join(ScrollPlaces other)
    {
        foreach (ref readonly var place in other._places.AsSpan())
        {
            _places.Add(place);
        }
    }

    /// <summary>Gets the index of a scroll viewer, or -1.</summary>
    public int IndexOf(int number)
    {
        var places = _places.AsSpan();
        for (var i = 0; i < places.Length; i++)
        {
            if (places[i].Number == number)
            {
                return i;
            }
        }

        return -1;
    }

    public ref ScrollPlace this[int index] => ref _places.UnsafeGetRefAt(index);

    /// <summary>Gets how far the content is scrolled in a frame.</summary>
    /// <param name="scroll">The scroll viewer in a scene.</param>
    /// <param name="time">The time of the frame.</param>
    /// <param name="isMoving">Whether it goes on after it.</param>
    public PointF64 GetOffset(in SceneScroll scroll, TimeSpan time, out bool isMoving)
    {
        isMoving = false;
        if (IndexOf(scroll.Number) is not (>= 0 and var index) || (this[index].Version != scroll.Version && scroll.Duration == TimeSpan.Zero))
        {
            // No frame had this scene yet.
            return scroll.Target;
        }

        ref readonly var place = ref this[index];
        isMoving = time < place.X.End || time < place.Y.End;
        var (x, y) = (place.X.GetPoint(time).Position, place.Y.GetPoint(time).Position);
        return place.IsElastic ? new PointF64(x, y) : new PointF64(Math.Clamp(x, 0, scroll.Max.X), Math.Clamp(y, 0, scroll.Max.Y));
    }

    /// <summary>Takes a new scene: what is new or gone in it, what the app has written, and the new ends.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="last">The time of the last frame.</param>
    /// <param name="earliest">When a way begins that begins now.</param>
    public void Take(Scene scene, TimeSpan last, TimeSpan earliest)
    {
        var count = 0;
        for (var i = 0; i < _places.Count; i++)
        {
            if (scene.FindScroll(this[i].Number) != 0)
            {
                this[count++] = this[i];
            }
        }

        while (_places.Count > count)
        {
            _places.Pop();
        }

        foreach (ref readonly var scroll in scene.Scrolls)
        {
            if (IndexOf(scroll.Number) is not (>= 0 and var index))
            {
                _places.Add(new ScrollPlace(scroll));
                continue;
            }

            ref var place = ref this[index];
            if (place.Version != scroll.Version)
            {
                place.Version = scroll.Version;
                Go(ref place, scroll, scroll.Target, scroll.Duration, last, earliest);
            }
            else if (!place.IsElastic && (place.X.Target > scroll.Max.X || place.Y.Target > scroll.Max.Y))
            {
                // The content has become smaller.
                Go(ref place, scroll, place.Target, TimeSpan.Zero, last, earliest);
            }
        }
    }

    /// <summary>Sends the content somewhere, from where it is seen.</summary>
    /// <returns>Whether it is another target than before.</returns>
    public static bool Go(ref ScrollPlace place, in SceneScroll scroll, PointF64 target, TimeSpan duration, TimeSpan last, TimeSpan earliest)
    {
        var old = place.Target;
        place.IsElastic = false;
        place.RawX = Math.Clamp(target.X, 0, scroll.Max.X);
        place.RawY = Math.Clamp(target.Y, 0, scroll.Max.Y);
        Go(ref place.X, Round(place.RawX, scroll, scroll.Max.X), scroll);
        Go(ref place.Y, Round(place.RawY, scroll, scroll.Max.Y), scroll);
        return place.Target != old;

        void Go(ref MotionCurve curve, double to, in SceneScroll scroll)
        {
            if (duration == TimeSpan.Zero)
            {
                curve = MotionCurve.Rest(to);
            }
            else if (curve.Target != to)
            {
                var now = curve.GetPoint(last);
                var start = now.Speed != 0 || last > earliest ? last : earliest;
                curve = MotionCurve.Spring(now.Position, to, now.Speed, start, duration, 0, Tolerance / scroll.Scale);
            }
        }
    }

    /// <summary>Moves the content with the hand. What was on its way keeps the rest of it.</summary>
    /// <param name="place">The place.</param>
    /// <param name="scroll">The scroll viewer.</param>
    /// <param name="delta">How far.</param>
    /// <param name="isElastic">Whether it gives a little behind the end.</param>
    /// <returns>Whether it is another target than before.</returns>
    public static bool Move(ref ScrollPlace place, in SceneScroll scroll, PointF64 delta, bool isElastic)
    {
        var old = place.Target;
        var wasElastic = place.IsElastic;
        place.IsElastic = isElastic;
        Move(ref place.X, ref place.RawX, delta.X, scroll.Max.X, scroll.Viewport.Width, scroll);
        Move(ref place.Y, ref place.RawY, delta.Y, scroll.Max.Y, scroll.Viewport.Height, scroll);
        return place.Target != old;

        void Move(ref MotionCurve curve, ref double raw, double by, double max, double viewport, in SceneScroll scroll)
        {
            // Nothing gives in a direction in which nothing scrolls.
            var gives = isElastic && max > 0;
            raw = gives ? raw + by : Math.Clamp(raw + by, 0, max);
            var to = raw < 0 ? -Give(-raw, viewport) : raw > max ? max + Give(raw - max, viewport) : Round(raw, scroll, max);
            curve = wasElastic || gives || curve.Start == curve.End ? MotionCurve.Rest(to) : curve.MoveTo(to);
        }
    }

    /// <summary>The hand lets the content go: it glides on, and what is beyond the end comes back.</summary>
    /// <param name="place">The place.</param>
    /// <param name="scroll">The scroll viewer.</param>
    /// <param name="speed">The speed of the hand, in units per second.</param>
    /// <param name="glideTime">After this time, in seconds, about a third of the speed is left.</param>
    /// <param name="last">The time of the last frame.</param>
    /// <param name="earliest">When a way begins that begins now.</param>
    /// <returns>Whether it is another target than before.</returns>
    public static bool Throw(ref ScrollPlace place, in SceneScroll scroll, PointF64 speed, double glideTime, TimeSpan last, TimeSpan earliest)
    {
        var old = place.Target;
        place.IsElastic = true;
        Throw(ref place.X, ref place.RawX, speed.X, scroll.Max.X, scroll);
        Throw(ref place.Y, ref place.RawY, speed.Y, scroll.Max.Y, scroll);
        return place.Target != old;

        void Throw(ref MotionCurve curve, ref double raw, double velocity, double max, in SceneScroll scroll)
        {
            var from = curve.GetPoint(last).Position;
            var start = last > earliest ? last : earliest;

            // A spring without a bounce that begins with this speed at this distance becomes slower all the time, and has no other phase.
            raw = from + (velocity * glideTime);
            var isAtEnd = raw < 0 || raw > max;
            raw = Math.Clamp(raw, 0, max);
            var to = Round(raw, scroll, max);
            var duration = isAtEnd ? scroll.StepDuration * 2 : TimeSpan.FromSeconds(Math.Tau * glideTime);
            curve = from == to && velocity == 0 ? MotionCurve.Rest(to) : MotionCurve.Spring(from, to, velocity, start, duration, 0, (isAtEnd ? Tolerance : .5) / scroll.Scale);
        }
    }

    /// <summary>Gets how far something gives that the hand pulls beyond its end: less and less, and never as far as the viewport is long.</summary>
    private static double Give(double distance, double viewport) => viewport <= 0 ? 0 : viewport * (1 - (1 / ((distance * .55 / viewport) + 1)));

    private static double Round(double value, in SceneScroll scroll, double max) => Math.Min(Math.Round(value * scroll.Scale, MidpointRounding.AwayFromZero) / scroll.Scale, max);
}

/// <summary>How far one scroll viewer is scrolled.</summary>
internal struct ScrollPlace(in SceneScroll scroll)
{
    public int Number { get; } = scroll.Number;

    /// <summary>The last write of the app that is in it.</summary>
    public long Version = scroll.Version;

    public MotionCurve X = MotionCurve.Rest(scroll.Target.X);
    public MotionCurve Y = MotionCurve.Rest(scroll.Target.Y);

    /// <summary>Where the hand has moved it, also between two pixels and beyond the end.</summary>
    public double RawX = scroll.Target.X;
    public double RawY = scroll.Target.Y;

    /// <summary>Whether it can be beyond its end.</summary>
    public bool IsElastic;

    /// <summary>Gets where it goes.</summary>
    public readonly PointF64 Target => new(X.Target, Y.Target);
}
