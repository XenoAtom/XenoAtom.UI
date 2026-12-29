// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Tests;

/// <summary>The themes have the colors of the design system in <c>artifacts/timbre</c>.</summary>
[TestClass]
public sealed partial class DesignSystemTests
{
    [TestMethod]
    [DataRow("Aubade", "base.tokens.json")]
    [DataRow("Nocturne", "dark.tokens.json")]
    [DataRow("Marcato", "high-contrast.tokens.json")]
    public void Colors_AreThoseOfTheDesignSystem(string name, string file)
    {
        var theme = new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name);
        using var tokens = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tokens", file)));
        var colors = tokens.RootElement.GetProperty("color");
        foreach (var role in Enum.GetValues<ColorRole>().Where(static role => role >= ColorRole.Chassis))
        {
            var token = UpperCase().Replace($"{role}", static match => $"-{match.Value}").TrimStart('-').ToLowerInvariant();
            var rgb = Convert.FromHexString(colors.GetProperty(token).GetProperty("$value").GetString()![1..]);
            var expected = Color.FromSrgb(rgb[0], rgb[1], rgb[2]).ToOklab();
            var actual = theme[(ThemeColor)typeof(ThemeColor).GetProperty($"{role}")!.GetValue(null)!].ToOklab();

            // A color that sRGB does not have is fitted in more than one way, but nobody sees a difference below 0.02 (CSS Color 4).
            var difference = Math.Sqrt(Math.Pow(expected.Lightness - actual.Lightness, 2) + Math.Pow(expected.A - actual.A, 2) + Math.Pow(expected.B - actual.B, 2));
            Assert.IsLessThan(.02, difference, token);
        }
    }

    [GeneratedRegex("[A-Z]")]
    private static partial Regex UpperCase();
}
