// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>
/// How large a visual wants to be, and whether it can grow or shrink. <see cref="Visual.OnMeasure"/> returns it, and the panel around the visual divides its room with it.
/// </summary>
/// <remarks>
/// <see cref="Natural"/> is the wish. A panel that has more room gives it to those with <see cref="GrowX"/> or <see cref="GrowY"/>, up to their
/// <see cref="Max"/>. One that has less takes it from those with <see cref="ShrinkX"/> or <see cref="ShrinkY"/>, down to their <see cref="Min"/>.
/// </remarks>
public readonly record struct SizeHints
{
    // Bits in which 0 means no limit, or no line. So the default value has neither, and an answer needs less memory than with Nullable<T>.
    private readonly long _maxWidth;
    private readonly long _maxHeight;
    private readonly long _baseline;
    private readonly double _growX;
    private readonly double _growY;
    private readonly double _shrinkX;
    private readonly double _shrinkY;

    /// <summary>Creates an answer without a text. It neither grows nor shrinks.</summary>
    /// <param name="natural">The size that shows everything.</param>
    /// <exception cref="ArgumentException">The size is <see cref="double.NaN"/>.</exception>
    public SizeHints(SizeF64 natural) => Natural = natural;

    /// <summary>Gets the smallest size that is still useful.</summary>
    /// <exception cref="ArgumentException">The value is <see cref="double.NaN"/>.</exception>
    public SizeF64 Min
    {
        get;
        init => field = Verify(value);
    }

    /// <summary>Gets the size that shows everything, within the constraints.</summary>
    /// <exception cref="ArgumentException">The value is <see cref="double.NaN"/>.</exception>
    public SizeF64 Natural
    {
        get;
        init => field = Verify(value);
    }

    /// <summary>Gets the largest size that makes sense. By default it is infinite.</summary>
    /// <exception cref="ArgumentException">The value is <see cref="double.NaN"/>.</exception>
    public SizeF64 Max
    {
        get => new(Decode(_maxWidth, double.PositiveInfinity), Decode(_maxHeight, double.PositiveInfinity));
        init => (_maxWidth, _maxHeight) = (Encode(Verify(value).Width, double.PositiveInfinity), Encode(value.Height, double.PositiveInfinity));
    }

    /// <summary>Gets the share of the width that is left which this visual takes, compared with the others. With 0 it takes none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public double GrowX
    {
        get => _growX;
        init => _growX = VerifyShare(value);
    }

    /// <summary>Gets the share of the height that is left which this visual takes, compared with the others. With 0 it takes none.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public double GrowY
    {
        get => _growY;
        init => _growY = VerifyShare(value);
    }

    /// <summary>Gets how much of its width this visual gives up when there is not enough, compared with the others. With 0 it keeps its width.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public double ShrinkX
    {
        get => _shrinkX;
        init => _shrinkX = VerifyShare(value);
    }

    /// <summary>Gets how much of its height this visual gives up when there is not enough, compared with the others. With 0 it keeps its height.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or not finite.</exception>
    public double ShrinkY
    {
        get => _shrinkY;
        init => _shrinkY = VerifyShare(value);
    }

    /// <summary>Gets the distance from the upper edge to the line on which the first text stands, or <see langword="null"/> without a text.</summary>
    /// <exception cref="ArgumentException">The value is <see cref="double.NaN"/>.</exception>
    public double? Baseline
    {
        get => _baseline == 0 ? null : Decode(_baseline, double.NaN);
        init => _baseline = value is { } line ? Encode(double.IsNaN(line) ? throw new ArgumentException("A baseline is a number.", nameof(value)) : line, double.NaN) : 0;
    }

    /// <summary>Gets whether the visual can need more width when it gets less height, such as a <see cref="Controls.WrapStack"/> with columns.</summary>
    /// <remarks>
    /// Most visuals do not, and are not told how high they can be when a panel does not know it yet. A <see cref="Controls.Grid"/> finds out for this one
    /// how high its rows will be, and asks it with that. A panel sets it when it gives the height that it has to a visual with it.
    /// </remarks>
    public bool WidthDependsOnHeight { get; init; }

    /// <summary>Gets the size below which a panel does not go: a visual that does not shrink keeps its natural size.</summary>
    internal SizeF64 Smallest => new(ShrinkX > 0 ? Min.Width : Natural.Width, ShrinkY > 0 ? Min.Height : Natural.Height);

    /// <summary>Adds something to each side.</summary>
    /// <param name="insets">What to add.</param>
    /// <returns>The larger size.</returns>
    public SizeHints Inflate(InsetsF64 insets) => this with
    {
        Min = Add(Min, insets),
        Natural = Add(Natural, insets),
        Max = Add(Max, insets),
        Baseline = Baseline + insets.Top,
    };

    /// <summary>Makes the size at least as large as another one. What was there stays in the middle of the height.</summary>
    /// <param name="size">The smallest size. It should be on pixels, see <see cref="Rendering.MeasureContext.RoundUp(SizeF64)"/>.</param>
    /// <returns>The size.</returns>
    public SizeHints AtLeast(SizeF64 size) => this with
    {
        Min = SizeF64.Max(Min, size),
        Natural = SizeF64.Max(Natural, size),
        Max = SizeF64.Max(Max, size),
        Baseline = Baseline + (Math.Max(0, size.Height - Natural.Height) / 2),
    };

    /// <summary>Lays another answer over this one, for visuals in the same place.</summary>
    internal SizeHints Union(in SizeHints other) => new()
    {
        Min = SizeF64.Max(Smallest, other.Smallest),
        Natural = SizeF64.Max(Natural, other.Natural),
        GrowX = Math.Max(GrowX, other.GrowX),
        GrowY = Math.Max(GrowY, other.GrowY),
        ShrinkX = Math.Max(ShrinkX, other.ShrinkX),
        ShrinkY = Math.Max(ShrinkY, other.ShrinkY),
        Baseline = Baseline ?? other.Baseline,
        WidthDependsOnHeight = WidthDependsOnHeight || other.WidthDependsOnHeight,
    };

    private static SizeF64 Add(SizeF64 size, InsetsF64 insets)
        => new(Math.Max(0, size.Width + insets.Size.Width), Math.Max(0, size.Height + insets.Size.Height));

    private static SizeF64 Verify(SizeF64 value)
        => double.IsNaN(value.Width) || double.IsNaN(value.Height) ? throw new ArgumentException($"{value} is not a size.", nameof(value)) : value;

    private static double VerifyShare(double value)
        => value >= 0 && double.IsFinite(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A share is 0 or a positive number.");

    /// <summary>Gets the bits of a value so that 0 stands for the default one. The sum makes 0 of -0, which has other bits.</summary>
    private static long Encode(double value, double other) => BitConverter.DoubleToInt64Bits(value + 0d) ^ BitConverter.DoubleToInt64Bits(other);

    private static double Decode(long bits, double other) => BitConverter.Int64BitsToDouble(bits ^ BitConverter.DoubleToInt64Bits(other));
}
