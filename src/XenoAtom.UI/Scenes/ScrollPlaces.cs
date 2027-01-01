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

    // So far beyond the end nothing changes any more, and each number below it can be added.
    private const double MaxPull = 1e9;

    // After such a pause without a frame, nobody sees that a motion goes on. A new way begins as from rest.
    private static readonly TimeSpan s_hitch = TimeSpan.FromMilliseconds(100);

    private UnsafeList<ScrollPlace> _places = new();

    public void CopyFrom(ScrollPlaces other)
    {
        _places.Clear();
        Join(other, TimeSpan.Zero);
    }

    /// <summary>Adds the places of another window.</summary>
    /// <param name="other">Those of the other window.</param>
    /// <param name="delay">How much later the time of this one is.</param>
    public void Join(ScrollPlaces other, TimeSpan delay)
    {
        foreach (ref readonly var place in other._places.AsSpan())
        {
            _places.Add(place with { X = place.X with { Curve = place.X.Curve.Delay(delay) }, Y = place.Y with { Curve = place.Y.Curve.Delay(delay) } });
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

    /// <summary>Gets how far the user has scrolled the content in a frame. A list shows <see cref="ShowMade"/> of it.</summary>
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
        isMoving = place.IsMoving(time);

        // The offsets of a scene that no frame had yet can count from another place.
        var offset = place.GetOffset(time);
        offset += scroll.Origin - place.Origin;
        return place.IsElastic ? offset : Clamp(offset, scroll.Max);
    }

    /// <summary>Gets how far the content is scrolled in the last frame that the user has seen, also when there is a newer scene.</summary>
    /// <param name="index">The index of the scroll viewer.</param>
    /// <param name="time">The time of that frame.</param>
    /// <param name="isElastic">Whether it can be beyond its end.</param>
    public PointF64 GetSeenOffset(int index, TimeSpan time, bool isElastic)
    {
        ref readonly var place = ref this[index];
        var offset = place.GetOffset(time);
        return place.IsElastic && isElastic ? offset : Clamp(offset, place.Max);
    }

    /// <summary>Gets the same for a list or a grid, see <see cref="ShowMade"/>.</summary>
    public PointF64 GetSeenOffsetOfMade(int index, TimeSpan time, bool isElastic) => ShowMade(GetSeenOffset(index, time, isElastic), this[index].Rows, this[index].Columns, this[index].Viewport);

    /// <summary>
    /// Gets the nearest offset at which a list or a grid has something in the whole viewport. When the hand is faster than the app, it shows the last rows and columns that it has until the
    /// next ones are there, and not an empty place. The thumb and the next rows are where the hand is.
    /// </summary>
    /// <param name="offset">Where the user has scrolled it.</param>
    /// <param name="rows">The <see cref="SceneScroll.Rows"/>.</param>
    /// <param name="columns">The <see cref="SceneScroll.Columns"/>.</param>
    /// <param name="viewport">The size of the viewport.</param>
    public static PointF64 ShowMade(PointF64 offset, (double Start, double End) rows, (double Start, double End) columns, SizeF64 viewport)
    {
        return new PointF64(Show(offset.X, columns, viewport.Width), Show(offset.Y, rows, viewport.Height));

        static double Show(double offset, (double Start, double End) made, double length)
            => made.End <= 0 ? offset
                : made.Start > 0 && offset < made.Start ? made.Start
                : offset + length > made.End ? Math.Max(made.Start, made.End - length)
                : offset;
    }

    /// <summary>Gets an offset between the ends.</summary>
    public static PointF64 Clamp(PointF64 offset, PointF64 max) => new(Math.Clamp(offset.X, 0, max.X), Math.Clamp(offset.Y, 0, max.Y));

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

            Take(ref this[index], scroll, last, earliest);
        }
    }

    private static void Take(ref ScrollPlace place, in SceneScroll scroll, TimeSpan last, TimeSpan earliest)
    {
        if (scroll.Origin != place.Origin)
        {
            // Also a way goes on as it was. Its end is at another number.
            var shift = scroll.Origin - place.Origin;
            place.Origin = scroll.Origin;
            place.X.Shift(shift.Width);
            place.Y.Shift(shift.Height);
        }

        // Nothing can be seen beyond an end that has come nearer. What the hand pulls gives again from there.
        place.IsElastic &= scroll.Max.X >= place.Max.X && scroll.Max.Y >= place.Max.Y;
        (place.Max, place.Rows, place.Columns, place.Viewport) = (scroll.Max, scroll.Rows, scroll.Columns, scroll.Viewport);
        var (isHeld, isMoving, rest) = (place.IsHeld && scroll.IsEnabled, place.IsMoving(last), GetRest(place, scroll));
        var (target, duration) = (rest, isMoving || isHeld != place.IsHeld ? scroll.ReturnDuration : TimeSpan.Zero);
        var isWritten = place.Version != scroll.Version;
        if (isWritten)
        {
            // The UI thread ignores what it has not heard before this write.
            (place.Version, place.Told, target, duration) = (scroll.Version, scroll.Heard, scroll.Target, scroll.Duration);
        }
        else if (scroll.Heard >= place.Told)
        {
            // The UI thread knows of each scroll. When it still says something else, it is right, also when a scene that would tell why was never drawn.
            target = scroll.Target;
        }

        if (isHeld && !isWritten && !isMoving && target == rest)
        {
            // The hand holds it where it is, with the new ends.
            Move(ref place, scroll, default, isElastic: true, last);
        }
        else if (isWritten || target != place.Target || (isMoving && scroll.ReturnDuration == TimeSpan.Zero))
        {
            // A finger that is still there goes on from the new place.
            Go(ref place, scroll, target, duration, last, earliest);
            place.IsHeld = isHeld;
        }
        else
        {
            place.IsHeld = isHeld;
        }
    }

    /// <summary>Begins a frame. A way that nobody has seen begins with this one.</summary>
    /// <param name="latest">The latest start, about one frame before this one, so that it shows the first step already.</param>
    public void BeginFrame(TimeSpan latest)
    {
        foreach (ref var place in _places.AsSpan())
        {
            place.X.BeginFrame(latest);
            place.Y.BeginFrame(latest);
        }
    }

    /// <summary>The user sees the last frame.</summary>
    /// <param name="late">How much later than expected.</param>
    public void MarkShown(TimeSpan late)
    {
        foreach (ref var place in _places.AsSpan())
        {
            place.X.MarkShown(late);
            place.Y.MarkShown(late);
        }
    }

    /// <summary>Sends the content somewhere, from where it is seen.</summary>
    /// <returns>Whether it is another target than before.</returns>
    public static bool Go(ref ScrollPlace place, in SceneScroll scroll, PointF64 target, TimeSpan duration, TimeSpan last, TimeSpan earliest)
    {
        var old = place.Target;

        // What comes back from beyond the end still does so.
        place.IsElastic &= duration > TimeSpan.Zero && (place.IsHeld || place.IsMoving(last));
        place.IsHeld = false;
        Go(ref place.X, target.X, scroll.Max.X, scroll);
        Go(ref place.Y, target.Y, scroll.Max.Y, scroll);
        return place.Target != old;

        void Go(ref ScrollAxis axis, double raw, double max, in SceneScroll scroll)
        {
            axis.Raw = Math.Clamp(raw, 0, max);
            var to = Round(axis.Raw, scroll, max);
            if (duration == TimeSpan.Zero)
            {
                axis.Curve = MotionCurve.Rest(to);
            }
            else if (axis.Curve.Target != to)
            {
                // What is on its way goes on from there, and what rests begins with a frame that somebody sees.
                var now = axis.Curve.GetPoint(last);
                var start = now.Speed != 0 || last > earliest ? last : earliest;
                axis.Curve = MotionCurve.Spring(now.Position, to, now.Speed, start, duration, 0, Tolerance / scroll.Scale);
                axis.IsNew |= now.Speed == 0 || earliest - last > s_hitch;
            }
        }
    }

    /// <summary>
    /// Moves the content with the hand. What was on its way keeps the rest of it, unless the hand goes against it: then the content stays where the hand brings it from
    /// where it is seen. What still comes back from beyond an end does not have to do so first.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="scroll">The scroll viewer.</param>
    /// <param name="delta">How far.</param>
    /// <param name="isElastic">Whether it gives a little behind the end.</param>
    /// <param name="last">The time of the last frame.</param>
    /// <returns>Whether it is another target than before.</returns>
    public static bool Move(ref ScrollPlace place, in SceneScroll scroll, PointF64 delta, bool isElastic, TimeSpan last)
    {
        var old = place.Target;
        var wasHeld = place.IsHeld;
        place.IsHeld = isElastic;
        place.IsElastic |= isElastic;
        Move(ref place.X, delta.X, scroll.Max.X, scroll.Viewport.Width, scroll);
        Move(ref place.Y, delta.Y, scroll.Max.Y, scroll.Viewport.Height, scroll);
        return place.Target != old;

        void Move(ref ScrollAxis axis, double by, double max, double viewport, in SceneScroll scroll)
        {
            // Nothing gives in a direction in which nothing scrolls.
            var gives = isElastic && max > 0;
            var raw = gives ? Math.Clamp(axis.Raw + by, -MaxPull, max + MaxPull) : Math.Clamp(axis.Raw + by, 0, max);
            axis.Raw = raw;
            var to = raw < 0 ? -Give(-raw, viewport) : raw > max ? max + Give(raw - max, viewport) : Round(raw, scroll, max);
            var seen = axis.Curve.GetPoint(last).Position;
            if (!wasHeld && !gives && to != axis.Curve.Target && (seen < 0 || seen > max || (axis.Curve.Target - seen) * by < 0))
            {
                axis.Raw = Math.Clamp(Math.Clamp(seen, 0, max) + by, 0, max);
                axis.Curve = MotionCurve.Rest(Round(axis.Raw, scroll, max));
                return;
            }

            axis.Curve = wasHeld || gives || axis.Curve.Start == axis.Curve.End ? MotionCurve.Rest(to) : axis.Curve.MoveTo(to);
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
        (place.IsElastic, place.IsHeld) = (true, false);
        Throw(ref place.X, speed.X, scroll.Max.X, scroll);
        Throw(ref place.Y, speed.Y, scroll.Max.Y, scroll);
        return place.Target != old;

        void Throw(ref ScrollAxis axis, double velocity, double max, in SceneScroll scroll)
        {
            var from = axis.Curve.GetPoint(last).Position;
            var start = last > earliest ? last : earliest;

            // A spring without a bounce that begins with this speed at this distance becomes slower all the time, and has no other phase.
            velocity = max > 0 ? velocity : 0;
            var raw = from + (velocity * glideTime);
            var isAtEnd = raw < 0 || raw > max;
            raw = Math.Clamp(raw, 0, max);
            axis.Raw = raw;
            var to = Round(raw, scroll, max);
            var duration = isAtEnd || velocity == 0 ? scroll.ReturnDuration * 2 : TimeSpan.FromSeconds(Math.Tau * glideTime);
            axis.IsNew = true;
            axis.Curve = from == to && velocity == 0 ? MotionCurve.Rest(to) : MotionCurve.Spring(from, to, velocity, start, duration, 0, (isAtEnd ? Tolerance : .5) / scroll.Scale);
        }
    }

    /// <summary>Gets where the content rests with the ends and the pixels of a scene.</summary>
    private static PointF64 GetRest(in ScrollPlace place, in SceneScroll scroll)
    {
        var target = Clamp(place.Target, scroll.Max);
        return new PointF64(Round(target.X, scroll, scroll.Max.X), Round(target.Y, scroll, scroll.Max.Y));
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

    /// <summary>The number of the last scroll of the user that the UI thread was told of.</summary>
    public long Told = scroll.Heard;

    /// <summary>The <see cref="SceneScroll.Origin"/> from which its offsets count.</summary>
    public SizeF64 Origin = scroll.Origin;

    public ScrollAxis X = new(scroll.Target.X);
    public ScrollAxis Y = new(scroll.Target.Y);

    /// <summary>Whether it can be beyond its end.</summary>
    public bool IsElastic;

    /// <summary>Whether fingers hold it, and it stays where they pull it.</summary>
    public bool IsHeld;

    /// <summary>The end of the content in the last scene.</summary>
    public PointF64 Max = scroll.Max;

    /// <summary>The <see cref="SceneScroll.Rows"/> of the last scene.</summary>
    public (double Start, double End) Rows = scroll.Rows;

    /// <summary>The <see cref="SceneScroll.Columns"/> of the last scene.</summary>
    public (double Start, double End) Columns = scroll.Columns;

    /// <summary>The size of the viewport in the last scene.</summary>
    public SizeF64 Viewport = scroll.Viewport;

    /// <summary>Gets where it goes.</summary>
    public readonly PointF64 Target => new(X.Curve.Target, Y.Curve.Target);

    /// <summary>Gets where it is.</summary>
    public readonly PointF64 GetOffset(TimeSpan time) => new(X.Curve.GetPoint(time).Position, Y.Curve.GetPoint(time).Position);

    /// <summary>Gets whether it is on its way.</summary>
    public readonly bool IsMoving(TimeSpan time) => time < X.Curve.End || time < Y.Curve.End;
}

/// <summary>One direction of a <see cref="ScrollPlace"/>.</summary>
internal struct ScrollAxis(double offset)
{
    public MotionCurve Curve = MotionCurve.Rest(offset);

    /// <summary>Where the hand has moved it, also between two pixels and beyond the end.</summary>
    public double Raw = offset;

    /// <summary>Whether it was at rest, and nobody has seen a frame of its way.</summary>
    public bool IsNew;

    // How much later than expected the user has seen the first frame of its way.
    private TimeSpan _late;

    /// <summary>Lets its offsets count from another place.</summary>
    public void Shift(double by)
    {
        if (by != 0)
        {
            (Raw, Curve) = (Raw + by, Curve.MoveTo(Curve.Target + by));
        }
    }

    public void BeginFrame(TimeSpan latest)
    {
        if (_late > TimeSpan.Zero)
        {
            Curve = Curve.Delay(_late);
            _late = TimeSpan.Zero;
        }

        if (IsNew && latest > Curve.Start)
        {
            Curve = Curve.Delay(latest - Curve.Start);
        }
    }

    public void MarkShown(TimeSpan late)
    {
        _late = IsNew ? late : TimeSpan.Zero;
        IsNew = false;
    }
}
