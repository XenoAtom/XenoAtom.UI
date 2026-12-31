// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Marks at values that an app chooses, such as 100, 1,000 and 10,000 Hz on a logarithmic scale, or the names around a switch that turns.</summary>
/// <remarks>
/// <code>
/// new Dial(cutoff) { Name = "Cutoff", Minimum = 20, Maximum = 20_000, Scale = ValueScale.Logarithmic, Marks = ValueMarks.At(20, 200, 2_000, 20_000) };
/// new Dial(wave) { Name = "Wave", Maximum = 2, Step = 1, Marks = ValueMarks.Named((0, "Sine"), (1, "Saw"), (2, "Square")) };
/// </code>
/// It never changes, so several controls can share one. For marks with the same distance there is <see cref="RangeControl.MarkDistance"/>.
/// </remarks>
public sealed class ValueMarks
{
    private readonly (double Value, string? Name)[] _all;

    private ValueMarks((double Value, string? Name)[] all, string parameter)
    {
        for (var i = 0; i < all.Length; i++)
        {
            if (!double.IsFinite(all[i].Value) || (i > 0 && !(all[i].Value > all[i - 1].Value)))
            {
                throw new ArgumentException($"The value {i} is not finite, or not more than the one before it.", parameter);
            }
        }

        _all = all;
    }

    /// <summary>Gets the marks, the smallest value first. One without a name has <see langword="null"/>.</summary>
    public ReadOnlySpan<(double Value, string? Name)> All => _all;

    /// <summary>Creates marks without a name. A <see cref="Gauge"/> writes the number beside each one.</summary>
    /// <param name="values">The values, the smallest one first. One outside of the range of a control has no mark there.</param>
    /// <returns>The marks.</returns>
    /// <exception cref="ArgumentException">A value is not finite, or not more than the one before it.</exception>
    public static ValueMarks At(params ReadOnlySpan<double> values)
    {
        var all = new (double, string?)[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            all[i] = (values[i], null);
        }

        return new ValueMarks(all, nameof(values));
    }

    /// <summary>Creates marks with names. A <see cref="Dial"/> and a <see cref="Gauge"/> write them, and a screen reader says the one of the value.</summary>
    /// <param name="marks">Each value with its name, the smallest one first. One outside of the range of a control has no mark there.</param>
    /// <returns>The marks.</returns>
    /// <exception cref="ArgumentException">A value is not finite, or not more than the one before it.</exception>
    public static ValueMarks Named(params ReadOnlySpan<(double Value, string Name)> marks)
    {
        var all = new (double, string?)[marks.Length];
        for (var i = 0; i < marks.Length; i++)
        {
            all[i] = marks[i];
        }

        return new ValueMarks(all, nameof(marks));
    }

    /// <summary>Gets the name of a value, or <see langword="null"/>.</summary>
    internal string? GetName(double value)
    {
        foreach (var (at, name) in _all)
        {
            if (at == value)
            {
                return name;
            }
        }

        return null;
    }
}
