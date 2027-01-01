// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The skills for agents have the format of https://agentskills.io/specification, stay small, and come with the packages. See "Skills" in <c>doc/development.md</c>.</summary>
[TestClass]
public sealed partial class SkillTests
{
    // A token has about four characters. The description is always in the context of an agent, the rest when it is needed.
    private const int DescriptionLimit = 440;
    private const int SkillLimit = 12_000;
    private const int ReferenceLimit = 8_000;

    private const string Entry = "xenoatom-ui";

    private static readonly string[] s_files = [.. Repository.GetFiles("skills", "*").Where(static path => !path.EndsWith("/.DS_Store", StringComparison.Ordinal))];

    public static IEnumerable<string> Skills => s_files.Select(static path => path.Split('/')[1]).Distinct();

    [TestMethod]
    [DynamicData(nameof(Skills))]
    public void FrontMatter_FollowsTheSpecification(string skill)
    {
        var head = FrontMatter.Match(Repository.Read($"skills/{skill}/SKILL.md"));
        Assert.IsTrue(head.Success, "It has a name and a description, each on one line");
        Assert.AreEqual(skill, head.Groups["name"].Value);
        Assert.MatchesRegex("^xenoatom-ui(-[a-z0-9]+)*$", skill);
        Assert.IsLessThanOrEqualTo(64, skill.Length);
        var description = head.Groups["description"].Value;
        Assert.IsLessThanOrEqualTo(DescriptionLimit, description.Length, "An agent always has it in its context");
        Assert.Contains("XenoAtom.UI", description);
        Assert.DoesNotContain(": ", description, "YAML would take it for a name and a value");
    }

    [TestMethod]
    [DynamicData(nameof(Skills))]
    public void Files_AreSmall_AndHaveTheirPlace(string skill)
    {
        var problems = new List<string>();
        foreach (var path in s_files.Where(path => path.StartsWith($"skills/{skill}/", StringComparison.Ordinal)))
        {
            var isSkill = path == $"skills/{skill}/SKILL.md";
            if (!isSkill && !Regex.IsMatch(path, $"^skills/{skill}/references/[a-z0-9-]+\\.md$"))
            {
                problems.Add($"{path}: it is neither SKILL.md nor references/<name>.md");
                continue;
            }

            var text = Repository.Read(path);
            if (text.Length > (isSkill ? SkillLimit : ReferenceLimit))
            {
                problems.Add($"{path}: {text.Length} characters, and {(isSkill ? SkillLimit : ReferenceLimit)} is the limit");
            }

            if (text.Contains("<!--", StringComparison.Ordinal))
            {
                problems.Add($"{path}: a comment, which an agent would read. {DocPage.SkillsGivenPath} has what the code needs");
            }
        }

        CodeTests.Check(problems);
    }

    /// <summary>Each skill is copied for itself, without the repository and maybe without the others.</summary>
    [TestMethod]
    [DynamicData(nameof(Skills))]
    public void Links_StayInsideTheSkill(string skill)
    {
        var pages = DocPage.All.Where(page => page.Path.StartsWith($"skills/{skill}/", StringComparison.Ordinal)).ToArray();
        var links = (from page in pages from link in LinkTests.GetLinks(page) select (page.Path, link.Line, link.Target)).ToArray();
        CodeTests.Check(from link in links
                        where link.Path.EndsWith("/SKILL.md", StringComparison.Ordinal) ? !OwnFile.IsMatch(link.Target) : !NeighborFile.IsMatch(link.Target)
                        where !WebPage.IsMatch(link.Target)
                        select $"{link.Path}:{link.Line}: {link.Target} is neither a file of this skill nor the Markdown of a page");
        CodeTests.Check(from page in pages
                        where page.Path.Contains("/references/", StringComparison.Ordinal)
                        where !links.Any(link => link.Path == $"skills/{skill}/SKILL.md" && $"skills/{skill}/{link.Target}" == page.Path)
                        select $"{page.Path}: SKILL.md does not link to it");
    }

    [TestMethod]
    public void TheFirstSkill_NamesTheOthers()
    {
        var text = Repository.Read($"skills/{Entry}/SKILL.md");
        CodeTests.Check(Skills.Where(skill => skill != Entry && !text.Contains($"`{skill}`", StringComparison.Ordinal)).Select(static skill => $"skills/{Entry}/SKILL.md does not name {skill}"));
    }

    /// <summary>The installer leaves out a skill that two packages have, and looks only at packages that a project references itself.</summary>
    [TestMethod]
    public async Task Packages_HaveEachSkillOnce()
    {
        (string Package, string[] Skills)[] expected =
        [
            ("XenoAtom.UI", [.. Skills.Except(["xenoatom-ui-testing", "xenoatom-ui-inspect"])]),
            ("XenoAtom.UI.Testing", ["xenoatom-ui-testing"]),
            ("XenoAtom.UI.Mcp", ["xenoatom-ui-inspect"]),
        ];
        var others = Repository.GetFiles("src", "*.*proj").Concat(Repository.GetFiles("src", "*.props")).Concat(Repository.GetFiles("src", "*.targets"))
            .Where(static path => !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal))
            .Where(path => !expected.Any(entry => path == $"src/{entry.Package}/{entry.Package}.csproj"));
        CodeTests.Check(others.Where(static path => Repository.Read(path).Contains("PackagePath=\"skills", StringComparison.Ordinal)));

        var folder = Directory.CreateTempSubdirectory("xaui-skills-");
        try
        {
            await Task.WhenAll(expected.Select(entry => PackAsync(entry.Package, folder.FullName)));
            foreach (var (package, skills) in expected)
            {
                using var archive = ZipFile.OpenRead(Directory.EnumerateFiles(Path.Combine(folder.FullName, package), "*.nupkg").Single());
                var files = archive.Entries.Select(static entry => entry.FullName).Where(static name => name.StartsWith("skills/", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
                CollectionAssert.AreEqual(s_files.Where(path => skills.Contains(path.Split('/')[1])).ToArray(), files.ToArray(), package);
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static async Task PackAsync(string package, string folder)
    {
        // The build of the tests has built it. Each one has an own folder, and no node of MSBuild stays behind.
        var configuration = new DirectoryInfo(AppContext.BaseDirectory).FullName.Contains($"{Path.DirectorySeparatorChar}Debug{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ? "Debug" : "Release";
        var start = new ProcessStartInfo("dotnet", ["pack", Path.Combine(Repository.Root, "src", package, $"{package}.csproj"), "-c", configuration, "--no-build", "-o", Path.Combine(folder, package), "-p:IncludeSymbols=false", "-nodeReuse:false", "-v:q"])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.AreEqual(0, process.ExitCode, output);
    }

    [GeneratedRegex(@"\A---\nname: (?<name>\S+)\ndescription: (?<description>\S[^\n]*)\n---\n")]
    private static partial Regex FrontMatter { get; }

    [GeneratedRegex(@"^references/[a-z0-9-]+\.md$")]
    private static partial Regex OwnFile { get; }

    [GeneratedRegex(@"^[a-z0-9-]+\.md(?:#.+)?$")]
    private static partial Regex NeighborFile { get; }

    // LinkTests looks whether the page exists
    [GeneratedRegex(@"^https://(?:xenoatom\.github\.io/ui/(?:(?:docs|controls)/[a-z0-9-]+\.md(?:#.+)?|llms\.txt)$|(?!xenoatom\.github\.io))")]
    private static partial Regex WebPage { get; }
}
