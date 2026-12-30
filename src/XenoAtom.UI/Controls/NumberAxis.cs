// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>An axis with numbers. Its labels are round ones, in the culture of the app.</summary>
/// <remarks>
/// <code>
/// new LineChart { ValueAxis = { Unit = "MiB", Minimum = 0 }, … }
/// </code>
/// The end that is not set comes from the values that are seen, and is a label.
/// </remarks>
public sealed partial class NumberAxis : ChartAxis
{
    // The digits of a double that a person can trust.
    private const int MaxDigits = 15;

    /// <summary>Gets or sets where the axis begins. By default <see cref="double.NaN"/>: the chart decides.</summary>
    [Bindable]
    public partial double Minimum { get; set; } = double.NaN;

    /// <summary>Gets or sets where the axis ends. By default <see cref="double.NaN"/>: the chart decides.</summary>
    [Bindable]
    public partial double Maximum { get; set; } = double.NaN;

    /// <summary>Gets or sets the unit, such as "MiB". It stands once at the axis, and beside each value that somebody looks at.</summary>
    [Bindable]
    public partial string? Unit { get; set; }

    /// <summary>
    /// Gets or sets how numbers are written, as a format of .NET such as "0.0" or "P0". By default <see langword="null"/>: labels have the decimals of their step, and a value has at most
    /// one or two more.
    /// </summary>
    [Bindable]
    [StringSyntax(StringSyntaxAttribute.NumericFormat)]
    public partial string? Format { get; set; }

    /// <inheritdoc/>
    internal override ValueRange Ends => new(Minimum, Maximum);

    /// <summary>Gets a step: 1, 2, 2.5 or 5 times a power of ten.</summary>
    internal static double GetSize(int step)
    {
        var (power, part) = (step >> 2, step & 3);
        double factor = part switch { 0 => 1, 1 => 2, 2 => 2.5, _ => 5 };

        // 10^-3 is not exact, and 1 / 10^3 is the nearest double of 0.001.
        return power >= 0 ? factor * Math.Pow(10, power) : factor / Math.Pow(10, -power);
    }

    /// <summary>Gets a multiple of a step without the small error of a product: 3 times 0.1 is 0.3.</summary>
    internal static double GetMultiple(double index, int step)
    {
        var value = index * GetSize(step);
        return GetDigits(step) is var digits and <= MaxDigits && Math.Abs(value) < 1e15 ? Math.Round(value, digits) : value;
    }

    /// <inheritdoc/>
    internal override int FindStep(double range, double count)
    {
        var size = range / Math.Max(1, count);
        if (!(size > 0) || !double.IsFinite(size))
        {
            return size > 0 ? 4 * 307 : 4 * -300;
        }

        // From one that is too small.
        var step = 4 * Math.Clamp((int)Math.Floor(Math.Log10(size)) - 1, -300, 306);
        while (GetSize(step) < size * (1 - 1e-9))
        {
            step++;
        }

        return step;
    }

    /// <inheritdoc/>
    internal override int GetMarks(double from, double to, int step, TimeZoneInfo zone, Span<double> marks)
    {
        // What is nearly at the end is at the end.
        var size = GetSize(step);
        var (first, last) = (Math.Ceiling((from / size) - 1e-6), Math.Floor((to / size) + 1e-6));
        var count = 0;
        while (count < marks.Length && first + count <= last)
        {
            marks[count] = GetMultiple(first + count, step);
            count++;
        }

        return count;
    }

    /// <inheritdoc/>
    internal override int WriteMark(double value, int step, TimeZoneInfo zone, Span<char> text) => Write(value, Format, GetDigits(step), isFixed: true, text);

    /// <inheritdoc/>
    internal override int WriteValue(double value, double resolution, TimeZoneInfo zone, Span<char> text)
        => Write(value, Format, resolution > 0 && double.IsFinite(resolution) ? Math.Max(0, (int)Math.Ceiling(-Math.Log10(resolution))) : 2, isFixed: false, text);

    /// <summary>Makes a range larger until its ends are labels, so there is no empty band above the last one. An end that the app has set stays.</summary>
    internal (double From, double To) Extend((double From, double To) range, int step)
    {
        var (from, to, size) = (range.From, range.To, GetSize(step));
        from = double.IsFinite(Minimum) ? from : GetMultiple(Math.Floor((from / size) + 1e-9), step);
        to = double.IsFinite(Maximum) ? to : GetMultiple(Math.Ceiling((to / size) - 1e-9), step);
        return to > from && double.IsFinite(to - from) ? (from, to) : (0, 1);
    }

    /// <summary>Gets how many decimals a step has.</summary>
    private static int GetDigits(int step) => Math.Max(0, ((step & 3) == 2 ? 1 : 0) - (step >> 2));

    private static int Write(double value, string? format, int digits, bool isFixed, Span<char> text)
    {
        // Nobody wants to read -0.
        value += 0d;
        var isUsual = Math.Abs(value) < 1e15 && digits <= 9;
        ReadOnlySpan<char> fixedFormat = "N0N1N2N3N4N5N6N7N8N9";
        const string shortFormat = "#,##0.#########";
        var chosen = format is not null ? format : !isUsual ? "G6" : isFixed ? fixedFormat.Slice(2 * digits, 2) : shortFormat.AsSpan(0, digits == 0 ? 5 : 6 + digits);
        return value.TryFormat(text, out var length, chosen, CultureInfo.CurrentCulture) ? length : 0;
    }
}
