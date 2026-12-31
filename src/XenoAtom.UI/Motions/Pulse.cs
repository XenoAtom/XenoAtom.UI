// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// An opacity that repeats without the application, so it does not stop while a handler works: a caret, a lamp, a part of a spinner.
/// <see cref="Rendering.DrawContext.Pulsing"/> uses it.
/// </summary>
/// <remarks>
/// It is a formula of the time, so all that have the same one are in step. When the user wants less motion, everything stands still and is seen.
/// </remarks>
public readonly record struct Pulse
{
    private readonly double _hidden;

    private Pulse(Motion period, double from, double to, double low, bool isSoft)
    {
        if (!(low is >= 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(low), low, "An opacity is from 0 to 1.");
        }

        if (period.Duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(period), period, "A period takes some time.");
        }

        (Period, From, To, _hidden, IsSoft) = (period, from, to, 1 - low, isSoft);
    }

    /// <summary>Gets the time after which it begins again.</summary>
    public Motion Period { get; }

    /// <summary>Gets the part of the period, from 0 to 1, at which it is fully seen for the first time.</summary>
    public double From { get; }

    /// <summary>Gets the part of the period until which it is fully seen.</summary>
    public double To { get; }

    /// <summary>Gets the opacity in the rest of the period.</summary>
    public double Low => 1 - _hidden;

    /// <summary>Gets whether it changes all the time. Otherwise it changes twice in a period, and between this no frame is drawn.</summary>
    public bool IsSoft { get; }

    /// <summary>Gets when the first period begins, on the clock of the application. By default all begin together. A caret begins again with each key.</summary>
    public TimeSpan Start { get; init; }

    /// <summary>Creates one that is seen in the first half of a period, and not in the second.</summary>
    /// <param name="period">The period.</param>
    /// <returns>The pulse.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> takes no time.</exception>
    public static Pulse Blink(Motion period) => new(period, 0, .5, 0, isSoft: false);

    /// <summary>Creates one that is seen in a part of a period, such as one of the blocks of a spinner.</summary>
    /// <param name="period">The period.</param>
    /// <param name="from">The start of the part, from 0 to 1.</param>
    /// <param name="to">The end of the part, from <paramref name="from"/> to 1.</param>
    /// <param name="low">The opacity in the rest of the period.</param>
    /// <returns>The pulse.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not in its range, or <paramref name="period"/> takes no time.</exception>
    public static Pulse Step(Motion period, double from, double to, double low)
    {
        if (!(from is >= 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(from), from, "A part of a period is from 0 to 1.");
        }

        if (!(to >= from && to <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(to), to, "The end is after the start, and at most 1.");
        }

        return new Pulse(period, from, to, low, isSoft: false);
    }

    /// <summary>Creates one that goes softly down and up again.</summary>
    /// <param name="period">The period.</param>
    /// <param name="low">The lowest opacity.</param>
    /// <returns>The pulse.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="low"/> is not from 0 to 1, or <paramref name="period"/> takes no time.</exception>
    public static Pulse Breathe(Motion period, double low) => new(period, 0, 0, low, isSoft: true);

    /// <summary>Gets the opacity at a moment.</summary>
    /// <param name="time">The moment, on the clock of the application.</param>
    /// <param name="speed">How fast it is, see <see cref="MotionSettings.Speed"/>.</param>
    /// <returns>The opacity, and when it changes: the same moment for one that changes all the time, or <see cref="TimeSpan.MaxValue"/> for never.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="speed"/> is not a positive number.</exception>
    public (double Opacity, TimeSpan Next) GetValue(TimeSpan time, double speed)
    {
        var period = Period.GetDuration(speed).Ticks;
        if (period <= 0 || _hidden == 0)
        {
            return (1, TimeSpan.MaxValue);
        }

        // Also a time before the start has a place in a period.
        var place = (time.Ticks - Start.Ticks) % period;
        place += place < 0 ? period : 0;
        if (IsSoft)
        {
            return (1 - (_hidden * .5 * (1 - Math.Cos(Math.Tau * place / period))), time);
        }

        var (from, to) = ((long)(From * period), (long)(To * period));
        if (from == 0 && to == period)
        {
            return (1, TimeSpan.MaxValue);
        }

        if (from == to)
        {
            return (Low, TimeSpan.MaxValue);
        }

        // With a part that ends or begins with the period, one of the two is the next period.
        var next = place < from ? from : place < to ? to : period + from;
        return (place >= from && place < to ? 1 : Low, time + new TimeSpan(next - place));
    }
}
