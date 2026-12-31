// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>How long something takes to get to its place, and whether it bounces there.</summary>
/// <remarks>
/// <para>
/// All times are note values with 120 beats per minute, so they fit each other. <see cref="MotionSettings.Speed"/> makes all of them faster or slower.
/// </para>
/// <para>The default value takes no time.</para>
/// </remarks>
public readonly record struct Motion
{
    /// <summary>Initializes a new instance of the <see cref="Motion"/> struct without a bounce.</summary>
    /// <param name="duration">How long it takes at normal speed.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is negative.</exception>
    public Motion(TimeSpan duration) : this(duration, bounce: 0)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="Motion"/> struct.</summary>
    /// <param name="duration">How long it takes at normal speed.</param>
    /// <param name="bounce">How much it goes too far and comes back: 0 for not at all, up to less than 1. Only what the hand has thrown should do this.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is negative, or <paramref name="bounce"/> is not in its range.</exception>
    public Motion(TimeSpan duration, double bounce)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        if (!(bounce is >= 0 and < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(bounce), bounce, "A bounce is at least 0 and less than 1.");
        }

        (Duration, Bounce) = (duration, bounce);
    }

    /// <summary>Gets the one that takes no time.</summary>
    public static Motion None => default;

    /// <summary>Gets the shortest one, 62.5 ms: a press, a menu that closes.</summary>
    public static Motion Grace => new(TimeSpan.FromMilliseconds(62.5));

    /// <summary>Gets the one of 125 ms: a pointer that leaves, the thumb of a switch, a menu that opens.</summary>
    public static Motion Sixteenth => new(TimeSpan.FromMilliseconds(125));

    /// <summary>Gets the one of 187.5 ms: a dialog, room for something that opens.</summary>
    public static Motion DottedSixteenth => new(TimeSpan.FromMilliseconds(187.5));

    /// <summary>Gets the one of 250 ms: a pane that opens, a row that moves.</summary>
    public static Motion Eighth => new(TimeSpan.FromMilliseconds(250));

    /// <summary>Gets the one of 500 ms: a page, a large plate.</summary>
    public static Motion Quarter => new(TimeSpan.FromMilliseconds(500));

    /// <summary>Gets how long it takes at normal speed.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Gets how much it goes too far and comes back, from 0 to less than 1.</summary>
    public double Bounce { get; }

    /// <summary>
    /// Gets whether the first frame already shows a part of the way, because nothing else there tells that something happens. This is only for what begins at rest.
    /// </summary>
    internal bool HasFirstStep { get; init; }

    /// <summary>Gets how long it takes at another speed.</summary>
    /// <param name="speed">How fast it is, see <see cref="MotionSettings.Speed"/>. With 2 it takes half of the time.</param>
    /// <returns>The time.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="speed"/> is not a positive number.</exception>
    public TimeSpan GetDuration(double speed) => speed > 0 && double.IsFinite(speed)
        ? new TimeSpan((long)Math.Min(Duration.Ticks / speed, long.MaxValue / 2))
        : throw new ArgumentOutOfRangeException(nameof(speed), speed, "A speed is a positive number.");
}
