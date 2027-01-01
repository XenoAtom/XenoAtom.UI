// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Views;
using XenoAtom.UI;

namespace Files.Tests;

[TestClass]
public sealed class ContrastTests
{
    /// <summary>The ending of a name stands in small letters on the color of the type, and the sign of the type on the sheet.</summary>
    [TestMethod]
    public void ThePageOfEachType_CanBeRead_InEachTheme()
    {
        foreach (var theme in (Theme[])[Theme.Aubade, Theme.Nocturne, Theme.Marcato, Theme.Nocturne.WithAccent(Colors.SeaGreen), Theme.Aubade.WithAccent(Colors.HotPink)])
        {
            foreach (var type in Enum.GetValues<FileType>())
            {
                var color = theme[FileHues.Get(type)];
                Assert.IsGreaterThanOrEqualTo(4.5, GetContrast(FileArt.GetInk(color), color), $"The ending of {type} with {theme.Name}");
                Assert.IsGreaterThanOrEqualTo(3, GetContrast(color, theme[ThemeColor.Key]), $"The sign of {type} with {theme.Name}");
            }
        }
    }

    private static double GetContrast(Color a, Color b)
    {
        var (first, second) = (GetLuminance(a), GetLuminance(b));
        return (Math.Max(first, second) + .05) / (Math.Min(first, second) + .05);
    }

    private static double GetLuminance(Color color)
    {
        var linear = color.ToLinear();
        return (linear.X * .2126) + (linear.Y * .7152) + (linear.Z * .0722);
    }
}
