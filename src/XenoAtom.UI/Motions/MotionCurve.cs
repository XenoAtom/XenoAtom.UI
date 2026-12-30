// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// The way of one number to its target, as a formula of the time. Nothing has to count frames: the formula gives the place for each moment, so a missed
/// frame changes nothing, and two threads that ask for the same moment get the same place.
/// </summary>
/// <remarks>
/// <para>
/// The time is the one of any clock that does not go back. The numbers stay exact when the clock runs for years, because only the time since
/// <see cref="Start"/> counts.
/// </para>
/// <para>To send it somewhere else on the way, start a new curve with the <see cref="MotionPoint"/> of now:</para>
/// <code>
/// var way = MotionCurve.Spring(0, 200, speed: 0, clock.Now, TimeSpan.FromMilliseconds(250), bounce: 0, tolerance: .05);
/// var now = way.GetPoint(clock.Now);
/// way = MotionCurve.Spring(now.Position, 80, now.Speed, clock.Now, TimeSpan.FromMilliseconds(250), bounce: 0, tolerance: .05);
/// </code>
/// <para>The default value rests at 0.</para>
/// </remarks>
public readonly record struct MotionCurve
{
    private readonly Kind _kind;

    // The way from the target at the start.
    private readonly double _way;

    // For a spring the factor of the sine, otherwise the speed at the start.
    private readonly double _push;

    // For a spring how fast it calms down, otherwise 1 / duration.
    private readonly double _rate;

    // How fast a spring swings, or 0 when it does not.
    private readonly double _swing;

    private MotionCurve(Kind kind, double way, double target, double push, double rate, double swing, TimeSpan start, TimeSpan end)
    {
        (_kind, _way, Target, _push, _rate, _swing) = (kind, way, target, push, rate, swing);
        (Start, End) = (start, end);
    }

    private enum Kind : byte
    {
        Rest,
        Spring,
        Ease,
        Linear,
    }

    /// <summary>Gets where it goes.</summary>
    public double Target { get; }

    /// <summary>Gets when it starts. Before this it is where it starts.</summary>
    public TimeSpan Start { get; }

    /// <summary>Gets when it has arrived. From then on it is exactly at <see cref="Target"/> and has no speed.</summary>
    public TimeSpan End { get; }

    /// <summary>Creates one that is at its target already.</summary>
    /// <param name="target">The place.</param>
    /// <returns>The curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is not finite.</exception>
    public static MotionCurve Rest(double target)
    {
        Verify(target, nameof(target));
        return new MotionCurve(Kind.Rest, 0, target, 0, 0, 0, default, default);
    }

    /// <summary>Creates the way of a spring. It keeps the speed that it starts with, so it is the one for what can get a new target on the way.</summary>
    /// <param name="from">The place at the start.</param>
    /// <param name="target">Where it goes.</param>
    /// <param name="speed">The speed at the start, for one second.</param>
    /// <param name="start">When it starts.</param>
    /// <param name="duration">
    /// How long it takes. After this time a spring without a bounce has made 98.6 % of its way, and the rest is hardly seen. With zero it arrives at once.
    /// </param>
    /// <param name="bounce">How much it goes too far and comes back: 0 for not at all, up to less than 1. With 0.3 this is 4.6 % of the way.</param>
    /// <param name="tolerance">How far from the target nobody sees a difference. <see cref="End"/> is when it stays within this distance.</param>
    /// <returns>The curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A number is not finite, <paramref name="duration"/> is negative, <paramref name="bounce"/> is not in its range, or <paramref name="tolerance"/> is not
    /// positive.
    /// </exception>
    public static MotionCurve Spring(double from, double target, double speed, TimeSpan start, TimeSpan duration, double bounce, double tolerance)
    {
        Verify(from, target, speed, duration);
        if (!(bounce is >= 0 and < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(bounce), bounce, "A bounce is at least 0 and less than 1.");
        }

        if (!(tolerance > 0 && double.IsFinite(tolerance)))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "A tolerance is a positive number.");
        }

        // The damping is 1 - bounce. The root is written so that a very small bounce is not lost in it.
        var frequency = Math.Tau / duration.TotalSeconds;
        var rate = (1 - bounce) * frequency;
        var swing = Math.Sqrt(bounce * (2 - bounce)) * frequency;
        var way = from - target;
        var push = speed + (rate * way);
        if (duration == TimeSpan.Zero || !double.IsFinite(way) || !double.IsFinite(push))
        {
            return Rest(target);
        }

        var time = GetCalmTime(Math.Abs(way), Math.Abs(push), rate, swing, tolerance);
        return new MotionCurve(Kind.Spring, way, target, push, rate, swing, start, Add(start, time));
    }

    /// <summary>
    /// Creates a way that takes exactly a time: it leaves softly, or with the speed that it has already, and arrives softly. With a high speed it can go
    /// too far and come back.
    /// </summary>
    /// <param name="from">The place at the start.</param>
    /// <param name="target">Where it goes.</param>
    /// <param name="speed">The speed at the start, for one second.</param>
    /// <param name="start">When it starts.</param>
    /// <param name="duration">How long it takes. With zero it arrives at once.</param>
    /// <returns>The curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite, or <paramref name="duration"/> is negative.</exception>
    public static MotionCurve Ease(double from, double target, double speed, TimeSpan start, TimeSpan duration)
        => CreateTimed(Kind.Ease, from, target, speed, start, duration);

    /// <summary>
    /// Creates a way with the same speed from the start to the end. This is for a fade: the eye sees no edge where an opacity starts, but it does where a
    /// place starts.
    /// </summary>
    /// <param name="from">The value at the start.</param>
    /// <param name="target">The value at the end.</param>
    /// <param name="start">When it starts.</param>
    /// <param name="duration">How long it takes. With zero it arrives at once.</param>
    /// <returns>The curve.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite, or <paramref name="duration"/> is negative.</exception>
    public static MotionCurve Linear(double from, double target, TimeSpan start, TimeSpan duration)
        => CreateTimed(Kind.Linear, from, target, 0, start, duration);

    /// <summary>Gets the same way to another place: each moment is as far from the target as before.</summary>
    internal MotionCurve MoveTo(double target) => new(_kind, _way, target, _push, _rate, _swing, Start, End);

    /// <summary>Gets the same way at a later time, or at an earlier one when the time is negative.</summary>
    internal MotionCurve Delay(TimeSpan time) => _kind == Kind.Rest ? this : new(_kind, _way, Target, _push, _rate, _swing, Start + time, AddTime(End, time));

    /// <summary>Gets where it is at a moment.</summary>
    /// <param name="time">The moment, on the clock of <see cref="Start"/>.</param>
    /// <returns>The place and the speed.</returns>
    public MotionPoint GetPoint(TimeSpan time)
    {
        if (time >= End)
        {
            return new MotionPoint(Target, 0);
        }

        // The difference of two times always fits, also when one of them is far below zero.
        var seconds = time <= Start ? 0 : unchecked((ulong)(time.Ticks - Start.Ticks)) / (double)TimeSpan.TicksPerSecond;
        double way, speed;
        switch (_kind)
        {
            case Kind.Spring:
            {
                var calm = Math.Exp(-_rate * seconds);
                var (sin, cos) = _swing > 0 ? Math.SinCos(_swing * seconds) : (0, 1);
                var turn = _swing > 0 ? sin / _swing : seconds;
                way = calm * ((_way * cos) + (_push * turn));
                speed = (calm * ((_push * cos) - (_way * _swing * sin))) - (_rate * way);
                break;
            }
            case Kind.Ease:
            {
                var part = Math.Min(1, seconds * _rate);
                var rest = 1 - part;
                var push = _push / _rate;
                var line = (_way * (1 + (2 * part))) + (push * part);
                way = rest * rest * line;
                speed = _rate * rest * ((rest * ((2 * _way) + push)) - (2 * line));
                break;
            }
            default:
                way = _way * (1 - Math.Min(1, seconds * _rate));
                speed = -_way * _rate;
                break;
        }

        // With numbers near the limit of a double, a step of the calculation can be too large for one.
        var position = Target + way;
        return double.IsFinite(position) && double.IsFinite(speed) ? new MotionPoint(position, speed) : new MotionPoint(Target, 0);
    }

    private static MotionCurve CreateTimed(Kind kind, double from, double target, double speed, TimeSpan start, TimeSpan duration)
    {
        Verify(from, target, speed, duration);
        var way = from - target;
        var isAtTarget = way == 0 && speed == 0;
        return isAtTarget || duration == TimeSpan.Zero || !double.IsFinite(way)
            ? Rest(target)
            : new MotionCurve(kind, way, target, speed, 1 / duration.TotalSeconds, 0, start, AddTime(start, duration));
    }

    /// <summary>Finds a time from which on a spring stays within the tolerance.</summary>
    /// <param name="way">The way from the target at the start.</param>
    /// <param name="push">The factor of the sine.</param>
    /// <param name="rate">How fast it calms down.</param>
    /// <param name="swing">How fast it swings, or 0.</param>
    /// <param name="tolerance">The distance from the target.</param>
    private static double GetCalmTime(double way, double push, double rate, double swing, double tolerance)
    {
        // With or without a bounce, the way that is left is at most exp(-rate * t) * (way + push * t). The start of the search is after the last time at which
        // this is the tolerance, because push * t is at most exp(rate * t / 2) * 2 * push / (e * rate).
        var time = 2 / rate * (Math.Log(way + (2 * push / (Math.E * rate))) - Math.Log(tolerance));
        if (!(time > 0))
        {
            return 0;
        }

        // From there Newton's method only goes down to that time and never below it, so each step is an answer, and few are good enough.
        for (var i = 0; i < 6; i++)
        {
            var bound = way + (push * time);
            var next = time - ((Math.Log(bound) - (rate * time) - Math.Log(tolerance)) / ((push / bound) - rate));
            if (!(next >= 0 && next < time))
            {
                break;
            }

            time = next;
        }

        // For a strong bounce the height of its waves is the better limit.
        return swing > 0 ? Math.Min(time, Math.Max(0, (Math.Log(Math.Sqrt((way * way) + (push / swing * (push / swing)))) - Math.Log(tolerance)) / rate)) : time;
    }

    private static TimeSpan AddTime(TimeSpan start, TimeSpan duration)
        => duration > TimeSpan.Zero && start > TimeSpan.MaxValue - duration ? TimeSpan.MaxValue : start + duration;

    private static TimeSpan Add(TimeSpan start, double seconds)
    {
        var ticks = start.Ticks + Math.Ceiling(seconds * TimeSpan.TicksPerSecond);
        return ticks < long.MaxValue ? new TimeSpan(start.Ticks + (long)Math.Ceiling(seconds * TimeSpan.TicksPerSecond)) : TimeSpan.MaxValue;
    }

    private static void Verify(double from, double target, double speed, TimeSpan duration)
    {
        Verify(from, nameof(from));
        Verify(target, nameof(target));
        Verify(speed, nameof(speed));
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
    }

    private static void Verify(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The number is not finite.");
        }
    }
}
