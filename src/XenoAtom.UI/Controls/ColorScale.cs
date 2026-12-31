// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Several colors for the values of a <see cref="Meter"/>, a <see cref="Gauge"/> or a <see cref="Dial"/>.</summary>
/// <remarks>
/// <code>
/// new Gauge { Name = "Air", Maximum = 300, Colors = ColorScale.Zones((0, ThemeColor.Ok), (100, ThemeColor.Caution), (200, ThemeColor.Fault)) };
/// new Dial(drive) { Name = "Drive", Colors = ColorScale.Blend((0, ThemeColor.Chart1), (.6, ThemeColor.Chart5), (1, ThemeColor.Chart2)) };
/// </code>
/// It never changes, so several controls can share one. A color alone says nothing to somebody who does not see it: write what a zone means, or use
/// <see cref="LevelControl.CautionFrom"/> and <see cref="LevelControl.FaultFrom"/>, which have their places in each skin.
/// </remarks>
public sealed class ColorScale
{
    private readonly (double From, ThemeColor Color)[] _stops;

    private ColorScale(ReadOnlySpan<(double From, ThemeColor Color)> stops, bool isBlend)
    {
        if (stops.IsEmpty)
        {
            throw new ArgumentException("There is no color.", nameof(stops));
        }

        for (var i = 0; i < stops.Length; i++)
        {
            if (!double.IsFinite(stops[i].From) || (i > 0 && !(stops[i].From > stops[i - 1].From)))
            {
                throw new ArgumentException($"The value {i} is not finite, or not more than the one before it.", nameof(stops));
            }
        }

        (_stops, IsBlend) = (stops.ToArray(), isBlend);
    }

    /// <summary>Gets the values and their colors, from the smallest value on.</summary>
    public ReadOnlySpan<(double From, ThemeColor Color)> Stops => _stops;

    /// <summary>Gets whether a color goes over into the next one.</summary>
    public bool IsBlend { get; }

    /// <summary>Creates colors that begin at a value and stay the same up to the next one. Below the first value is its color too.</summary>
    /// <param name="stops">The values from which on a color is seen, each more than the one before it.</param>
    /// <returns>The colors.</returns>
    /// <exception cref="ArgumentException">There is no color, or a value is not finite or not more than the one before it.</exception>
    public static ColorScale Zones(params ReadOnlySpan<(double From, ThemeColor Color)> stops) => new(stops, isBlend: false);

    /// <summary>Creates colors that go over into each other. Before the first value and after the last one the color stays.</summary>
    /// <param name="stops">The values at which a color is seen as it is, each more than the one before it.</param>
    /// <returns>The colors.</returns>
    /// <exception cref="ArgumentException">There is no color, or a value is not finite or not more than the one before it.</exception>
    public static ColorScale Blend(params ReadOnlySpan<(double From, ThemeColor Color)> stops) => new(stops, isBlend: true);
}
