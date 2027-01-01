// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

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

    // Where each sample is, and its place in the package
    private static readonly (string Path, string Packed)[] s_samples =
    [
        .. from item in XDocument.Parse(Repository.Read("src/XenoAtom.UI/XenoAtom.UI.csproj")).Descendants("PackageSkillSample")
           from name in item.Attribute("Include")!.Value.Split(';')
           select ($"samples/Gallery/Samples/{name}Sample.cs", $"skills/{item.Attribute("Skill")!.Value}/samples/{name}Sample.cs"),
    ];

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

    /// <summary>An agent with the MCP server learns from it which skills there are, and installs them as the guide says.</summary>
    [TestMethod]
    public void TheServer_NamesAllSkills()
    {
        var text = Repository.Read("src/XenoAtom.UI.Mcp.Tool/Program.cs");
        CodeTests.Check(Skills.Where(skill => skill != Entry && !text.Contains($"- {skill}: ", StringComparison.Ordinal)).Select(static skill => $"ToolServer.Instructions does not name {skill}"));
        CodeTests.Check(SkillName.Matches(text).Select(static name => name.Groups[1].Value).Except(Skills).Select(static skill => $"ToolServer.Instructions names {skill}, which is no skill"));

        var guide = Repository.Read("site/docs/agents.md");
        foreach (var part in new[] { "dnx --yes --prerelease dotnet-package-skills install", "--destination .claude/skills", "https://xenoatom.github.io/ui/llms.txt" })
        {
            Assert.Contains(part, guide);
            Assert.Contains(part, text);
        }
    }

    /// <summary>A sample comes from the gallery, so the repository has it once. Without its name in a reference no agent finds it.</summary>
    [TestMethod]
    public void Samples_AreNamedByAReference()
    {
        var named = (from path in s_files from Match name in SampleName.Matches(Repository.Read(path)) select GetSample(path.Split('/')[1], name.Groups[1].Value)).ToArray();
        CollectionAssert.AreEquivalent(s_samples.Select(static sample => sample.Packed).ToArray(), named);

        static string GetSample(string skill, string name) => $"skills/{skill}/samples/{name}Sample.cs";
    }

    /// <summary>An agent takes one of them, and not what the gallery has around it.</summary>
    [TestMethod]
    public void Samples_CompileAlone()
        => CodeTests.Check(s_samples.AsParallel().AsOrdered().SelectMany(static sample => PageCompiler.CompileAlone(sample.Path)));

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
        CodeTests.Check(others.Where(static path => Repository.Read(path).Contains("<PackageSkills>", StringComparison.Ordinal)));

        var folder = Directory.CreateTempSubdirectory("xaui-skills-");
        try
        {
            await Task.WhenAll(expected.Select(entry => PackAsync(entry.Package, folder.FullName)));
            foreach (var (package, skills) in expected)
            {
                using var archive = ZipFile.OpenRead(Directory.EnumerateFiles(Path.Combine(folder.FullName, package), "*.nupkg").Single());
                var files = archive.Entries.Select(static entry => entry.FullName).Where(static name => name.StartsWith("skills/", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
                CollectionAssert.AreEqual(s_files.Concat(s_samples.Select(static sample => sample.Packed)).Where(path => skills.Contains(path.Split('/')[1])).Order(StringComparer.Ordinal).ToArray(), files.ToArray(), package);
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

    [GeneratedRegex("^ +- (xenoatom-ui[a-z-]*): ", RegexOptions.Multiline)]
    private static partial Regex SkillName { get; }

    [GeneratedRegex(@"\A---\nname: (?<name>\S+)\ndescription: (?<description>\S[^\n]*)\n---\n")]
    private static partial Regex FrontMatter { get; }

    [GeneratedRegex(@"`samples/(\w+)Sample\.cs`")]
    private static partial Regex SampleName { get; }

    [GeneratedRegex(@"^references/[a-z0-9-]+\.md$")]
    private static partial Regex OwnFile { get; }

    [GeneratedRegex(@"^[a-z0-9-]+\.md(?:#.+)?$")]
    private static partial Regex NeighborFile { get; }

    // LinkTests looks whether the page exists
    [GeneratedRegex(@"^https://(?:xenoatom\.github\.io/ui/(?:(?:docs|controls)/[a-z0-9-]+\.md(?:#.+)?|llms\.txt)$|(?!xenoatom\.github\.io))")]
    private static partial Regex WebPage { get; }
}
