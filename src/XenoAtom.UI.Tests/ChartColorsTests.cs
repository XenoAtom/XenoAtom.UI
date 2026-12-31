// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>
/// How far the colors of series are apart, also for people who see colors in another way. The matrices are those of Machado, Oliveira and Fernandes (2009) for somebody who has no cones of a kind, and
/// the distance is the one of OKLab times 100: 2 is about the least that anybody sees between two plates that touch.
/// </summary>
[TestClass]
public sealed class ChartColorsTests
{
    private const double FarEnough = 7;

    private static readonly ThemeColor[] s_colors = [ThemeColor.Chart1, ThemeColor.Chart2, ThemeColor.Chart3, ThemeColor.Chart4, ThemeColor.Chart5, ThemeColor.Chart6];

    private static readonly (string Name, double[] Matrix)[] s_eyes =
    [
        ("all cones", [1, 0, 0, 0, 1, 0, 0, 0, 1]),
        ("no cones for red", [.152286, 1.052583, -.204868, .114503, .786281, .099216, -.003882, -.048116, 1.051998]),
        ("no cones for green", [.367322, .860646, -.227968, .280085, .672501, .047413, -.011820, .042940, .968881]),
        ("no cones for blue", [1.255528, -.076749, -.178779, -.078411, .930809, .147602, .004733, .691367, .303900]),
    ];

    /// <summary>Those that follow each other are apart, and all of the first three. Others can look the same: the sign of each series tells them apart.</summary>
    [TestMethod]
    public void SeriesThatFollowEachOther_AreApartForAll()
    {
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne, Theme.Marcato })
        {
            foreach (var (eyes, matrix) in s_eyes)
            {
                for (var i = 0; i < s_colors.Length; i++)
                {
                    for (var j = 0; j < i; j++)
                    {
                        if (i - j == 1 || i < 3)
                        {
                            var distance = GetDistance(See(theme[s_colors[i]], matrix), See(theme[s_colors[j]], matrix));
                            Assert.IsGreaterThanOrEqualTo(FarEnough, distance, $"{j + 1} and {i + 1} in {theme.Name} with {eyes}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>A line and a sign are parts of a picture, which need a contrast of 3 to what is around them.</summary>
    [TestMethod]
    public void EachSeries_StandsOutFromThePlate()
    {
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne, Theme.Marcato })
        {
            foreach (var color in s_colors)
            {
                foreach (var ground in new[] { ThemeColor.Plate, ThemeColor.Float })
                {
                    var (one, other) = (GetLight(theme[color]), GetLight(theme[ground]));
                    Assert.IsGreaterThanOrEqualTo(3, (Math.Max(one, other) + .05) / (Math.Min(one, other) + .05), $"{color} on {ground} in {theme.Name}");
                }
            }
        }
    }

    private static double GetLight(Color color) => GetLight(color.ToLinear());

    private static double GetLight(System.Numerics.Vector4 linear) => (.2126 * linear.X) + (.7152 * linear.Y) + (.0722 * linear.Z);

    private static (double L, double A, double B) See(Color color, double[] matrix)
    {
        var linear = color.ToLinear();
        var (r, g, b) = (Mix(0), Mix(3), Mix(6));
        var (l, m, s) = (Math.Cbrt((.4122214708 * r) + (.5363325363 * g) + (.0514459929 * b)), Math.Cbrt((.2119034982 * r) + (.6806995451 * g) + (.1073969566 * b)), Math.Cbrt((.0883024619 * r) + (.2817188376 * g) + (.6299787005 * b)));
        return ((.2104542553 * l) + (.7936177850 * m) - (.0040720468 * s), (1.9779984951 * l) - (2.4285922050 * m) + (.4505937099 * s), (.0259040371 * l) + (.7827717662 * m) - (.8086757660 * s));

        double Mix(int row) => Math.Clamp((matrix[row] * linear.X) + (matrix[row + 1] * linear.Y) + (matrix[row + 2] * linear.Z), 0, 1);
    }

    private static double GetDistance((double L, double A, double B) one, (double L, double A, double B) other)
        => 100 * Math.Sqrt(Math.Pow(one.L - other.L, 2) + Math.Pow(one.A - other.A, 2) + Math.Pow(one.B - other.B, 2));
}
