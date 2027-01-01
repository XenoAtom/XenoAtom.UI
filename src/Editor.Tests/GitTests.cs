// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;

namespace Editor.Tests;

/// <summary>What git says of a folder. The tests run the real one.</summary>
[TestClass]
public class GitTests
{
    [TestMethod]
    public void TheChanges_AreThoseOfGit()
    {
        using var folder = CreateRepository();
        folder.Write("a b.txt", "a\nc\n");
        TempFolder.RunGit(folder.Path, "mv", "old.txt", "new.txt");
        File.Delete(Path.Join(folder.Path, "gone.txt"));
        var newWay = OperatingSystem.IsWindows() ? "in/née 'x'.txt" : "in/née \"x\".txt";
        folder.Write(newWay, "new");
        folder.Write("added.txt", "added");
        TempFolder.RunGit(folder.Path, "add", "added.txt");
        using var bench = Open(folder);
        using var changes = Create(folder.Path, bench);
        bench.Wait(changes.RefreshAsync);
        Assert.IsNull(changes.Error);
        Assert.AreEqual("work", changes.Status!.Branch);
        CollectionAssert.AreEqual(
            new GitChange[]
            {
                new("a b.txt", GitChangeKind.Modified),
                new("added.txt", GitChangeKind.Added),
                new("gone.txt", GitChangeKind.Deleted),
                new(newWay, GitChangeKind.New),
                new("new.txt", GitChangeKind.Renamed, "old.txt"),
            },
            changes.Status.Changes);
        var text = bench.Wait(() => changes.GetDifferenceAsync(changes.Status.Changes[0]));
        Assert.Contains("\n-b\n+c\n", text);
    }

    [TestMethod]
    public void AFolderInARepository_HasOnlyItsOwn()
    {
        using var folder = CreateRepository();
        folder.Write("in/one.txt", "1");
        folder.Write("outside.txt", "2");
        using var bench = Open(folder);
        using var changes = Create(Path.Join(folder.Path, "in"), bench);
        bench.Wait(changes.RefreshAsync);
        Assert.AreEqual(new GitChange("one.txt", GitChangeKind.New), Assert.ContainsSingle(changes.Status!.Changes));
    }

    [TestMethod]
    public void RemovingARepository_LeavesFilesBehindLinksAlone()
    {
        using var outside = new TempFolder();
        var kept = outside.Write("kept.txt", "outside");
        string path;
        using (var folder = CreateRepository())
        {
            path = folder.Path;
            try
            {
                Directory.CreateSymbolicLink(Path.Join(path, "folder"), outside.Path);
                File.CreateSymbolicLink(Path.Join(path, "file"), kept);
            }
            catch (IOException) when (OperatingSystem.IsWindows())
            {
                Assert.Inconclusive("This user cannot make a link.");
            }

            File.SetAttributes(kept, FileAttributes.ReadOnly);
        }

        Assert.IsFalse(Directory.Exists(path));
        Assert.AreEqual("outside", File.ReadAllText(kept));
        Assert.IsTrue(new FileInfo(kept).IsReadOnly);
    }

    [TestMethod]
    public void WithoutARepository_ItSaysSo()
    {
        using var folder = new TempFolder();
        using var bench = Open(folder);
        using var changes = Create(folder.Path, bench);
        bench.Wait(changes.RefreshAsync);
        Assert.IsNull(changes.Status);
        Assert.AreEqual("This folder is in no repository of git", changes.Error);
    }

    /// <summary>The settings of a repository that somebody else has made can name a program.</summary>
    [TestMethod]
    public void ToAskGit_StartsNoProgramOfTheRepository()
    {
        using var folder = CreateRepository();
        var trace = Path.Join(folder.Path, ".git", "was-here");
        TempFolder.RunGit(folder.Path, "config", "core.fsmonitor", $"touch '{trace}'; false");
        TempFolder.RunGit(folder.Path, "config", "diff.external", $"touch '{trace}'; false");
        File.Delete(trace);
        folder.Write("a b.txt", "a\nc\n");
        using var bench = Open(folder);
        using var changes = Create(folder.Path, bench);
        bench.Wait(changes.RefreshAsync);
        bench.Wait(() => changes.GetDifferenceAsync(changes.Status!.Changes[0]));
        Assert.IsFalse(File.Exists(trace));
    }

    [TestMethod]
    public void ABranch_SaysHowFarItIs_AndACommitAloneHasNone()
    {
        var status = GitStatus.Parse("# branch.oid 1\0# branch.head fix/a b\0# branch.upstream origin/x\0# branch.ab +2 -13\0# something new\0", "");
        Assert.AreEqual(("fix/a b", 2, 13, 0), (status.Branch, status.Ahead, status.Behind, status.Changes.Length));
        Assert.IsNull(GitStatus.Parse("# branch.head (detached)\0", "").Branch);
        Assert.IsEmpty(GitStatus.Parse("", "").Changes);
        Assert.AreEqual(GitChangeKind.Conflict, GitStatus.Parse("u UU N... 100644 100644 100644 100644 1 2 3 both.txt\0", "").Changes[0].Kind);
    }

    private static EditorBench Open(TempFolder folder) => new(disk: new ComputerDisk(null), folder: folder.Path);

    private static GitChanges Create(string folder, EditorBench bench) => bench.Get(() => new GitChanges(ComputerPrograms.Default, folder));

    private static TempFolder CreateRepository()
    {
        var folder = new TempFolder();
        TempFolder.RunGit(folder.Path, "init", "-q", "-b", "work");
        TempFolder.RunGit(folder.Path, "config", "user.name", "Test");
        TempFolder.RunGit(folder.Path, "config", "user.email", "test@example.invalid");
        TempFolder.RunGit(folder.Path, "config", "commit.gpgsign", "false");
        folder.Write("a b.txt", "a\nb\n");
        folder.Write("old.txt", "a text that is long enough to be found again\n");
        folder.Write("gone.txt", "gone\n");
        TempFolder.RunGit(folder.Path, "add", ".");
        TempFolder.RunGit(folder.Path, "commit", "-q", "-m", "First");
        return folder;
    }
}
