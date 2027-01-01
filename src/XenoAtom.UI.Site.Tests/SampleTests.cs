// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Shots;
using XenoAtom.Drawing;

namespace XenoAtom.UI.Site.Tests;

/// <summary>Each sample has a page, a package and an icon, and what comes from the list of the samples is up to date.</summary>
[TestClass]
public class SampleTests
{
    private static readonly string s_site = ShotFolder.Find();

    [TestMethod]
    public void EachSample_HasAPage()
    {
        var pages = Directory.EnumerateFiles(Path.Join(s_site, "samples"), "*.md").Select(static path => Path.GetFileNameWithoutExtension(path)).Where(static name => name != "readme").Order().ToArray();
        CollectionAssert.AreEqual(SampleList.All.Select(static sample => sample.Slug).Order().ToArray(), pages, "Each sample of eng/site/Shots/SampleList.cs has a file in site/samples, and there are no others.");

        foreach (var sample in SampleList.All)
        {
            var text = File.ReadAllText(Path.Join(s_site, "samples", $"{sample.Slug}.md"));
            StringAssert.Contains(text, $"title: \"{sample.Name}\"", $"The layout finds the sample by the title of {sample.Slug}.md.");
            StringAssert.Contains(text, $"<!-- file: {sample.Source}/", $"{sample.Slug}.md shows no code of its sample.");
        }
    }

    [TestMethod]
    public void EachSample_HasAPackage()
    {
        var packages = Directory.EnumerateDirectories(Path.Join(s_site, "..", "src", "Demos")).Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(SampleList.All.Select(static sample => sample.Package).Order(StringComparer.Ordinal).ToArray(), packages, "Each sample of eng/site/Shots/SampleList.cs has a project in src/Demos, and there are no others.");
    }

    [TestMethod]
    public void Files_AreUpToDate()
    {
        foreach (var (path, text) in SampleList.CreateFiles())
        {
            Assert.AreEqual(text, File.ReadAllText(Path.Join(s_site, "..", path)).ReplaceLineEndings("\n"), $"{path} is old. Run: dotnet run --project eng/site/Shots -c Release -- data");
        }
    }

    [TestMethod]
    public void Icons_AreUpToDate()
    {
        foreach (var (path, create) in SampleIcons.GetFiles())
        {
            var file = Path.Join(s_site, "..", path);
            Assert.IsTrue(File.Exists(file), $"{path} is missing. {HowToDraw}");

            // The same picture can have other bytes in a PNG file. The one for Windows comes from the same drawing.
            if (path.EndsWith(".png", StringComparison.Ordinal))
            {
                Assert.IsTrue(ShotColors.AreSame(ShotColors.Get(Bitmap.Load(file)), ShotColors.Get(Bitmap.Load(new MemoryStream(create())))), $"{path} is old. {HowToDraw}");
            }
        }
    }

    private const string HowToDraw = "Run: dotnet run --project eng/site/Shots -c Release -- icons";
}
