// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Tests;

/// <summary>What the app shows after a folder or a file has gone, and another one has its path or its number.</summary>
[TestClass]
public sealed class AfterwardsAgainTests
{
    [TestMethod]
    public void AFileAtTheOldPath_IsNeverShown_InAFolderWithAnotherName()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var reader = bench.Session.Readers[bench.Pane.OpenFolder!];
        var (from, to) = (bench.Path("Letters"), bench.Path("Post"));
        var seen = new HashSet<string>();
        using var isHeld = new ManualResetEventSlim();
        using var isFree = new ManualResetEventSlim();
        using var isNextFree = new ManualResetEventSlim();
        bench.App.Run(() =>
        {
            reader.Read += reading => seen.UnionWith(bench.Names.Concat((reading.Change?.Fresh ?? []).Except(reading.Change?.Gone ?? []).Select(static entry => entry.Name)));
            bench.Disk.OnStep = (step, path) =>
            {
                if (step == "Read" && path == from)
                {
                    isHeld.Set();
                    isFree.Wait();
                }
                else if (step == "Read" && path == to)
                {
                    isNextFree.Wait();
                }
            };
            reader.Hint();
        });
        bench.PassUntil(() => isHeld.IsSet);
        bench.App.Run(() =>
        {
            bench.Disk.Rename(from, to);
            bench.Disk.Write("Letters/Foreign.txt", "Of somebody else.");
            reader.Path = to;
        });
        isFree.Set();
        bench.Pass(1);
        CollectionAssert.DoesNotContain(bench.Names, "Foreign.txt");
        isNextFree.Set();
        var count = reader.ReadCount;
        bench.PassUntil(() => reader.ReadCount > count);
        CollectionAssert.AreEquivalent((string[])["Contract.pdf", "Garden.txt", "To the school.txt"], bench.Names);
        Assert.IsFalse(seen.Contains("Foreign.txt"), "A file of somebody else was shown.");
        CollectionAssert.AreEquivalent(bench.Names, reader.Changes.SelectMany(static change => change.Fresh.Except(change.Gone)).Select(static entry => entry.Name).ToArray());
    }

    [TestMethod]
    public void AFolderWithTheNumberOfTheLastOne_IsWatched()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var before = bench.Disk.WatchCount;
        bench.Pass(3);
        bench.App.Run(() =>
        {
            var path = bench.Path("Letters");
            var number = bench.Disk.Look(path)!.Value.Number;
            bench.Disk.Remove(path);
            bench.Disk.NextNumber = (ulong)number.File;
            bench.Disk.AddFolder(path);
            Assert.AreEqual(number, bench.Disk.Look(path)!.Value.Number);
            bench.Disk.Write("Letters/New.txt", "New");
        });
        bench.PassUntil(() => bench.Names is ["New.txt"]);
        Assert.AreEqual(before, bench.Disk.WatchCount);
    }

    [TestMethod]
    public void AWishOfBefore_DoesNotForgetTheNewOne()
    {
        using var bench = new FilesBench();
        bench.App.Run(() =>
        {
            bench.Disk.AddFolder("Many");
            for (var i = 0; i < 2000; i++)
            {
                bench.Disk.AddFile($"Many/{i}.png", 100);
            }
        });
        bench.Open("Many");
        var files = bench.View.Items.ToArray();
        FileContents contents = null!;
        bench.App.Run(() =>
        {
            contents = new FileContents(bench.Source, static _ => true) { MostBytes = 1 };
            _ = contents.Get(files[0], FileContents.SmallSide);
        });
        bench.PassUntil(() => contents.Waiting == 0);

        // The disk holds all but one, and this one pushes the first out while its larger picture waits.
        using var isFree = new ManualResetEventSlim();
        using var isOneFree = new ManualResetEventSlim();
        var next = 1;
        bench.App.Run(() =>
        {
            bench.Disk.OnStep = (_, path) => (path == files[1].Path ? isOneFree : isFree).Wait();
            for (; next < 20; next++)
            {
                _ = contents.Get(files[next], FileContents.SmallSide);
            }

            _ = contents.Get(files[0], FileContents.LargeSide);
            _ = contents.Get(files[next++], FileContents.SmallSide);
        });
        var waiting = contents.Waiting;
        isOneFree.Set();
        bench.PassUntil(() => contents.Waiting < waiting);
        bench.App.Run(() =>
        {
            var known = contents.Count;
            _ = contents.Get(files[0], FileContents.SmallSide);
            Assert.AreEqual(known + 1, contents.Count, "The first one was not pushed out.");

            // Too many wishes push out the oldest ones, and each takes its slot along. Before the old wish of the first file are the 17 that the disk has not begun. The old wish has no slot any more.
            var pushed = -1;
            for (var i = 0; i < 700; i++)
            {
                var (count, last) = (contents.Count, contents.Waiting);
                _ = contents.Get(files[next++], FileContents.SmallSide);
                if (contents.Waiting == last)
                {
                    pushed++;
                    if (contents.Count == count + 1)
                    {
                        break;
                    }
                }
            }

            Assert.AreEqual(17, pushed, "The old wish has taken the new slot with it.");
        });
        isFree.Set();
        bench.PassUntil(() => contents.Waiting == 0);
        bench.App.Run(contents.Dispose);
    }

    [TestMethod]
    public void TwoFolders_HaveTheRulesOfTheirDisks()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb", isCaseSensitive: false);
        bench.With("here/Sea.txt=1", "here/Land.txt=2", "usb/Sea.txt=3", "usb/Land.txt=4");
        string[] folders = [bench.Get("here"), bench.Get("usb")];
        var others = TakenNames.Read(bench.Source, folders);
        FileEntry[] files = [.. folders.Select(static folder => new FileEntry(FileEntry.GetNextId(), folder, "Sea.txt", FileKind.File, 1, default, default))];
        var names = new NameRule { Change = NameChange.Replace, Find = "Sea", With = "LAND" }.Apply(files, others);
        Assert.IsNull(names[0].Problem);
        Assert.AreEqual("This name is taken.", names[1].Problem);
    }
}
