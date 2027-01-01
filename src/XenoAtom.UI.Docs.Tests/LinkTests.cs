// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.
using System.Text;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The links of the pages lead to files and headings that exist. Links to other sites are not followed.</summary>
[TestClass]
public sealed partial class LinkTests
{
    // lunet writes the address of the website there
    private const string SiteAddress = "{{ site.basepath }}/";

    public static IEnumerable<string> Pages => Repository.GetPages();

    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Links_Exist(string path) => CodeTests.Check(from link in GetLinks(DocPage.Get(path))
                                                            where !Exists(path, link.Target) && !IsShot(path, link.Target)
                                                            select $"{path}:{link.Line}: {link.Target}");

    [TestMethod]
    public void Headings_HaveTheNamesOfGitHub()
    {
        Assert.IsTrue(Exists("readme.md", "doc/window-systems.md#from-the-mouse-to-the-screen"));
        Assert.IsTrue(Exists("doc/motion.md", "window-systems.md#from-the-mouse-to-the-screen"));
        Assert.IsTrue(Exists("doc/window-systems.md", "#from-the-mouse-to-the-screen"));
        Assert.IsTrue(Exists("doc/motion.md", "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/window-systems.md#from-the-mouse-to-the-screen"));
        Assert.IsTrue(Exists("doc/motion.md", "https://example.com/what#ever"));
        Assert.IsTrue(Exists("doc/motion.md", "https://xenoatom.github.io/ui/docs/"));
        Assert.IsTrue(Exists("doc/motion.md", "https://xenoatom.github.io/ui/docs/navigation/#tabs"));
        Assert.IsFalse(Exists("doc/motion.md", "https://xenoatom.github.io/ui/docs/navigation/#none"));
        Assert.IsFalse(Exists("doc/motion.md", "https://xenoatom.github.io/ui/docs/none/"));
        Assert.IsTrue(Exists("doc/motion.md", "https://xenoatom.github.io/ui/docs/navigation.md#tabs"));
        Assert.IsTrue(Exists("doc/motion.md", "https://xenoatom.github.io/ui/controls/button.md"));
        Assert.IsFalse(Exists("doc/motion.md", "https://xenoatom.github.io/ui/controls/none.md"));
        Assert.IsFalse(Exists("doc/window-systems.md", "#from-the-mouse"));
        Assert.IsFalse(Exists("doc/motion.md", "Testing.md"), "GitHub makes a difference between a and A");
        Assert.IsFalse(Exists("doc/motion.md", "https://github.com/XenoAtom/XenoAtom.UI/blob/main/doc/none.md"));
        Assert.IsFalse(Exists("doc/motion.md", "../../readme.md"), "It is outside of the repository");
        CollectionAssert.AreEqual(new[] { "a-b_c--d", "twice", "twice-1" }, GetHeadings(new DocPage("a.md", "# A `b_c` & [D](e.md)\n## Twice\n## Twice\n")).ToArray());
    }

    [TestMethod]
    public void Links_AreFound()
    {
        var links = GetLinks(new DocPage("a.md", "[a](b.md) and [`c`](d.md#e \"f\") but not `[g](h.md)`\n<img src=\"i.png\">\n[j]: k.md\n```text\n[l](m.md)\n```\n[![n](o.png)](p.md)\n[q](r.md 's') <a href='t.md'>u</a>\n``a ` b`` [v](<w.md>) `c`"));
        CollectionAssert.AreEquivalent(new[] { (1, "b.md"), (1, "d.md#e"), (2, "i.png"), (3, "k.md"), (7, "o.png"), (7, "p.md"), (8, "r.md"), (8, "t.md"), (9, "w.md") }, links.ToArray());
    }

    /// <summary>nuget.org shows the readme too, and knows no files beside it.</summary>
    [TestMethod]
    public void Readme_HasWholeAddresses()
        => CodeTests.Check(GetLinks(DocPage.Get("readme.md")).Where(static link => !Scheme.IsMatch(link.Target) && !link.Target.StartsWith('#')).Select(static link => $"readme.md:{link.Line}: {link.Target}"));

    /// <summary>The help of the analyzers and the readme of a new app lead to the guide too.</summary>
    [TestMethod]
    public void Packages_LinkToTheGuide()
    {
        string[] paths = [.. Repository.GetFiles("src/XenoAtom.UI.Generators/Analyzers", "*.cs"), "src/XenoAtom.UI.Templates/content/xenoui/common/readme.md"];
        var links = (from path in paths from Match match in AnyAddress.Matches(Repository.Read(path)) select (Path: path, Target: match.Value)).ToArray();
        Assert.IsTrue(links.Count(static link => GuideAddress.IsMatch(link.Target)) >= 7);
        CodeTests.Check(from link in links where !Exists(link.Path, link.Target) select $"{link.Path}: {link.Target}");
    }

    // eng/site/Shots takes these pictures, and its own test tells when a page has one that nobody takes.
    private static bool IsShot(string page, string target)
        => page.StartsWith("site/", StringComparison.Ordinal) && target.StartsWith("../img/shots/", StringComparison.Ordinal);

    private static bool Exists(string page, string target)
    {
        if (OwnAddress.Match(target) is { Success: true } own)
        {
            (page, target) = ("readme.md", target[own.Length..]);
        }
        else if (GuideAddress.Match(target) is { Success: true } guide)
        {
            var name = guide.Groups["name"].Value;
            (page, target) = ("readme.md", $"site/{guide.Groups["folder"].Value}/{(name.Length > 0 ? name : "readme")}.md{guide.Groups["heading"].Value}");
        }
        else if (target.StartsWith(SiteAddress, StringComparison.Ordinal))
        {
            (page, target) = ("site/index.sbn-html", target[SiteAddress.Length..]);
        }
        else if (Scheme.IsMatch(target))
        {
            return true;
        }

        var parts = target.Split('#', 2);
        var path = page;
        if (parts[0].Length > 0)
        {
            var folder = Path.GetDirectoryName(Path.Combine(Repository.Root, page))!;
            path = Path.GetRelativePath(Repository.Root, Path.GetFullPath(Path.Combine(folder, Uri.UnescapeDataString(parts[0])))).Replace('\\', '/');
        }

        return !path.StartsWith("..", StringComparison.Ordinal)
            && Repository.Exists(path)
            && (parts.Length == 1 || !path.EndsWith(".md", StringComparison.Ordinal) || GetHeadings(new DocPage(path, Repository.Read(path))).Contains(parts[1]));
    }

    internal static IEnumerable<(int Line, string Target)> GetLinks(DocPage page)
        => from line in page.Prose
           let text = InlineCode.Replace(line.Text, "code")
           from match in Link.Matches(text).SelectMany(static link => Link.Matches(link.Groups["text"].Value).Prepend(link)) // A picture can be a link
               .Concat(HtmlLink.Matches(text)).Concat(LinkDefinition.Matches(text))
           select (line.Line, match.Groups["target"].Value);

    /// <summary>Gets the name of each heading in an address, as GitHub makes them: lower case, hyphens for spaces, and no other punctuation.</summary>
    private static List<string> GetHeadings(DocPage page)
    {
        var headings = new List<string>();
        foreach (var (_, text) in page.Prose)
        {
            if (Heading.Match(text) is not { Success: true } heading)
            {
                continue;
            }

            var name = new StringBuilder();
            foreach (var character in Link.Replace(heading.Groups["text"].Value, "${text}"))
            {
                if (char.IsLetterOrDigit(character) || character is '-' or '_' or ' ')
                {
                    name.Append(character == ' ' ? '-' : char.ToLowerInvariant(character));
                }
            }

            var first = name.ToString();
            var unique = first;
            for (var i = 1; headings.Contains(unique); i++)
            {
                unique = $"{first}-{i}";
            }

            headings.Add(unique);
        }

        return headings;
    }

    [GeneratedRegex(@"\[(?<text>(?:[^\[\]]|\[[^\]]*\](?:\([^()]*\))?)*)\]\(<?(?<target>(?:[^()<>\s]|\([^()\s]*\))+)>?(?:\s+(?:""[^""]*""|'[^']*'))?\)")]
    private static partial Regex Link { get; }

    [GeneratedRegex(@"\b(?:src|href)=(?<quote>[""'])(?<target>.+?)\k<quote>")]
    private static partial Regex HtmlLink { get; }

    [GeneratedRegex(@"^\s{0,3}\[[^\]]+\]:\s*(?<target>\S+)")]
    private static partial Regex LinkDefinition { get; }

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9+.-]*:")]
    private static partial Regex Scheme { get; }

    [GeneratedRegex("(`+)(?!`).+?(?<!`)\\1(?!`)")]
    private static partial Regex InlineCode { get; }

    [GeneratedRegex(@"^#{1,6}\s+(?<text>.*?)\s*$")]
    private static partial Regex Heading { get; }

    [GeneratedRegex("^https://(?:github.com/XenoAtom/XenoAtom.UI/(?:blob|tree|raw)|raw.githubusercontent.com/XenoAtom/XenoAtom.UI)/main/")]
    private static partial Regex OwnAddress { get; }

    /// <summary>The published guide. Its pages are the files of <c>site/docs</c> and <c>site/controls</c>, and an agent reads each one as Markdown.</summary>
    [GeneratedRegex(@"^https://xenoatom.github.io/ui/(?<folder>docs|controls)/(?:(?<name>[a-z0-9-]+)(?:/|\.md))?(?<heading>#.+)?$")]
    private static partial Regex GuideAddress { get; }

    [GeneratedRegex(@"https://[^\s""()<>]+")]
    private static partial Regex AnyAddress { get; }
}
