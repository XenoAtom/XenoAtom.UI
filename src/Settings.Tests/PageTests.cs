// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Shell;
using Settings.Words;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Tests;

namespace Settings.Tests;

/// <summary>Each page in both languages, with usual and large texts, in both skins, dark and light. A person looks at the pictures.</summary>
[TestClass]
public sealed class PageTests
{
    [TestMethod]
    [DataRow("look")]
    [DataRow("gallery")]
    [DataRow("practice.machine")]
    [DataRow("practice.network")]
    [DataRow("practice.display")]
    [DataRow("practice.backup")]
    public void Page_LooksRight(string page)
    {
        // One run gives the pictures of all looks, also when the first one differs.
        var failures = new List<string>();
        foreach (var (name, look, size) in GetLooks())
        {
            using var bench = new ViewBench(page, size, look);
            try
            {
                bench.App.Verify($"{page}.{name}");
            }
            catch (Exception e)
            {
                failures.Add(e.Message);
            }
        }

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    private static IEnumerable<(string Name, SettingsLook Look, SizeF64 Size)> GetLooks()
    {
        var (usual, large) = (new SizeF64(900, 640), new SizeF64(1100, 900));
        yield return ("English.Dark", new SettingsLook { Theme = "Nocturne" }, usual);
        yield return ("Hebrew.Light", new SettingsLook { Theme = "Aubade", Words = new HebrewWords() }, usual);
        yield return ("English.Light.Draft.Large", new SettingsLook { Theme = "Aubade", Skin = new DraftSkin(), TextScale = 2 }, large);
        yield return ("Hebrew.Dark.Draft.Large", new SettingsLook { Theme = "Nocturne", Skin = new DraftSkin(), TextScale = 2, Words = new HebrewWords() }, large);
        yield return ("English.HighContrast.Narrow", new SettingsLook { Theme = "Marcato" }, new SizeF64(400, 640));
    }
}
