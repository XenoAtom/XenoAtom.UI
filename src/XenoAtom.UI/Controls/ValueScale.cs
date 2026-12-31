// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Where a value is between the smallest and the largest one, such as on a scale for frequencies, where each octave has the same length.</summary>
/// <remarks>
/// <code>
/// new Dial(cutoff) { Name = "Cutoff", Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic };
/// new Meter { Name = "Output", Minimum = -60, Maximum = 6, Scale = ValueScale.Decibels };
/// </code>
/// One of your own derives from it. It keeps nothing, so all controls can share one.
/// </remarks>
public abstract class ValueScale
{
    /// <summary>Initializes a new instance of the <see cref="ValueScale"/> class.</summary>
    protected ValueScale()
    {
    }

    /// <summary>Gets the scale on which the same distance is the same difference. This is the default.</summary>
    public static ValueScale Linear { get; } = new LinearScale();

    /// <summary>Gets the scale on which the same distance is the same factor, such as for a frequency or a time. With a smallest value of 0 or less it is <see cref="Linear"/>.</summary>
    public static ValueScale Logarithmic { get; } = new LogarithmicScale();

    /// <summary>
    /// Gets the scale of a level in decibels as on a VU meter or on a mixing desk: the loud part, where the values matter, has the most room. It halves its room with each 12 dB down.
    /// </summary>
    public static ValueScale Decibels { get; } = new DecibelScale();

    /// <summary>Creates a scale that gives small values more room, or large ones.</summary>
    /// <param name="exponent">With 2 a quarter of the range is in the middle, such as for a time from 0 on. With 1 it is <see cref="Linear"/>, and with .5 large values have more room.</param>
    /// <returns>The scale.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="exponent"/> is not more than 0 or is not finite.</exception>
    public static ValueScale Power(double exponent)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exponent);
        return double.IsFinite(exponent) ? new PowerScale(exponent) : throw new ArgumentOutOfRangeException(nameof(exponent), exponent, "The exponent must be finite.");
    }

    /// <summary>Gets where a value is. <see cref="GetValue"/> is the way back.</summary>
    /// <param name="value">The value, in the range.</param>
    /// <param name="minimum">The smallest value.</param>
    /// <param name="maximum">The largest value, which is more than <paramref name="minimum"/>.</param>
    /// <returns>The place, from 0 for the smallest value to 1 for the largest one. A larger value is never before a smaller one.</returns>
    protected internal abstract double GetFraction(double value, double minimum, double maximum);

    /// <summary>Gets the value at a place.</summary>
    /// <param name="fraction">The place, from 0 to 1.</param>
    /// <param name="minimum">The smallest value.</param>
    /// <param name="maximum">The largest value, which is more than <paramref name="minimum"/>.</param>
    /// <returns>The value.</returns>
    protected internal abstract double GetValue(double fraction, double minimum, double maximum);

    private sealed class LinearScale : ValueScale
    {
        protected internal override double GetFraction(double value, double minimum, double maximum) => RangeMath.GetFraction(value, minimum, maximum);

        protected internal override double GetValue(double fraction, double minimum, double maximum) => RangeMath.GetValue(fraction, minimum, maximum, step: 0);
    }

    private sealed class LogarithmicScale : ValueScale
    {
        protected internal override double GetFraction(double value, double minimum, double maximum)
            => minimum > 0 ? (Math.Log(value) - Math.Log(minimum)) / (Math.Log(maximum) - Math.Log(minimum)) : Linear.GetFraction(value, minimum, maximum);

        protected internal override double GetValue(double fraction, double minimum, double maximum)
            // Both ends for themselves, because one divided by the other can be larger than the largest number.
            => minimum > 0 ? Math.Pow(minimum, 1 - fraction) * Math.Pow(maximum, fraction) : Linear.GetValue(fraction, minimum, maximum);
    }

    private sealed class DecibelScale : ValueScale
    {
        // A value counts as 2 to the power of a twelfth of it, measured from the end, so that no range is too far away.
        private const double Halving = 12;

        // In a smaller range the scale is straight, and the powers of its ends would be the same number.
        private const double Least = 1e-5;

        protected internal override double GetFraction(double value, double minimum, double maximum)
        {
            if (maximum - minimum < Least)
            {
                return Linear.GetFraction(value, minimum, maximum);
            }

            var least = Math.Pow(2, (minimum - maximum) / Halving);
            return (Math.Pow(2, (value - maximum) / Halving) - least) / (1 - least);
        }

        protected internal override double GetValue(double fraction, double minimum, double maximum)
        {
            if (maximum - minimum < Least)
            {
                return Linear.GetValue(fraction, minimum, maximum);
            }

            var least = Math.Pow(2, (minimum - maximum) / Halving);
            return Math.Max(minimum, maximum + (Halving * Math.Log2(least + (fraction * (1 - least)))));
        }
    }

    private sealed class PowerScale(double exponent) : ValueScale
    {
        protected internal override double GetFraction(double value, double minimum, double maximum) => Math.Pow(RangeMath.GetFraction(value, minimum, maximum), 1 / exponent);

        protected internal override double GetValue(double fraction, double minimum, double maximum) => RangeMath.GetValue(Math.Pow(fraction, exponent), minimum, maximum, step: 0);
    }
}
