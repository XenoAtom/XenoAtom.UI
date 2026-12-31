// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Shots;

namespace XenoAtom.UI.Site.Tests;

/// <summary>Each control has a page on the website, and what the pages show of the code is up to date.</summary>
[TestClass]
public class ControlTests
{
    private const string HowToWrite = "Run: dotnet run --project eng/site/Shots -c Release -- --data";

    private static readonly string s_site = ShotFolder.Find();

    [TestMethod]
    public void EachPublicControl_HasAPage()
    {
        var known = ControlList.All.SelectMany(static page => page.Types.Concat(page.Parts)).Concat(ControlList.Elsewhere.Keys).ToHashSet();
        var missing = typeof(Visual).Assembly.GetExportedTypes().Where(static type => type.IsSubclassOf(typeof(Visual)) && !type.IsAbstract).Where(type => !known.Contains(type)).Select(static type => type.Name).ToArray();

        Assert.IsEmpty(missing, $"No page of the website is about {string.Join(", ", missing)}. Name each in eng/site/Shots/ControlList.cs.");
    }

    [TestMethod]
    public void EachPage_SaysWhichControlFitsBetter()
    {
        var pages = Directory.EnumerateFiles(Path.Join(s_site, "controls"), "*.md").Select(static path => Path.GetFileNameWithoutExtension(path)).Where(static name => name != "readme").Order().ToArray();
        CollectionAssert.AreEqual(ControlList.All.Select(static page => page.Slug).Order().ToArray(), pages, "Each control of eng/site/Shots/ControlList.cs has a file in site/controls, and there are no others.");

        foreach (var page in ControlList.All)
        {
            var text = File.ReadAllText(Path.Join(s_site, "controls", $"{page.Slug}.md"));
            StringAssert.Contains(text, $"title: \"{page.Name}\"", $"The layout finds the control by the title of {page.Slug}.md.");
            StringAssert.Contains(text, ".md)", $"{page.Slug}.md leads to no other control.");
        }
    }

    [TestMethod]
    public void Data_IsUpToDate()
    {
        Assert.AreEqual(ControlData.Create(), Read(ControlData.GetFile(s_site)), $"The controls or their docs have changed. {HowToWrite}");
        Assert.AreEqual(ControlData.CreateMenu(), Read(ControlData.GetMenuFile(s_site)), $"The list of the controls has changed. {HowToWrite}");
    }

    private static string Read(string path) => File.ReadAllText(path).ReplaceLineEndings("\n");
}
