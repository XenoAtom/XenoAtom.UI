// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// How something comes and goes: it fades, slides or grows, or does several of them at once. When the user wants less motion, it only fades.
/// </summary>
/// <example>
/// <code>
/// new If(isOpen, () => new Details()).Transition(Transition.Fade.And(Transition.Slide(0, 4)), Motion.Sixteenth);
/// </code>
/// </example>
public readonly record struct Transition
{
    // So that the default is a visual of its normal size.
    private readonly double _lessScale;

    private Transition(bool fades, SizeF64 way, double scale) => (Fades, Way, _lessScale) = (fades, way, 1 - scale);

    /// <summary>Gets the one that does nothing: everything is there at once, and gone at once.</summary>
    public static Transition None => default;

    /// <summary>Gets the one that fades.</summary>
    public static Transition Fade => new(fades: true, default, 1);

    /// <summary>Gets the one of something whose room goes with it: what stands below comes over it.</summary>
    internal static Transition Cover => new(fades: false, default, 1) { Covers = true };

    /// <summary>
    /// Gets how much of a fade the first frame shows already. With nothing of it the user would see the answer to a press one frame later than without a motion.
    /// </summary>
    internal double Head { get; init; }

    /// <summary>Gets whether what leaves is hidden from its lower edge on.</summary>
    internal bool Covers { get; private init; }

    /// <summary>Gets whether it fades.</summary>
    public bool Fades { get; }

    /// <summary>Gets from where it slides to its place, and to where it goes.</summary>
    public SizeF64 Way { get; }

    /// <summary>Gets the size from which it grows, and to which it shrinks. 1 is its normal one.</summary>
    public double Scale => 1 - _lessScale;

    /// <summary>Creates the one that slides.</summary>
    /// <param name="x">How far to the right of its place it starts, and ends when it goes.</param>
    /// <param name="y">How far below its place it starts, and ends when it goes.</param>
    /// <returns>The transition.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A number is not finite.</exception>
    public static Transition Slide(double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            throw new ArgumentOutOfRangeException(double.IsFinite(x) ? nameof(y) : nameof(x), "The number is not finite.");
        }

        return new Transition(fades: false, new SizeF64(x, y), 1);
    }

    /// <summary>Creates the one that grows from its center.</summary>
    /// <param name="scale">The size at the start, such as 0.95. 1 is the normal size.</param>
    /// <returns>The transition.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is negative or not finite.</exception>
    public static Transition Grow(double scale) => scale >= 0 && double.IsFinite(scale)
        ? new Transition(fades: false, default, scale)
        : throw new ArgumentOutOfRangeException(nameof(scale), scale, "A size is not negative.");

    /// <summary>Does two of them at once.</summary>
    /// <param name="other">The other one.</param>
    /// <returns>The transition.</returns>
    public Transition And(Transition other)
        => new(Fades || other.Fades, new SizeF64(Way.Width + other.Way.Width, Way.Height + other.Way.Height), Scale * other.Scale) { Covers = Covers || other.Covers, Head = Math.Max(Head, other.Head) };
}
