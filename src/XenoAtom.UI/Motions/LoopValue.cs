// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// A number that changes while a loop goes round, such as how visible a mark of a spinner is. It is a formula of the time, so the window can calculate it for each frame without the application.
/// </summary>
/// <remarks>
/// <code>
/// var soft = LoopValue.Wave(.2, 1);                        // From .2 up to 1, and back
/// var turn = LoopValue.Line(0, 1);                         // Evenly from 0 to 1, such as one turn
/// var flash = LoopValue.Flash(.15, 1);                     // Up to 1 quickly, and slowly down again
/// var way = LoopValue.Through((0, 0), (.4, 1), (.6, 1));   // Through places, each at its part of the loop
/// </code>
/// A number is a value that stays: <c>Opacity(.5)</c>. Nobody sees where a loop begins when its value is the same at both ends, or when both ends look the same, as after a whole turn.
/// </remarks>
public readonly struct LoopValue
{
    /// <summary>The part of the loop in which a flash comes. A jump would be a flicker.</summary>
    private const double Rise = .12;

    private readonly LoopStep[]? _steps;
    private readonly Kind _kind;
    private readonly double _from;
    private readonly double _to;

    private LoopValue(Kind kind, double from, double to)
    {
        Verify(from, nameof(from));
        Verify(to, nameof(to));
        (_kind, _from, _to) = (from == to ? Kind.Constant : kind, from, to);
    }

    private LoopValue(LoopStep[] steps) => (_kind, _steps) = (Kind.Steps, steps);

    /// <summary>Gets whether it is always the same.</summary>
    public bool IsConstant => _kind == Kind.Constant;

    /// <summary>Creates one that goes softly up and down again.</summary>
    /// <param name="low">The value at the start and at the end of the loop.</param>
    /// <param name="high">The value in the middle. It can be the smaller one.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    public static LoopValue Wave(double low, double high) => new(Kind.Wave, low, high);

    /// <summary>Creates one that goes evenly from one value to another, and is at the first one again when the next loop begins.</summary>
    /// <param name="from">The value at the start.</param>
    /// <param name="to">The value at the end.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    public static LoopValue Line(double from, double to) => new(Kind.Line, from, to);

    /// <summary>Creates one that comes quickly and goes slowly, such as a light that goes round.</summary>
    /// <param name="low">The value at the start and at the end of the loop.</param>
    /// <param name="high">The value soon after the start.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    public static LoopValue Flash(double low, double high) => new(Kind.Flash, low, high);

    /// <summary>Creates one that passes some values, each at its part of the loop. After the last one it goes to the first one of the next loop, unless one stands at 1.</summary>
    /// <param name="steps">The values in their order. The way from one to the next is soft, see <see cref="LoopStep.Ease"/>.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException"><paramref name="steps"/> is empty, or their times go back.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A time is not from 0 to 1, or a value is not finite.</exception>
    public static LoopValue Through(params ReadOnlySpan<LoopStep> steps)
    {
        if (steps.IsEmpty)
        {
            throw new ArgumentException("A loop has at least one value.", nameof(steps));
        }

        for (var i = 0; i < steps.Length; i++)
        {
            if (!(steps[i].Time is >= 0 and <= 1))
            {
                throw new ArgumentOutOfRangeException(nameof(steps), steps[i].Time, "A part of a loop is from 0 to 1.");
            }

            Verify(steps[i].Value, nameof(steps));
            if (i > 0 && steps[i].Time < steps[i - 1].Time)
            {
                throw new ArgumentException($"The value {i} is earlier than the one before.", nameof(steps));
            }
        }

        var kept = steps.ToArray();
        return Array.TrueForAll(kept, step => step.Value == kept[0].Value) ? kept[0].Value : new LoopValue(kept);
    }

    /// <summary>Creates one that stays.</summary>
    /// <param name="value">The value.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not finite.</exception>
    public static implicit operator LoopValue(double value) => new(Kind.Constant, value, value);

    /// <summary>Gets the value at a part of the loop.</summary>
    /// <param name="time">The part. After 1 the next loop begins, and before 0 is the one before.</param>
    /// <returns>The value.</returns>
    public double GetValue(double time)
    {
        if (_kind == Kind.Constant)
        {
            return _from;
        }

        time -= Math.Floor(time);
        return _kind switch
        {
            Kind.Line => _from + (time * (_to - _from)),
            Kind.Wave => _from + ((_to - _from) * .5 * (1 - Math.Cos(Math.Tau * time))),
            Kind.Flash => _from + ((_to - _from) * (time < Rise ? Smooth(time / Rise) : Math.Pow((1 - time) / (1 - Rise), 1.7))),
            _ => GetStepped(_steps, time),
        };
    }

    /// <summary>Gets the lowest and the highest value between two parts of the loop. A jump at one of them does not count, because its two sides are in two pieces.</summary>
    internal (double Low, double High) GetRange(double from, double to)
    {
        if (_kind == Kind.Constant)
        {
            return (_from, _from);
        }

        // So little that nobody sees it, and more than the rounding of the time.
        (from, to) = (from + 1e-9, to - 1e-9);
        var (low, high) = (double.PositiveInfinity, double.NegativeInfinity);
        Add(GetValue(from));
        Add(GetValue(to));

        // Between these places it only goes up, or only down.
        switch (_kind)
        {
            case Kind.Line:
                Pass(0, _from);
                Pass(1, _to);
                break;
            case Kind.Wave:
                Pass(0, _from);
                Pass(.5, _to);
                break;
            case Kind.Flash:
                Pass(0, _from);
                Pass(Rise, _to);
                break;
            default:
                foreach (var step in _steps!)
                {
                    Pass(step.Time, step.Value);
                }

                break;
        }

        return (low, high);

        void Add(double value) => (low, high) = (Math.Min(low, value), Math.Max(high, value));

        void Pass(double time, double value)
        {
            if (Math.Ceiling(from - time) + time <= to)
            {
                Add(value);
            }
        }
    }

    private static double GetStepped(ReadOnlySpan<LoopStep> steps, double time)
    {
        var next = 0;
        while (next < steps.Length && steps[next].Time <= time)
        {
            next++;
        }

        // The way around the end of the loop goes from the last one to the first one.
        var from = steps[next == 0 ? ^1 : next - 1];
        var to = steps[next == steps.Length ? 0 : next];
        var start = next == 0 ? from.Time - 1 : from.Time;
        var length = (next == steps.Length ? to.Time + 1 : to.Time) - start;
        if (length <= 0)
        {
            return from.Value;
        }

        var part = (time - start) / length;
        part = from.Ease switch
        {
            LoopEase.Even => part,
            LoopEase.SlowStart => part * part * part,
            LoopEase.SlowEnd => 1 - Math.Pow(1 - part, 3),
            LoopEase.Hold => 0,
            _ => Smooth(part),
        };

        // Rounding can bring the part a little above 1, and a size must not go below 0 by that.
        return from.Value + (Math.Min(part, 1) * (to.Value - from.Value));
    }

    // Its speed is 0 at both ends, and so is the change of its speed. So nothing jerks there.
    private static double Smooth(double part) => part * part * part * ((part * ((part * 6) - 15)) + 10);

    private static void Verify(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value is not finite.");
        }
    }

    private enum Kind : byte
    {
        Constant,
        Line,
        Wave,
        Flash,
        Steps,
    }
}

/// <summary>A value at a part of a loop, see <see cref="LoopValue.Through"/>.</summary>
/// <param name="Time">The part of the loop, from 0 to 1.</param>
/// <param name="Value">The value there.</param>
public readonly record struct LoopStep(double Time, double Value)
{
    /// <summary>Gets how it goes from here to the next value. By default softly.</summary>
    public LoopEase Ease { get; init; }

    /// <summary>Creates a step from two numbers.</summary>
    /// <param name="step">The part of the loop, and the value there.</param>
    public static implicit operator LoopStep((double Time, double Value) step) => new(step.Time, step.Value);

    /// <summary>Creates a step from two numbers and the way to the next one.</summary>
    /// <param name="step">The part of the loop, the value there, and how it goes on.</param>
    public static implicit operator LoopStep((double Time, double Value, LoopEase Ease) step) => new(step.Time, step.Value) { Ease = step.Ease };
}

/// <summary>How a <see cref="LoopValue"/> goes from one value to the next.</summary>
public enum LoopEase
{
    /// <summary>It begins and ends slowly.</summary>
    Smooth,

    /// <summary>It always has the same speed.</summary>
    Even,

    /// <summary>It begins slowly and is fast at the end, such as something that falls.</summary>
    SlowStart,

    /// <summary>It begins fast and ends slowly, such as something that was thrown up.</summary>
    SlowEnd,

    /// <summary>It stays, and is at the next value at once.</summary>
    Hold,
}
