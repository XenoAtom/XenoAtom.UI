// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Tests;

/// <summary>Each text can be read on each ground where the design system puts it, in each theme and with each accent.</summary>
[TestClass]
public sealed partial class ContrastTests
{
    private static readonly Pair[] s_pairs = ReadPairs();

    // Text can lie on a row with the pointer over it, whose color is translucent.
    private static readonly ThemeColor[] s_groundsOfRows = [ThemeColor.Plate, ThemeColor.PlateLow, ThemeColor.Float];

    [TestMethod]
    public void Themes_HaveTheContrastOfTheDesignSystem()
    {
        Assert.HasCount(56, s_pairs);
        Theme[] themes = [Theme.Aubade, Theme.Nocturne, Theme.Marcato];
        foreach (var pair in s_pairs)
        {
            for (var i = 0; i < themes.Length; i++)
            {
                var contrast = GetContrast(Round(themes[i][pair.Ink]), Round(themes[i][pair.Ground]));
                Assert.AreEqual(pair.Ratios[i], contrast, .05 + (pair.Ratios[i] * .02), $"{pair.Name} in {themes[i].Name}");
                if (pair.IsText)
                {
                    Assert.IsGreaterThanOrEqualTo(i == 2 ? 7 : 4.5, contrast, $"{pair.Name} in {themes[i].Name}");
                }
            }
        }
    }

    [TestMethod]
    public void TextOnARowBelowThePointer_CanBeRead()
    {
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne, Theme.Marcato })
        {
            foreach (var ink in new[] { ThemeColor.Ink, ThemeColor.InkSoft, ThemeColor.InkFaint, ThemeColor.AccentInk, ThemeColor.SignalInk, ThemeColor.OkInk, ThemeColor.CautionInk, ThemeColor.FaultInk, ThemeColor.CodeType, ThemeColor.CodeName })
            {
                foreach (var ground in s_groundsOfRows)
                {
                    if (ink == ThemeColor.CautionInk && ground == ThemeColor.PlateLow)
                    {
                        // The guide has no warning on the quiet plate. In Aubade it has 4.49 there.
                        continue;
                    }

                    Assert.IsGreaterThanOrEqualTo(theme == Theme.Marcato ? 7 : 4.5, GetContrast(theme[ink], Over(theme[ThemeColor.Hover], theme[ground])), $"{ink} on {ground} in {theme.Name}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EachAccentAndSignal_KeepsTheContrast(bool isDark)
    {
        var theme = isDark ? Theme.Nocturne : Theme.Aubade;
        for (var hue = 0; hue < 360; hue += 10)
        {
            foreach (var chroma in new[] { .02, .1, .4 })
            {
                foreach (var lightness in new[] { .05, .6, .98 })
                {
                    var color = Color.FromOklch(lightness, chroma, hue, lightness);
                    AssertIsReadable(theme.WithAccent(color), $"accent {hue} {chroma} {lightness}");
                    AssertIsReadable(Theme.FromSeed(color, Color.FromOklch(lightness, chroma, hue + 180), isDark), $"seed {hue} {chroma} {lightness}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ExtremeAccents_KeepTheContrast(bool isDark)
    {
        var theme = isDark ? Theme.Nocturne : Theme.Aubade;
        Color[] colors = [Colors.Black, Colors.White, Colors.Transparent, Colors.Yellow, Colors.Blue, Colors.Lime, Colors.Lime.WithAlpha(.01), Color.FromLinear(40, -3, 0), Color.FromRec2020(0, 1, 0), Color.FromLinear(1e6, 1e6, 0)];
        foreach (var color in colors)
        {
            AssertIsReadable(theme.WithAccent(color), $"accent {color}");
            AssertIsReadable(Theme.FromSeed(color, color, isDark), $"seed {color}");
            Assert.AreEqual(1, theme.WithAccent(color)[ThemeColor.Accent].A, "What is behind it would change its contrast.");
        }

        foreach (var value in new[] { double.NaN, double.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentException>(() => theme.WithAccent(Color.FromLinear(value, 0, 0)));
            Assert.ThrowsExactly<ArgumentException>(() => theme.WithAccent(Colors.Red.WithAlpha(value)));
            Assert.ThrowsExactly<ArgumentException>(() => Theme.Marcato.WithAccent(Color.FromLinear(0, value, 0)));
            Assert.ThrowsExactly<ArgumentException>(() => Theme.FromSeed(Colors.Red, Color.FromLinear(value, 0, 0), isDark));
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Accent_StaysApartFromTheSignal(bool isDark)
    {
        var theme = isDark ? Theme.Nocturne : Theme.Aubade;
        for (var hue = 0; hue < 360; hue += 5)
        {
            var other = theme.WithAccent(Color.FromOklch(.6, .15, hue));
            Assert.IsGreaterThan(35, GetDistance(other[ThemeColor.Accent], other[ThemeColor.Signal]), $"{hue}");
        }

        // Ember is orange. It comes back with the next accent.
        var orange = theme.WithAccent(Colors.Orange);
        Assert.IsLessThan(10, GetDistance(orange[ThemeColor.Signal], theme[ThemeColor.Accent]));
        Assert.AreEqual(theme[ThemeColor.Signal], orange.WithAccent(Colors.Green)[ThemeColor.Signal]);

        // A signal that the app has chosen stays while it can.
        var own = Theme.FromSeed(Colors.Red, Colors.Blue, isDark);
        Assert.AreEqual(own[ThemeColor.Signal], own.WithAccent(Colors.Green)[ThemeColor.Signal]);
        Assert.IsLessThan(10, GetDistance(own.WithAccent(Colors.Blue)[ThemeColor.Signal], theme[ThemeColor.Signal]));

        static double GetDistance(Color one, Color two) => Math.Abs(Math.IEEERemainder(one.ToOklch().HueDegrees - two.ToOklch().HueDegrees, 360));
    }

    /// <summary>In code, a name does not look like a word of the language, also with a violet or a teal accent.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void NamesInCode_StayApartFromTheAccent(bool isDark)
    {
        for (var hue = 0; hue < 360; hue += 5)
        {
            var theme = (isDark ? Theme.Nocturne : Theme.Aubade).WithAccent(Color.FromOklch(.6, .15, hue));
            var (accent, type, name) = (GetHue(ThemeColor.AccentInk), GetHue(ThemeColor.CodeType), GetHue(ThemeColor.CodeName));
            Assert.IsGreaterThan(20, Math.Min(GetDistance(accent, type), Math.Min(GetDistance(accent, name), GetDistance(type, name))), $"{hue}: {accent} {type} {name}");

            double GetHue(ThemeColor color) => theme[color].ToOklch().HueDegrees;
        }

        static double GetDistance(double one, double two) => Math.Abs(Math.IEEERemainder(one - two, 360));
    }

    private static void AssertIsReadable(Theme theme, string name)
    {
        var usual = theme.Mode == ThemeMode.Dark ? Theme.Nocturne : Theme.Aubade;
        foreach (var pair in s_pairs)
        {
            // Some shapes have less in the design system too, such as a cap, which has a shadow.
            var least = pair.IsText ? 4.5 : Math.Min(3, GetContrast(Round(usual[pair.Ink]), Round(usual[pair.Ground])));
            Assert.IsGreaterThanOrEqualTo(least, GetContrast(Round(theme[pair.Ink]), Round(theme[pair.Ground])), $"{pair.Name} in {theme.Mode} with {name}");
        }

        foreach (var ground in s_groundsOfRows)
        {
            foreach (var ink in new[] { ThemeColor.AccentInk, ThemeColor.SignalInk, ThemeColor.CodeType, ThemeColor.CodeName })
            {
                Assert.IsGreaterThanOrEqualTo(4.5, GetContrast(theme[ink], Over(theme[ThemeColor.Hover], theme[ground])), $"{ink} on a row on {ground} in {theme.Mode} with {name}");
            }
        }
    }

    // As a display shows it.
    private static Color Round(Color color) => (ColorRgba8)color;

    /// <summary>Lays a translucent color on an opaque one, as a frame does: in linear light.</summary>
    internal static Color Over(Color color, Color ground)
    {
        var (top, below) = (color.ToLinear(), ground.ToLinear());
        return Color.FromLinear(Mix(top.X, below.X), Mix(top.Y, below.Y), Mix(top.Z, below.Z));

        double Mix(double one, double other) => (one * color.A) + (other * (1 - color.A));
    }

    private static double GetContrast(Color first, Color second)
    {
        var (a, b) = (GetLuminance(first), GetLuminance(second));
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

    private static double GetLuminance(Color color)
    {
        var linear = color.ToLinear();
        return (.2126 * linear.X) + (.7152 * linear.Y) + (.0722 * linear.Z);
    }

    /// <summary>Reads the tables with the pairs and their numbers in the guide about color.</summary>
    private static Pair[] ReadPairs()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tokens", "color.md"));
        var shapes = text.IndexOf("## Contrast of shapes", StringComparison.Ordinal);
        return [.. RowRule().Matches(text).Select(match => new Pair(match.Groups["ink"].Value, match.Groups["ground"].Value, match.Index < shapes, [.. match.Groups["ratio"].Captures.Select(static ratio => double.Parse(ratio.Value, CultureInfo.InvariantCulture))]))];
    }

    [GeneratedRegex("""^\| `(?<ink>[a-z0-9-]+)` on `(?<ground>[a-z-]+)` \|( (?<ratio>[0-9.]+) : 1, Lc [0-9]+ \|){3}""", RegexOptions.Multiline)]
    private static partial Regex RowRule();

    private sealed record Pair(string InkName, string GroundName, bool IsText, double[] Ratios)
    {
        public string Name => $"{InkName} on {GroundName}";

        public ThemeColor Ink { get; } = Find(InkName);

        public ThemeColor Ground { get; } = Find(GroundName);

        private static ThemeColor Find(string name)
            => (ThemeColor)typeof(ThemeColor).GetProperty(string.Concat(name.Split('-').Select(static word => $"{char.ToUpperInvariant(word[0])}{word[1..]}")))!.GetValue(null)!;
    }
}
