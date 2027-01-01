// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using Files.Model;
using Files.Shell;
using Files.Sources;
using Files.Views;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Files.Tests;

/// <summary>What stays when a folder, a search, a tab or the window has gone, and what must not.</summary>
[TestClass]
public sealed class AfterwardsTests
{
    [TestMethod]
    public void ANumberThatTheDiskGivesAgain_IsAnotherFolder()
    {
        using var bench = new FilesBench();
        var letters = bench.Session.Places[0].Known["Letters"];
        bench.App.Run(() =>
        {
            bench.Session.SetPinned(letters, true);
            var number = (ulong)bench.Disk.Look(letters.Path)!.Value.Number.File;
            bench.Disk.Remove(letters.Path);
            bench.Disk.NextNumber = number;
        });
        bench.App.Advance(TimeSpan.FromMilliseconds(20));
        bench.App.Run(() =>
        {
            bench.Disk.AddFolder("Else");
            bench.Disk.NextNumber = 10_000;
        });
        bench.PassUntil(() => bench.Names.Contains("Else"));
        Assert.AreEqual("Letters", letters.Name);
        Assert.AreNotSame(letters, bench.Session.Places[0].Known["Else"]);
    }

    [TestMethod]
    public void AFolderOfTheComputer_KeepsItsIdentity()
    {
        using var temp = new TempFolder();
        var source = new ComputerFiles(null, temp.Path);
        var folder = Directory.CreateDirectory(temp.Get("Made")).FullName;
        var before = source.Look(folder)!.Value;
        Assert.IsNotNull(before.Id);
        if (before.Created != default)
        {
            Assert.IsLessThan(60, (DateTime.UtcNow - before.Created).Duration().TotalSeconds);
        }
        else
        {
            // NativeFiles uses the file number alone on Windows. Some Linux disks have no birth time.
            Assert.IsTrue(OperatingSystem.IsWindows() || OperatingSystem.IsLinux());
        }

        // It stays with another name, and when something comes into the folder.
        temp.Write("Made/a.txt", "a");
        Directory.Move(folder, temp.Get("Other"));
        var after = source.Look(temp.Get("Other"))!.Value;
        Assert.AreEqual(before.Id, after.Id);
    }

    [TestMethod]
    public void AFolderThatGetsAnotherName_StaysTheSame()
    {
        using var bench = new FilesBench();
        var letters = bench.Session.Places[0].Known["Letters"];
        bench.App.Run(() => bench.Disk.Rename(letters.Path, bench.Path("Post")));
        bench.PassUntil(() => bench.Names.Contains("Post"));
        Assert.AreSame(letters, bench.Session.Places[0].Known["Post"]);
        Assert.AreEqual("Post", letters.Name);
    }

    [TestMethod]
    public void ASearchThatFindsNothingAnyMore_ShowsNothing()
    {
        using var bench = new FilesBench();
        bench.App.Run(() => bench.View.Filter = bench.View.Filter with { Term = "limits" });
        bench.PassUntil(() => bench.Names is ["limits.json"] && !bench.View.IsSearching, "Nothing was found.");
        bench.App.Run(() =>
        {
            bench.Disk.Remove(bench.Path("Code/data/limits.json"));
            bench.Session.RefreshAll();
        });
        bench.PassUntil(() => bench.Names is [] && !bench.View.IsSearching, "What was found stays.");
    }

    [TestMethod]
    public void AReadingOfTheOldPath_SaysNothingOfTheFolder_ThatHasAnotherName()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var reader = bench.Session.Readers[bench.Pane.OpenFolder!];
        var readings = new List<FolderReading>();
        using var isHeld = new ManualResetEventSlim();
        using var isFree = new ManualResetEventSlim();
        var (from, to) = (bench.Path("Letters"), bench.Path("Post"));
        bench.App.Run(() =>
        {
            reader.Read += readings.Add;
            bench.Disk.OnStep = (step, path) =>
            {
                if (step == "Read" && path == from)
                {
                    isHeld.Set();
                    isFree.Wait();
                }
            };
            reader.Hint();
        });
        bench.PassUntil(() => isHeld.IsSet);
        bench.App.Run(() =>
        {
            bench.Disk.OnStep = null;
            bench.Disk.Rename(from, to);
            bench.Disk.Write("Letters/Foreign.txt", "Of somebody else.");
            reader.Path = to;
        });
        isFree.Set();
        bench.PassUntil(() => readings.Any(static reading => reading.IsComplete));
        Assert.IsFalse(readings.Any(reading => reading.IsComplete && reading.All?.Any(static entry => entry.Name == "Foreign.txt") == true), "What is at the old path counts for the folder.");
    }

    [TestMethod]
    public void AFolderThatIsMadeAgain_IsWatched()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var before = bench.Disk.WatchCount;
        bench.App.Run(() =>
        {
            bench.Disk.Remove(bench.Path("Letters"));
            bench.Disk.Write("Letters/New.txt", "New");
        });
        Assert.AreNotEqual(before, bench.Disk.WatchCount);
        bench.PassUntil(() => bench.Names is ["New.txt"]);
        Assert.AreEqual(before, bench.Disk.WatchCount);
    }

    [TestMethod]
    public void AFolderThatFailsAfterItsFirstFile_IsTriedLessAndLessOften()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var folder = bench.Path("Letters");
        var reader = bench.Session.Readers[bench.Pane.OpenFolder!];
        bench.App.Run(() =>
        {
            bench.Disk.OnStep = (step, path) =>
            {
                if (step == "Look" && path == folder)
                {
                    throw new IOException("This part of the disk is broken.");
                }
            };
            reader.Hint();
        });
        bench.PassUntil(() => reader.Last!.Error is not null);
        var before = reader.ReadCount;
        bench.Pass(60);
        Assert.IsLessThan(10, reader.ReadCount - before);

        // When it is good again, it comes back by itself.
        bench.App.Run(() => bench.Disk.OnStep = null);
        bench.Pass(64);
        bench.PassUntil(() => reader.Last!.Error is null && bench.Names.Length == 3);
    }

    [TestMethod]
    public void AWishThatNobodyWaitsFor_IsForgotten()
    {
        using var bench = new FilesBench();
        FileContents contents = null!;
        bench.App.Run(() =>
        {
            bench.Disk.AddFolder("Many");
            for (var i = 0; i < 3000; i++)
            {
                bench.Disk.AddFile($"Many/{i}.png", 100);
            }
        });
        bench.Open("Many");
        bench.App.Run(() =>
        {
            contents = new FileContents(bench.Source, static _ => true);
            foreach (var entry in bench.View.Items)
            {
                _ = contents.Get(entry, FileContents.SmallSide);
            }

            Assert.IsLessThan(700, contents.Count);
        });
        bench.PassUntil(() => contents.Waiting == 0);
        bench.App.Run(contents.Dispose);
    }

    [TestMethod]
    public void WhatHasNoPicture_TakesRoomToo()
    {
        using var bench = new FilesBench();
        bench.Open("Pictures");
        FileContents contents = null!;
        bench.App.Run(() => contents = new FileContents(bench.Source, static _ => true) { MostBytes = 1 });
        foreach (var name in (string[])["", "Empty", "Letters", "Films"])
        {
            bench.Open(name);
            foreach (var entry in bench.View.Items.ToArray())
            {
                bench.App.Run(() => _ = contents.Get(entry, FileContents.SmallSide));
                bench.PassUntil(() => contents.Waiting == 0);
            }
        }

        Assert.IsLessThanOrEqualTo(1, contents.Count);
        bench.App.Run(contents.Dispose);
    }

    [TestMethod]
    public void APictureThatIsPushedOut_WhileALargerOneIsRead_IsNotCountedTwice()
    {
        using var bench = new FilesBench();
        bench.Open("Pictures");
        var (first, second) = (bench.View.Items[0], bench.View.Items[1]);
        using var isFree = new ManualResetEventSlim();
        FileContents contents = null!;
        bench.App.Run(() =>
        {
            contents = new FileContents(bench.Source, static _ => true) { MostBytes = 1 };
            _ = contents.Get(first, FileContents.SmallSide);
        });
        bench.PassUntil(() => contents.Waiting == 0);
        bench.App.Run(() =>
        {
            bench.Disk.OnStep = (_, path) =>
            {
                if (path == first.Path)
                {
                    isFree.Wait();
                }
            };
            _ = contents.Get(first, FileContents.LargeSide);
            _ = contents.Get(second, FileContents.SmallSide);
        });
        bench.PassUntil(() => contents.Waiting == 1);
        var bytes = contents.Bytes;
        Assert.IsGreaterThan(0, bytes);
        isFree.Set();
        bench.PassUntil(() => contents.Waiting == 0);
        Assert.AreEqual(1, contents.Count);
        Assert.AreEqual(bytes, contents.Bytes);
        bench.App.Run(contents.Dispose);
    }

    /// <summary>A copy, a clipboard and a disk answer when they want, also after the window has gone.</summary>
    [TestMethod]
    public void AWorkThatEndsWithTheWindow_SaysNothingToNobody()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.App.Run(() =>
        {
            var task = bench.Files.Changes.Delete([bench.Path("Letters/Garden.txt")])!;
            Assert.IsTrue(SpinWait.SpinUntil(() => bench.Disk.Look(bench.Path("Letters/Garden.txt")) is null, 10_000));
            Thread.Sleep(50);
            Assert.AreEqual(BackgroundTaskState.Running, task.State);
            bench.App.Window.Close();
        });
        bench.Pass(1);
        Assert.IsNull(bench.Disk.Look(bench.Path("Letters/Garden.txt")));
    }

    [TestMethod]
    public void AWindowThatClosesWhileItStarts_LeavesNoWatch()
    {
        PracticeFiles disk = null!;
        using var isFree = new ManualResetEventSlim();
        using var app = new TestApplication(() =>
        {
            disk = SmallDisk.Create(Application.Current.TimeProvider);
            disk.Gate = isFree;
            return FilesWindow.Create(disk, new Store("""{ "Tabs": [{ "Path": "$" }] }""".Replace("$", PracticeFiles.Root.Replace("\\", "\\\\"))), null, out _);
        });
        app.Advance(TimeSpan.FromMilliseconds(100));
        app.Run(app.Window.Close);
        isFree.Set();
        for (var i = 0; i < 20; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
            Thread.Sleep(5);
        }

        Assert.AreEqual(0, disk.WatchCount);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void NamesThatDifferOnlyInCase_AreTwo_WhereTheDiskSaysSo(bool isCaseSensitive)
    {
        using var bench = new FilesBench(create: time =>
        {
            var disk = new PracticeFiles(time, isCaseSensitive);
            disk.Write("Post/Sea a.txt", "1");
            disk.Write("Post/Land A.txt", "2");
            return disk;
        });
        bench.Open("Post");
        bench.List.Focus();
        bench.App.Turn();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.PressKey(Key.F2);
        bench.App.FinishMotion();
        bench.App.Find(Role.RadioButton, "Replace a text").Click();
        bench.App.Find(Role.TextBox, "Find").Fill("Sea a");
        bench.App.Find(Role.TextBox, "Replace with").Fill("LAND a");
        var rename = bench.App.Find(Role.Dialog).Find(Role.Button, "Rename");
        if (isCaseSensitive)
        {
            bench.PassUntil(() => rename.IsEnabled, "The names are two.");
        }
        else
        {
            bench.Pass(1);
            Assert.IsFalse(rename.IsEnabled);
        }
    }

    [TestMethod]
    public void SettingsThatCouldNotBeWritten_AreWrittenAtTheEnd()
    {
        var store = new Store(null) { IsFull = true };
        using (var bench = new FilesBench(store: store))
        {
            bench.Open("Letters");
            bench.PassUntil(() => store.Tries > 0);
            bench.Pass(2);
            Assert.IsNull(store.Text);
            store.IsFull = false;
            bench.App.Run(bench.App.Window.Close);
            bench.Pass(.1);
        }

        Assert.IsNotNull(store.Text);
        Assert.Contains("Letters", store.Text);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AClosedFolder_IsNotKept(bool isTab)
    {
        using var bench = new FilesBench();
        var closed = OpenAndClose(bench, isTab);
        bench.Pass(1);
        for (var i = 0; i < 10 && closed.IsAlive; i++)
        {
            bench.Pass(.1);
            bench.App.Run(static () =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            });
        }

        Assert.IsFalse(closed.IsAlive, "Something still holds the list of the closed folder.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAndClose(FilesBench bench, bool isTab)
    {
        bench.App.PressKey(isTab ? Key.T : Key.D, KeyModifiers.Control);
        bench.WaitForFiles();
        bench.Open("Letters");
        var pane = new WeakReference(bench.Files.Active);
        bench.App.PressKey(isTab ? Key.W : Key.D, KeyModifiers.Control);
        bench.WaitForFiles();
        return pane;
    }

    private sealed class Store(string? text) : IFilesStore
    {
        public string? Text { get; private set; } = text;

        public bool IsFull { get; set; }

        public int Tries { get; private set; }

        public string? Read() => Text;

        public void Write(string text)
        {
            Tries++;
            Text = IsFull ? throw new IOException("The disk is full.") : text;
        }
    }
}
