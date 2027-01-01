// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Reflection;
using System.Text.RegularExpressions;
using Gallery.Shell;
using Shots;

namespace XenoAtom.UI.Site.Tests;

/// <summary>Each link of the gallery opens a page of the website.</summary>
[TestClass]
public partial class GalleryLinkTests
{
    private static readonly string s_site = ShotFolder.Find();

    [TestMethod]
    public void EachPage_LinksToItsControl()
        => CollectionAssert.AreEquivalent(
            ControlList.All.Select(static page => page.Name).ToArray(),
            PageList.All.Where(static page => page.IsControl).Select(static page => page.Name).ToArray(),
            "A page of the gallery links to the website when it has the control. Set IsControl = false on a page that is about something else, or add the control to eng/site/Shots/ControlList.cs.");

    [TestMethod]
    public void EachPage_LinksToTheGuide()
        => Assert.IsEmpty(PageList.All.Where(static page => page.Guide is null).Select(static page => page.Name).ToArray());

    [TestMethod]
    public void EachPageOfTheGuide_IsThereWithItsTitle()
    {
        var guide = typeof(Guide).GetProperties(BindingFlags.Public | BindingFlags.Static).Select(static property => (WebPage)property.GetValue(null)!);
        foreach (var page in guide.Concat(PageList.All.Where(static page => page.IsControl).Select(static page => Website.GetControl(page.Name))))
        {
            var file = FindFile(page.Address);
            Assert.IsNotNull(file, $"The website has no page {page.Address}.");
            Assert.AreEqual(page.Title, Title().Match(File.ReadAllText(file)).Groups["title"].Value, $"{file} has another title.");
        }
    }

    /// <summary>The code of the samples has whole addresses, because people copy it.</summary>
    [TestMethod]
    public void EachAddressInTheCode_IsThere()
    {
        var addresses = from file in Directory.EnumerateFiles(Path.Join(s_site, "..", "samples", "Gallery"), "*.cs", SearchOption.AllDirectories)
                        where !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        from Match match in OwnAddress().Matches(File.ReadAllText(file))
                        select (file, Address: new Uri(match.Value));
        var all = addresses.ToArray();
        Assert.IsNotEmpty(all);
        Assert.IsEmpty(all.Where(static item => FindFile(item.Address) is null).Select(static item => $"{item.Address} in {item.file}").ToArray());
    }

    [TestMethod]
    public void AnAddressWithoutAPage_IsFound()
    {
        Assert.IsNotNull(FindFile(Website.Home));
        Assert.IsNotNull(FindFile(new Uri(Website.Home, "docs/")));
        Assert.IsNull(FindFile(new Uri(Website.Home, "docs/none/")));
        Assert.IsNull(FindFile(new Uri(Website.Home, "docs/buttons.md")));
        Assert.IsNull(FindFile(new Uri("https://xenoatom.github.io/")));
    }

    /// <summary>Finds the file of a page. lunet gives <c>docs/buttons.md</c> the address <c>docs/buttons/</c>.</summary>
    internal static string? FindFile(Uri address)
    {
        if (!Website.Home.IsBaseOf(address) || !address.AbsolutePath.EndsWith('/'))
        {
            return null;
        }

        var path = Website.Home.MakeRelativeUri(address).ToString().TrimEnd('/');
        string[] files = path.Length == 0 ? ["index.sbn-html"] : [$"{path}.md", $"{path}/readme.md"];
        return Array.Find([.. files.Select(static file => Path.Join(s_site, file))], File.Exists);
    }

    [GeneratedRegex("""^title:\s*"?(?<title>[^"\r\n]*)""", RegexOptions.Multiline)]
    private static partial Regex Title();

    [GeneratedRegex("""https://xenoatom\.github\.io[^"\s<>]*""")]
    private static partial Regex OwnAddress();
}
