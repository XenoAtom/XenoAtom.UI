// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using XenoAtom.UI.Controls;

namespace Files.Tests;

/// <summary>The tree follows folders that go, or that nobody can read any more, and rests when nothing changes.</summary>
[TestClass]
public sealed class FollowTests
{
    [TestMethod]
    public void AFolderThatNobodyMayRead_SaysSo_AndIsNotReadAgainAndAgain()
    {
        using var bench = new FilesBench();
        var work = Expand(bench, "Work");
        var count = work.Children.Items.Count;
        Assert.IsGreaterThan(0, count);

        bench.App.Run(() => bench.Disk.SetNode(bench.Path("Work"), isUnreadable: true));
        bench.PassUntil(() => work.Children is { Error: UnauthorizedAccessException, IsLoading: false }, "Nobody hears that the folder cannot be read.");
        Assert.IsEmpty(work.Children.Items);

        // One more reading can be on its way. After it the app rests, except for its look at the date.
        bench.Pass(3);
        var reader = bench.Session.Readers[work];
        var before = reader.ReadCount;
        bench.Pass(10);
        Assert.AreEqual(before, reader.ReadCount);

        bench.App.Run(() => bench.Disk.SetNode(bench.Path("Work"), isUnreadable: false));
        bench.PassUntil(() => work.Children is { Error: null, IsLoading: false } children && children.Items.Count == count, "The folder does not come back.");
    }

    [TestMethod]
    public void AFolderThatHasGone_IsAskedForOnce_WhenItWasReadBefore()
    {
        using var bench = new FilesBench();
        var work = Expand(bench, "Work");
        bench.App.Run(() => GetTree(bench).Expanded.Remove(work.Id));
        bench.Pass(1);
        Assert.IsFalse(bench.Session.Readers.ContainsKey(work));

        // Nobody else follows the folder, so the end of this reading is also the end of its reader.
        bench.App.Run(() =>
        {
            bench.Disk.Remove(bench.Path("Work"));
            _ = work.Children.ReloadAsync();
            _ = work.Children.ReloadAsync();
        });
        bench.PassUntil(() => work.Children is { Error: DirectoryNotFoundException, IsLoading: false }, "Nobody hears that the folder has gone.");
        bench.Pass(2);
        Assert.IsFalse(bench.Session.Readers.ContainsKey(work));
    }

    [TestMethod]
    public void AFolderThatIsRenamedWhileItIsRead_StaysOpen()
    {
        using var bench = new FilesBench();
        var work = Expand(bench, "Work");
        bench.Pass(2);

        // The reading has the second name already, and does not find it any more when it asks for its number.
        var (disk, second, hasMoved) = (bench.Disk, bench.Path("Work 2"), false);
        disk.OnStep = (step, path) =>
        {
            if (step == "Look" && path == second && !Interlocked.Exchange(ref hasMoved, true))
            {
                disk.Move("Work 2", "Work 3");
            }
        };
        bench.App.Run(() => bench.Disk.Move("Work", "Work 2"));
        bench.PassUntil(() => bench.Session.Places[0].Children.Items.Any(static folder => folder.Name == "Work 3"), "The third name does not come.");
        Assert.IsTrue(hasMoved);
        Assert.AreSame(work, bench.Session.Find(bench.Path("Work 3")));
        Assert.IsTrue(GetTree(bench).Expanded.Contains(work.Id));
    }

    [TestMethod]
    public void AFileThatGrows_ShowsItsSize_AlsoWhenNobodyTells()
    {
        using var bench = new FilesBench();
        bench.Pass(5);
        bench.Disk.LosesHints = true;
        bench.App.Run(() =>
        {
            // Neither of them changes the date of the open folder.
            bench.Disk.Write("Read me.txt", new string('x', 12345));
            bench.Disk.AddFolder("Code/New in it");
        });
        var changed = bench.Disk.Look(bench.Path("Code"))!.Value.Modified;
        bench.PassUntil(() => bench.View.Items.Any(static entry => entry is { Name: "Read me.txt", Size: 12345 }), "Nobody sees the new size.");
        bench.PassUntil(() => bench.View.Items.Any(entry => entry.Name == "Code" && entry.Modified == changed), "Nobody sees the new date of the folder.");
    }

    [TestMethod]
    [DoNotParallelize]
    public void WhileNothingChanges_NothingIsDrawn()
    {
        using var bench = new FilesBench();
        bench.Pass(5);
        var work = bench.App.CountWork(() => bench.Pass(5));
        Assert.AreEqual(0, work.Frames);
    }

    private static TreeView<Folder, long> GetTree(FilesBench bench) => bench.App.Find<TreeView<Folder, long>>().Visual;

    private static Folder Expand(FilesBench bench, string path)
    {
        bench.App.Run(() => bench.Disk.AddFolder(bench.Path($"{path}/In it")));
        bench.PassUntil(() => bench.Session.Find(bench.Path(path)) is { Number: not null }, $"{path} does not come.");
        bench.ShowTree();
        var folder = bench.Session.Find(bench.Path(path))!;
        bench.App.Run(() => GetTree(bench).Expanded.Add(folder.Id));
        bench.PassUntil(() => folder.Children.IsLoaded, $"{path} does not open.");
        return folder;
    }
}
