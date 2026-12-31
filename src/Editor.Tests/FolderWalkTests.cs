// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;

namespace Editor.Tests;

[TestClass]
public class FolderWalkTests
{
    private static readonly string[] s_names = ["a", "b", "ab", "abc", "bin", "obj", "x1", "x2", "a.cs", "b.cs", "a.txt", "log.txt", ".hidden", "a b", "[x]", "#1", "!no"];

    private static readonly string[] s_rules =
    [
        "a", "b/", "/a", "/ab/", "*.cs", "!a.cs", "a/b", "a/*", "!a/b", "**/abc", "a/**", "a/**/b", "**/a/*.txt", "x?", "x[12]", "x[!1]", "[a-b]", "*b*", "a*c", "bin/", "obj", "!bin", ".*", "!.hidden",
        "a\\ b", "a b ", "\\#1", "\\!no", "\\[x\\]", "# a", "", "*", "!*/", "!*.txt", "/**/ab", "ab/**/", "*.t[x]t", "a**c", "**", "b/a.cs", "/*", "!/a",
    ];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void IgnoredFiles_AreThoseOfGit(int seed)
    {
        var random = new Random(seed);
        for (var round = 0; round < 12; round++)
        {
            using var folder = new TempFolder();
            TempFolder.RunGit(folder.Path, "init", "-q");
            Fill(random, folder, "", 0);
            var expected = GetFilesOfGit(folder.Path);
            var actual = GetFiles(folder.Path);
            Assert.AreEqual(string.Join('\n', expected), string.Join('\n', actual), $"Seed {seed}, round {round}:\n{GetRules(folder.Path)}");

            // A folder in the repository has the same files as when the whole repository is open.
            foreach (var inner in Directory.GetDirectories(folder.Path).Where(static path => Path.GetFileName(path) != ".git"))
            {
                var name = Path.GetFileName(inner) + "/";
                var ways = expected.Where(way => way.StartsWith(name, StringComparison.Ordinal)).Select(way => way[name.Length..]);
                if (ways.Any())
                {
                    Assert.AreEqual(string.Join('\n', ways), string.Join('\n', GetFiles(inner)), $"Seed {seed}, round {round}, {name}:\n{GetRules(folder.Path)}");
                }
            }
        }
    }

    [TestMethod]
    public void FilesOfThisRepository_AreThoseOfGit()
    {
        // Of another repository in this one, as the build machine has it, git tells only the folder. Editor also shows its files.
        var root = PictureTests.FindRoot();
        var others = TempFolder.RunGit(root, "ls-files", "-o", "--exclude-standard", "-z").Split('\0').Where(static way => way.EndsWith('/')).ToArray();
        var files = GetFiles(root).Where(way => !others.Any(other => way.StartsWith(other, StringComparison.Ordinal)));
        Assert.AreEqual(string.Join('\n', GetFilesOfGit(root)), string.Join('\n', files));
    }

    [TestMethod]
    public void Files_ComeInTheOrderOfTheTree()
    {
        var disk = new PracticeDisk(TimeProvider.System);
        var root = Path.Join(PracticeDisk.Root, "order");
        foreach (var way in (string[])["b.txt", "File 10.txt", "File 9.txt", "a/z.txt", "a/inner/1.txt", "C/1.txt", "A.txt", ".git/HEAD", "a/.git/HEAD"])
        {
            disk.Write(Path.Join(root, way), "");
        }

        Assert.AreEqual("a/inner/1.txt, a/z.txt, C/1.txt, A.txt, b.txt, File 9.txt, File 10.txt", string.Join(", ", new FolderWalk(disk, root).GetFiles(default).Select(static file => file.Way)));
    }

    [TestMethod]
    public void Way_IsNullForWhatIsSomewhereElse()
    {
        var walk = new FolderWalk(new PracticeDisk(TimeProvider.System), Path.Join(PracticeDisk.Root, "one"));
        Assert.AreEqual("a/b.cs", walk.GetWay(Path.Join(PracticeDisk.Root, "one", "a", "b.cs")));
        Assert.AreEqual(Path.Join(PracticeDisk.Root, "one", "a", "b.cs"), walk.GetPath("a/b.cs"));
        Assert.IsNull(walk.GetWay(Path.Join(PracticeDisk.Root, "one more", "b.cs")));
        Assert.IsNull(walk.GetWay(Path.Join(PracticeDisk.Root, "one")));
    }

    private static string[] GetFiles(string folder) => [.. new FolderWalk(new ComputerDisk(null), folder).GetFiles(default).Select(static file => file.Way).Where(static way => Path.GetFileName(way) != ".DS_Store").Order(StringComparer.Ordinal)];

    // Those that git follows are there even when a rule leaves them out. A new repository has none.
    private static string[] GetFilesOfGit(string folder)
    {
        var ignored = TempFolder.RunGit(folder, "ls-files", "-ci", "--exclude-standard", "-z").Split('\0').ToHashSet();
        return [.. TempFolder.RunGit(folder, "ls-files", "-co", "--exclude-standard", "-z").Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(way => !ignored.Contains(way) && File.Exists(Path.Join(folder, way))).Order(StringComparer.Ordinal)];
    }

    private static string GetRules(string folder) => string.Join('\n', Directory.GetFiles(folder, ".gitignore", SearchOption.AllDirectories).Select(path => $"--- {path[(folder.Length + 1)..]}\n{File.ReadAllText(path)}"));

    private static void Fill(Random random, TempFolder folder, string way, int level)
    {
        var names = s_names.OrderBy(_ => random.Next()).Take(random.Next(3, 8)).ToArray();
        foreach (var name in names)
        {
            if (level < 3 && random.Next(2) == 0 && !name.Contains('.'))
            {
                Fill(random, folder, $"{way}{name}/", level + 1);
            }
            else
            {
                folder.Write(way + name, "text");
            }
        }

        if (level == 0 || random.Next(4) == 0)
        {
            folder.Write($"{way}.gitignore", string.Join('\n', Enumerable.Range(0, random.Next(1, 5)).Select(_ => s_rules[random.Next(s_rules.Length)])));
        }
    }
}
