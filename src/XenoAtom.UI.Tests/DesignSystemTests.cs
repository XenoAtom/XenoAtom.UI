// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Tests;

/// <summary>The themes have the colors of the design system in <c>artifacts/timbre</c>.</summary>
[TestClass]
public sealed partial class DesignSystemTests
{
    private const string Dark = "dark.tokens.json";
    private const string Light = "base.tokens.json";
    private const string HighContrast = "high-contrast.tokens.json";

    private static readonly (TextKind Kind, string Token)[] s_texts =
    [
        (TextKind.Display, "display"), (TextKind.Headline, "headline"), (TextKind.Title, "title"), (TextKind.Heading, "heading"), (TextKind.Subheading, "subheading"),
        (TextKind.BodyLarge, "body-lg"), (TextKind.Body, "body"), (TextKind.BodySmall, "body-sm"), (TextKind.Label, "label"), (TextKind.Caption, "caption"),
        (TextKind.Overline, "overline"), (TextKind.Code, "code"), (TextKind.Numeric, "numeric"), (TextKind.Readout, "readout"),
    ];

    [TestMethod]
    [DataRow(Light)]
    [DataRow(Dark)]
    [DataRow(HighContrast)]
    public void Colors_AreThoseOfTheDesignSystem(string file)
    {
        var theme = GetTheme(file);
        using var tokens = Read(file);
        var colors = tokens.RootElement.GetProperty("color");
        var names = new HashSet<string>();
        foreach (var role in Enum.GetValues<ColorRole>().Where(static role => role >= ColorRole.Chassis))
        {
            var token = NewWord().Replace($"{role}", static match => $"-{match.Value}").TrimStart('-').ToLowerInvariant();
            names.Add(token);
            AssertSame(Parse(colors.GetProperty(token).GetProperty("$value").GetString()!), theme[(ThemeColor)typeof(ThemeColor).GetProperty($"{role}")!.GetValue(null)!], token);
        }

        // Another name for a color needs no role.
        var missing = colors.EnumerateObject().Where(color => !names.Contains(color.Name) && !color.Value.GetProperty("$value").GetString()!.StartsWith('{')).Select(static color => color.Name);
        Assert.AreEqual("", string.Join(", ", missing));
    }

    [TestMethod]
    [DataRow(Light)]
    [DataRow(Dark)]
    [DataRow(HighContrast)]
    public void Edges_AreThoseOfTheDesignSystem(string file)
    {
        var theme = GetTheme(file);
        using var tokens = Read(file);
        var shadows = tokens.RootElement.GetProperty("shadow");
        foreach (var relief in Enum.GetValues<Relief>().Where(static relief => relief != Relief.None))
        {
            var token = relief == Relief.MainKey ? "key-accent" : NewWord().Replace($"{relief}", static match => $"-{match.Value}").TrimStart('-').ToLowerInvariant();
            Span<Shadow> layers = new Shadow[Theme.MaxReliefLayers];
            var actual = layers[..theme.GetRelief(relief, layers)].ToArray().ToList();
            if (relief == Relief.Float)
            {
                // The part that lies on what is behind.
                actual.Add(theme.FloatShadow);
            }

            actual.RemoveAll(static layer => layer.Color.A == 0);
            foreach (var expected in shadows.GetProperty(token).GetProperty("$value").EnumerateArray())
            {
                var color = Parse(expected.GetProperty("color").GetString()!);
                if (color.A == 0)
                {
                    continue;
                }

                var (x, y, blur, spread) = (Units("offsetX"), Units("offsetY"), Units("blur"), Units("spread"));
                var isInner = expected.TryGetProperty("inset", out var inset) && inset.GetBoolean();
                var index = actual.FindIndex(layer => layer.Offset == new SizeF64(x, y) && layer.Blur == blur && layer.Spread == spread && layer.IsInner == isInner);
                Assert.IsGreaterThanOrEqualTo(0, index, $"{token} has no layer {expected}.");
                AssertSame(color, actual[index].Color, $"{token} {expected}");
                actual.RemoveAt(index);

                double Units(string name) => ParseUnits(expected.GetProperty(name).GetString()!);
            }

            Assert.IsEmpty(actual, token);
        }
    }

    [TestMethod]
    public void Texts_AreThoseOfTheDesignSystem()
    {
        using var tokens = Read(Light);
        var typography = tokens.RootElement.GetProperty("typography");
        foreach (var (kind, token) in s_texts)
        {
            var expected = typography.GetProperty(token).GetProperty("$value");
            var actual = Theme.Aubade.Sizes.GetText(kind);
            var size = ParseUnits(expected.GetProperty("fontSize").GetString()!);
            Assert.AreEqual(size, actual.Size, token);
            Assert.AreEqual(expected.GetProperty("fontWeight").GetInt32(), actual.Weight, token);
            Assert.AreEqual(expected.GetProperty("lineHeight").GetDouble() * size, actual.LineHeight, .01, token);
            Assert.AreEqual(double.Parse(expected.GetProperty("letterSpacing").GetString()![..^2], CultureInfo.InvariantCulture) * size, actual.LetterSpacing, .001, token);
            Assert.AreEqual(expected.GetProperty("fontFamily").GetString()!.Contains("Mono", StringComparison.Ordinal), actual.IsMono, token);
        }

        Assert.AreEqual(typography.EnumerateObject().Count(static token => token.Value.ValueKind == JsonValueKind.Object && token.Value.TryGetProperty("$value", out _)), s_texts.Length);
    }

    [TestMethod]
    public void Sizes_AreThoseOfTheDesignSystem()
    {
        using var tokens = Read(Light);
        var root = tokens.RootElement;
        foreach (var (density, suffix) in new[] { (Density.Compact, "-compact"), (Density.Regular, ""), (Density.Touch, "-touch") })
        {
            var sizes = (Theme.Aubade with { Density = density }).Sizes;
            Assert.AreEqual(Get("size", $"control{suffix}"), sizes.Control);
            Assert.AreEqual(Get("size", $"row{suffix}"), sizes.Row);
            Assert.AreEqual(Get("size", "seam"), sizes.Seam);
            Assert.AreEqual(Get("size", "lamp"), sizes.Lamp);
            Assert.AreEqual(Get("space", "md"), sizes.ControlPadding);
            Assert.AreEqual(Get("radius", "cap"), sizes.CapRadius);
            Assert.AreEqual(Get("radius", "choice"), sizes.ChoiceRadius);
            Assert.AreEqual(Get("radius", "control"), sizes.ControlRadius);
            Assert.AreEqual(Get("radius", "plate"), sizes.PlateRadius);
            Assert.AreEqual(Get("radius", "window"), sizes.WindowRadius);
        }

        var regular = Theme.Aubade.Sizes;
        Assert.AreEqual(Get("size", "menu-row"), regular.MenuRow);
        Assert.AreEqual(Get("size", "icon"), regular.Icon);
        Assert.AreEqual(Get("size", "icon-small"), regular.SmallIcon);

        double Get(string group, string name) => ParseUnits(root.GetProperty(group).GetProperty(name).GetProperty("$value").GetString()!);
    }

    [TestMethod]
    public void Durations_AreThoseOfTheDesignSystem()
    {
        using var tokens = Read(Light);
        var durations = tokens.RootElement.GetProperty("duration");
        foreach (var (motion, token) in new[] { (Motion.Grace, "grace"), (Motion.Sixteenth, "sixteenth"), (Motion.Eighth, "eighth"), (Motion.Quarter, "quarter") })
        {
            // Timbre writes whole milliseconds.
            Assert.AreEqual(ParseUnits(durations.GetProperty(token).GetProperty("$value").GetString()!), motion.GetDuration(120).TotalMilliseconds, 1, token);
        }
    }

    private static Theme GetTheme(string file) => file switch { Dark => Theme.Nocturne, Light => Theme.Aubade, _ => Theme.Marcato };

    private static JsonDocument Read(string file) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tokens", file)));

    // Such as 1.5px and 62ms.
    private static double ParseUnits(string text) => double.Parse(text[..^2], CultureInfo.InvariantCulture);

    private static Color Parse(string hex)
    {
        var bytes = Convert.FromHexString(hex[1..]);
        return Color.FromSrgb(bytes[0], bytes[1], bytes[2]).WithAlpha(bytes.Length > 3 ? bytes[3] / 255f : 1);
    }

    private static void AssertSame(Color expected, Color actual, string name)
    {
        // A color that sRGB does not have is fitted in more than one way, but nobody sees a difference below 0.02 (CSS Color 4).
        var (first, second) = (expected.ToOklab(), actual.ToOklab());
        var difference = Math.Sqrt(Math.Pow(first.Lightness - second.Lightness, 2) + Math.Pow(first.A - second.A, 2) + Math.Pow(first.B - second.B, 2));
        Assert.AreEqual(expected.A, actual.A, .005, name);
        if (expected.A > 0)
        {
            Assert.IsLessThan(.02, difference, name);
        }
    }

    [GeneratedRegex("[A-Z]|[0-9]+")]
    private static partial Regex NewWord();
}
