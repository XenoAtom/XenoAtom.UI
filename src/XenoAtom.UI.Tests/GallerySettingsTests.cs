// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using Gallery.Shell;

namespace XenoAtom.UI.Tests;

/// <summary>The gallery begins with the look that somebody has chosen in the sample Settings.</summary>
[TestClass]
public sealed class GallerySettingsTests
{
    [TestMethod]
    public void EachValueOfTheSettings_IsKnown()
    {
        using var stream = typeof(GallerySettingsTests).Assembly.GetManifestResourceStream("Settings.gallery.json")!;
        using var schema = JsonDocument.Parse(stream);
        foreach (var setting in schema.RootElement.GetProperty("properties").EnumerateObject())
        {
            JsonElement[] values = setting.Value.TryGetProperty("enum", out var names) ? [.. names.EnumerateArray()]
                : setting.Value.TryGetProperty("minimum", out var minimum) ? [minimum, setting.Value.GetProperty("maximum")]
                : [JsonDocument.Parse("true").RootElement, JsonDocument.Parse("false").RootElement];
            var isDefaultSeen = false;
            foreach (var value in values)
            {
                var options = GallerySettings.Combine($$"""{ "{{setting.Name}}": {{value.GetRawText()}} }""", []);
                var isDefault = options == new GalleryOptions();
                Assert.AreEqual(value.GetRawText() == setting.Value.GetProperty("default").GetRawText(), isDefault, $"{setting.Name} {value}");
                isDefaultSeen |= isDefault;
            }

            Assert.AreNotEqual(setting.Value.TryGetProperty("minimum", out _), isDefaultSeen);
        }
    }

    [TestMethod]
    public void CommandLine_WinsOverTheFile()
    {
        var options = GallerySettings.Combine("""{ "theme": "Aubade", "textSize": 120, }""", ["--theme", "Marcato", "Button"]);
        Assert.AreEqual(new GalleryOptions { Theme = ThemeChoice.Marcato, TextSize = 120, Page = "Button" }, options);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("[1]")]
    [DataRow("""{ "theme": "\uD800" }""")]
    [DataRow("""{ "theme": "Pink", "textSize": 12, "accent": null, "isRightToLeft": "true" }""")]
    public void WhatIsWrong_DoesNotCount(string json) => Assert.AreEqual(new GalleryOptions(), GallerySettings.Combine(json, []));
}
