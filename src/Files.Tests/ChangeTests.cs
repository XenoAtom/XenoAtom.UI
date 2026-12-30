// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;
using XenoAtom.UI.Accessibility;

namespace Files.Tests;

/// <summary>What happens when another program changes the files.</summary>
[TestClass]
public class ChangeTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AChange_ComesIntoTheList(bool isTold)
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.Disk.LosesHints = !isTold;
        bench.Pass(3);
        bench.Disk.Write("Letters/A new one.txt", "x");
        bench.Disk.Remove("Letters/Contract.pdf");
        bench.PassUntil(() => bench.Names is ["A new one.txt", "Garden.txt", "To the school.txt"]);
        Assert.AreEqual("Garden.txt", bench.View.GetSelected().Single().Name);
    }

    [TestMethod]
    public void AFolderWithAnotherName_StaysOpen()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.App.Find(Role.TreeItem, "Films").Expand();
        bench.PassUntil(() => bench.App.FindAll(Role.TreeItem, static node => node.Name == "Old").Count > 0);
        bench.Open("Films/Old");
        var folder = bench.Pane.Current;
        bench.Disk.Move("Films", "Movies");
        bench.PassUntil(() => bench.Pane.Current!.Path.EndsWith("Old", StringComparison.Ordinal) && bench.Pane.Current.Parent!.Name == "Movies");
        Assert.AreSame(folder, bench.Pane.Current);
        Assert.IsNotEmpty(bench.App.FindAll(Role.TreeItem, static node => node.Name == "Old"));
        bench.Disk.Write("Movies/Old/New.mp4", "x");
        bench.PassUntil(() => bench.Names.Length == 2 && bench.View.Items[0].Path.Contains("Movies", StringComparison.Ordinal));
    }

    /// <summary>What was read at the old place comes late, and says that nothing is there. It is no reason to leave the folder.</summary>
    [TestMethod]
    public void AFolderWithAnotherName_StaysOpen_WhileItIsRead()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Open("Letters");
        bench.WaitForFiles();
        var (folder, path) = (bench.Pane.Current!, bench.Path("Letters"));
        using var gate = new ManualResetEventSlim();
        using var isReading = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, asked) =>
        {
            if (step == "Look" && asked == path)
            {
                isReading.Set();
                gate.Wait();
            }
        };
        bench.App.Run(bench.Session.Readers[folder].Hint);
        bench.PassUntil(() => isReading.IsSet);
        bench.Disk.Move("Letters", "Mail");
        bench.PassUntil(() => folder.Name == "Mail");
        gate.Set();
        bench.Pass(3);
        bench.WaitForFiles();
        Assert.AreSame(folder, bench.Pane.Current);
        Assert.HasCount(3, bench.Names);
        Assert.DoesNotContain("not there any more", bench.App.GetTree());
    }

    [TestMethod]
    public void AFolderThatHasGone_LeadsToTheNextOneAround()
    {
        using var bench = new FilesBench();
        bench.Open("Films/Old");
        bench.Disk.Remove("Films");
        bench.PassUntil(() => bench.Pane.Current == bench.Session.Places[0]);
        Assert.Contains("Old is not there any more.", bench.App.GetTree());
        Assert.DoesNotContain("Films", bench.Names);
    }

    [TestMethod]
    public void AFolderThatNobodyMayRead_SaysSo_UntilItCanBeRead()
    {
        using var bench = new FilesBench();
        bench.Disk.SetNode("Code", isUnreadable: true);
        bench.Row("Code").DoubleClick();
        bench.PassUntil(() => bench.View.Error is not null);
        Assert.IsEmpty(bench.Names);
        Assert.Contains("You may not read this folder: Code", bench.App.GetTree());
        bench.Disk.SetNode("Code", isUnreadable: false);
        bench.App.Find(Role.Button, "Try again").Click();
        bench.PassUntil(() => bench.Names.Length == 4);
    }

    /// <summary>The app sees by itself that a disk is back.</summary>
    [TestMethod]
    public void ADiskThatIsAway_ComesBack()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Open("Code");
        bench.Disk.IsAway = true;
        bench.PassUntil(() => bench.View.Error is not null);
        Assert.AreEqual("Code", bench.Pane.Current!.Name);
        Assert.IsEmpty(bench.Names);
        bench.Disk.IsAway = false;
        bench.PassUntil(() => bench.Names.Length == 4);
        bench.PassUntil(() => bench.App.FindAll(Role.TreeItem, static node => node.Name == "Films").Count == 1);
    }

    /// <summary>The disk does not answer, and the window still does.</summary>
    [TestMethod]
    public void ADiskThatHangs_StopsNothing()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Open("Sound");
        using var gate = new ManualResetEventSlim();
        bench.Disk.Gate = gate;
        bench.Pass(5);
        bench.App.Find(Role.ColumnHeader, "Size").Click();
        bench.App.Find(Role.ColumnHeader, "Size").Click();
        Assert.AreEqual("Track 12.flac", bench.Names[0]);
        bench.App.Find(Role.TreeItem, "Code").Click();
        bench.Pass(2);
        Assert.Contains("Reading…", bench.App.GetTree());
        bench.Disk.Gate = null;
        gate.Set();
        bench.PassUntil(() => bench.Names is ["readme.md", ..] or ["data", ..]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AfterTooManyNotifications_AllIsReadAgain(bool isLost)
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Pass(3);
        bench.Disk.LosesHints = true;
        bench.Disk.SetNode("Letters/Garden.txt", modified: DateTime.UnixEpoch);
        bench.Disk.Overflow(isLost);
        bench.PassUntil(() => bench.View.Items.Any(static entry => entry.Modified == DateTime.UnixEpoch));

        // Another watch has taken the place of one that has ended.
        bench.Disk.LosesHints = false;
        bench.Disk.SetNode("Letters/Garden.txt", modified: DateTime.UnixEpoch.AddDays(1));
        bench.PassUntil(() => bench.View.Items.Any(static entry => entry.Modified == DateTime.UnixEpoch.AddDays(1)));
    }

    [TestMethod]
    public void WhatNobodyLooksAt_IsNotWatched()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.App.Find(Role.TreeItem, "Films").Expand();
        bench.Open("Code");
        bench.PassUntil(() => bench.Disk.WatchCount == 3);
        bench.App.Find(Role.TreeItem, "Films").Collapse();
        bench.PassUntil(() => bench.Disk.WatchCount == 2);
        bench.App.Find(Role.TreeItem, "Practice disk").Collapse();
        bench.PassUntil(() => bench.Disk.WatchCount == 1);
        bench.App.RequestClose();
        Assert.IsEmpty(bench.Session.Readers);
    }

    [TestMethod]
    public void ARealFolder_ShowsWhatHappensInIt()
    {
        using var temp = new TempFolder();
        temp.Write("a.txt", "x");
        temp.Write("b/c.txt", "x");
        using var bench = new FilesBench(create: _ => new Sources.ComputerFiles(null, temp.Path));
        CollectionAssert.AreEqual((string[])["b", "a.txt"], bench.Names);
        File.Move(temp.Get("a.txt"), temp.Get("z.txt"));
        temp.Write("m.txt", "longer");
        bench.PassUntil(() => bench.Names is ["b", "m.txt", "z.txt"] && bench.View.Items[1].Size == 6);
        bench.Open("b");
        Directory.Move(temp.Get("b"), temp.Get("d"));
        bench.PassUntil(() => bench.Pane.Current!.Name == "d");
    }
}
