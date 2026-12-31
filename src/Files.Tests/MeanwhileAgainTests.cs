// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using static Files.Tests.MeanwhileTests;

namespace Files.Tests;

/// <summary>What another program does during a work, and what a second try, an undo that stops and several works at once make of the files.</summary>
[TestClass]
public sealed class MeanwhileAgainTests
{
    [TestMethod]
    public void AMove_KeepsTheSource_WhenTheCopyHasAnotherContent()
    {
        using var bench = CreateWithStick().With("a/one=old", "a/two=2");
        On(bench, "Rename", path => path == bench.Get("a"), _ =>
        {
            var date = bench.Source.Look(bench.Get("usb/a/one"))!.Value.Modified;
            bench.Disk.Write("usb/a/one", "NEW");
            bench.Disk.SetNode("usb/a/one", modified: date);
        });
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "still at its old place");
        AssertHas(bench, "a/one=old", "a/two=2");
    }

    [TestMethod]
    public void ACopyThatHasNotBegun_DeletesNothing()
    {
        using var bench = CreateWithStick().With("a/one=1");
        string? foreign = null;
        On(bench, "CopyFile", static _ => true, _ =>
        {
            foreign = $"usb/{bench.Disk.GetNames("usb").Single()}/one";
            bench.Disk.Write(foreign, "of another program");
            throw new IOException("The disk is tired.");
        });
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: false).Run, "could not be deleted");
        Assert.AreEqual("of another program", bench.TryRead(foreign!));
    }

    [TestMethod]
    public void ACopyThatSomebodyReplaces_IsNotDeleted()
    {
        using var bench = CreateWithStick().With("a=1234567890");
        var (parts, foreign) = (0, "");
        bench.Disk.OnStep = (step, path) =>
        {
            parts += step == "CopyPart" ? 1 : 0;
            if (step == "Look" && parts == 4 && path.Contains("usb", StringComparison.Ordinal) && FileNames.IsPart(Path.GetFileName(path)))
            {
                (parts, foreign) = (0, path);
                bench.Disk.Remove(path);
                bench.Disk.Write(path, "of another program");
            }
        };
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: false).Run, "could not be deleted");
        Assert.AreEqual("of another program", bench.TryRead($"usb/{Path.GetFileName(foreign)}"));
    }

    [TestMethod]
    public void ADeleteForGood_KnowsAFileWithTheNumberOfTheLastOne()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb").HasTrash = false;
        bench.With("usb/a=1");
        bench.OnDelete = _ =>
        {
            var stamp = bench.Source.Look(bench.Get("usb/a"))!.Value;
            bench.Disk.Remove("usb/a");
            bench.Disk.NextNumber = (ulong)stamp.Number.File;
            Thread.Sleep(2);
            bench.Disk.Write("usb/a", "2");
            bench.Disk.SetNode("usb/a", modified: stamp.Modified);
            Assert.AreEqual(stamp.Number, bench.Source.Look(bench.Get("usb/a"))!.Value.Number);
            return true;
        };
        bench.Fail(new FileRemoval([bench.Get("usb/a")]).Run, "has changed since the question");
        bench.AssertAll("usb/a=2");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WhatReplacesAFile_IsTheOneOfTheQuestion(bool hasTrash)
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb").HasTrash = hasTrash;
        bench.With("usb/a=new", "usb/c/a=old");
        bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.Replace, false);
        bench.OnDelete = _ =>
        {
            Change("");
            return true;
        };
        if (hasTrash)
        {
            On(bench, "MoveToTrash", static _ => true, Change);
        }

        bench.Fail(bench.CreateTransfer("usb/a", "usb/c", isMove: true).Run, "a is another file now");
        bench.AssertAll("usb/a=foreign", "usb/c/a=old");

        void Change(string path)
        {
            bench.Disk.Remove("usb/a");
            bench.Disk.Write("usb/a", "foreign");
        }
    }

    [TestMethod]
    public void ARenameWithTwoNames_LeavesWhatSomebodyPutsThere()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows can always refuse a name.");
            return;
        }

        using (var bench = WorkBench.Create(isReal: true).With("a=1"))
        {
            NativeFiles.RenameInSteps(bench.Get("a"), bench.Get("b"), canLink: true, () =>
            {
                File.Delete(bench.Get("a"));
                bench.With("a=foreign");
            });
            bench.AssertAll("a=foreign", "b=1");
        }

        if (Environment.IsPrivilegedProcess)
        {
            // Nothing stops the administrator from changing a folder.
            return;
        }

        using (var bench = WorkBench.Create(isReal: true).With("in/a=1"))
        {
            Assert.Throws<UnauthorizedAccessException>(() => NativeFiles.RenameInSteps(bench.Get("in/a"), bench.Get("b"), canLink: true, () =>
            {
                SetWritable(bench.Get("in"), false);
                File.Delete(bench.Get("b"));
                bench.With("b=foreign");
            }));
            SetWritable(bench.Get("in"), true);
            bench.AssertAll("b=foreign", "in/a=1");
        }
    }

    [TestMethod]
    public void AfterACancel_TheUserHearsOfAFolderThatHasGoneInPart()
    {
        using var bench = CreateWithStick().With("a/one=1", "a/two=2", "b=3");
        var count = 0;
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Delete" && ++count > 1)
            {
                bench.Cancel.Cancel();
                throw new IOException("The disk is tired.");
            }
        };
        bench.Fail(bench.CreateTransfer("a b", "usb", isMove: true).Run, "a part of it is still at its old place");
        AssertHas(bench, "b=3", "usb/a/one=1", "usb/a/two=2");
    }

    [TestMethod]
    public void AHiddenName_IsAlwaysTold()
    {
        using var bench = CreateWithStick().With("x=1", "y=2", "z=3", "v=4", "a=5");
        foreach (var name in (string[])["x", "y", "z", "v"])
        {
            bench.Disk.SetNode(name, isUnreadable: true);
        }

        var aside = "";
        On(bench, "Look", static path => !path.Contains("usb", StringComparison.Ordinal) && FileNames.IsPart(Path.GetFileName(path)), path =>
        {
            aside = Path.GetFileName(path);
            bench.Disk.Write(path, "changed");
            bench.Disk.Write("a", "occupied");
        });
        bench.Fail(bench.CreateTransfer("x y z v a", "usb", isMove: true).Run, "and is called .files-");
        Assert.AreEqual("changed", bench.TryRead(aside));
        Assert.AreEqual("occupied", bench.TryRead("a"));
    }

    [TestMethod]
    public void AMoveToAnotherDisk_TakesTheFileOfTheQuestion()
    {
        using var bench = CreateWithStick().With("a=1", "usb/a=there");
        bench.OnConflict = _ =>
        {
            bench.Disk.Remove("a");
            bench.Disk.Write("a", "foreign");
            return new ConflictAnswer(ConflictChoice.KeepBoth, false);
        };
        var transfer = bench.CreateTransfer("a", "usb", isMove: true);
        bench.Fail(transfer.Run, "a is another file now");
        bench.AssertAll("a=foreign", "usb/a=there");

        // Who tries again means the one that is there now.
        bench.Do(transfer.Run);
        bench.AssertAll("usb/a 2=foreign", "usb/a=there");
    }

    [TestMethod]
    public void ADelete_FollowsTheLastRenameToAName()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var count = 0;
        using var gate = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Rename" && ++count == 1)
            {
                gate.Wait();
                throw new IOException("The disk is tired.");
            }
        };
        BackgroundTask delete = null!;
        bench.App.Run(() =>
        {
            _ = bench.Files.Changes.Rename(bench.Path("Letters/Garden.txt"), "X.txt");
            _ = bench.Files.Changes.Rename(bench.Path("Letters/To the school.txt"), "X.txt");
            delete = bench.Files.Changes.Delete([bench.Path("Letters/X.txt")]);
        });
        gate.Set();
        bench.PassUntil(() => delete.State != BackgroundTaskState.Running);
        Assert.AreEqual("X.txt", bench.Disk.Trash.Single());
        CollectionAssert.IsSubsetOf((string[])["Garden.txt"], bench.Disk.GetNames("Letters").ToArray());
    }

    [TestMethod]
    public void ARenameThatIsTriedAgain_IsNotRunBesideAnotherWork()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var from = bench.Path("Letters/Garden.txt");
        OnStep(bench, "Rename", static () => throw new IOException("The disk is tired."));
        BackgroundTask rename = null!, delete = null!;
        bench.App.Run(() => rename = bench.Files.Changes.Rename(from, "New.txt"));
        bench.PassUntil(() => rename.State == BackgroundTaskState.Failed);
        using var gate = new ManualResetEventSlim();
        using var isHeld = new ManualResetEventSlim();
        OnStep(bench, "Rename", () =>
        {
            isHeld.Set();
            gate.Wait();
        });
        bench.App.Run(rename.TryAgain);
        bench.PassUntil(() => isHeld.IsSet);
        bench.App.Run(() => delete = bench.Files.Changes.Delete([from]));
        bench.Pass(.5);
        Assert.IsEmpty(bench.Disk.Trash);
        gate.Set();
        bench.PassUntil(() => delete.State != BackgroundTaskState.Running && rename.State != BackgroundTaskState.Running);
        Assert.AreEqual(BackgroundTaskState.Done, rename.State);
        CollectionAssert.IsSubsetOf((string[])["New.txt"], bench.Disk.GetNames("Letters").ToArray());
    }

    [TestMethod]
    public void AWorkThatWaits_KeepsItsFiles()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        using var gate = new ManualResetEventSlim();
        OnStep(bench, "CreateFolder", gate.Wait);
        string[] paths = [bench.Path("Letters/Garden.txt")];
        BackgroundTask delete = null!;
        bench.App.Run(() =>
        {
            _ = bench.Files.Changes.CreateFolder(bench.Path("Letters"));
            delete = bench.Files.Changes.Delete(paths);
            paths[0] = bench.Path("Letters/To the school.txt");
        });
        gate.Set();
        bench.PassUntil(() => delete.State != BackgroundTaskState.Running);
        Assert.AreEqual("Garden.txt", bench.Disk.Trash.Single());
    }

    [TestMethod]
    public void AWorkThatCannotStart_LeavesNothing()
    {
        using var bench = new FilesBench();
        bench.App.Run(() =>
        {
            var changes = new FileChanges(bench.Source, new TextBlock("In no window"), static _ => throw new NotSupportedException());
            Assert.Throws<InvalidOperationException>(() => changes.Rename(bench.Path("Letters/Garden.txt"), "New.txt"));
            Assert.IsNull(changes.UndoName);
        });
    }

    [TestMethod]
    public void WorksThatWait_KeepTheirOrder()
    {
        const int Count = 24;
        using var bench = new FilesBench();
        bench.App.Run(() =>
        {
            for (var i = 0; i < Count; i++)
            {
                bench.Disk.Write($"Many/{i}", "1");
            }
        });
        using var gate = new ManualResetEventSlim();
        OnStep(bench, "CreateFolder", gate.Wait);
        var tasks = new List<BackgroundTask>();
        bench.App.Run(() =>
        {
            _ = bench.Files.Changes.CreateFolder(bench.Path("Many"));
            for (var i = 0; i < Count; i++)
            {
                tasks.Add(bench.Files.Changes.Delete([bench.Path($"Many/{i}")]));
            }

            // One that ends early lets nobody pass.
            tasks[3].Cancel();
        });
        bench.Pass(.3);
        gate.Set();
        bench.PassUntil(() => tasks.TrueForAll(static task => task.State is BackgroundTaskState.Done or BackgroundTaskState.Canceled));
        Assert.AreEqual(string.Join(' ', Enumerable.Range(0, Count).Where(static i => i != 3)), string.Join(' ', bench.Disk.Trash));
    }

    [TestMethod]
    public void AnUndo_LooksAtTheFolderBeforeEachStep()
    {
        using var bench = WorkBench.Create(isReal: false).With("src/x=1", "src/y=2", "dest/");
        var run = bench.Move("src/x src/y", "dest");
        var isFirstDone = false;
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Rename")
            {
                isFirstDone = true;
            }
            else if (isFirstDone)
            {
                bench.Disk.OnStep = null;
                bench.Disk.Move("src", "aside");
                bench.Disk.AddFolder("src");
            }
        };
        bench.Fail(new UndoEntry("It", run.Steps).Run, "The folder with x is not there any more");
        bench.AssertAll("aside/y=2", "dest/x=1", "src/");
    }

    [TestMethod]
    [DataRow("c")]
    [DataRow("usb")]
    public void AnUndoOfFoldersThatCameTogether_GoesOnAfterAnError(string folder)
    {
        using var bench = CreateWithStick().With("a/x=1", "a/in/y=2", $"{folder}/a/z=3", $"{folder}/a/in/w=4");
        var before = bench.GetAll();
        bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.PutTogether, false);
        var run = bench.Move("a", folder);
        var after = bench.GetAll();

        // From another disk the second name is the one of the file that goes. When it fails, the file is at both places, and the user has read this.
        for (var at = 1; at <= (folder == "usb" ? 1 : 2); at++)
        {
            var count = 0;
            var entry = new UndoEntry("It", run.Steps);
            FailSteps(bench, step => step == "Rename" && ++count == at);
            bench.Fail(entry.Run, "The disk is tired.");
            bench.Disk.OnStep = null;
            bench.Do(entry.Run);
            bench.AssertAll(before);
            run = bench.Move("a", folder);
            bench.AssertAll(after);
        }
    }

    [TestMethod]
    public void WhoSkipsAFile_CanStillUndo()
    {
        using var bench = CreateWithStick().With("a=1");
        var run = bench.Move("a", "usb");
        On(bench, "CopyFile", static _ => true, _ => bench.Disk.Write("a", "other"));
        bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.Skip, false);
        bench.Fail(new UndoEntry("It", run.Steps).Run, "a stays, so this is not undone");
        Assert.HasCount(1, run.Steps);
        bench.AssertAll("a=other", "usb/a=1");
        bench.Disk.Remove("a");
        bench.Undo(run);
        bench.AssertAll("a=1", "usb/");
    }

    [TestMethod]
    public void AnUndoThatFailsTwiceInACircle_TellsEachHiddenName()
    {
        for (var first = 1; first <= 4; first++)
        {
            for (var second = first + 1; second <= 8; second++)
            {
                using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2", "c=3");
                var before = bench.GetAll();
                var run = bench.Do(new FileRenames([(bench.Get("a"), "b"), (bench.Get("b"), "c"), (bench.Get("c"), "a")]).Run);
                var count = 0;
                FailSteps(bench, step => step == "Rename" && ++count is var now && (now == first || now == second));
                var entry = new UndoEntry("It", run.Steps);
                var (_, error) = bench.Try(entry.Run);
                Assert.IsNotNull(error);
                foreach (var hidden in bench.Disk.GetNames("").Where(static name => FileNames.IsPart(name)))
                {
                    Assert.Contains(hidden, error.Message, $"{first}, {second}");
                }

                bench.Disk.OnStep = null;
                bench.Do(entry.Run);
                bench.AssertAll(before);
            }
        }
    }

    [TestMethod]
    public void WhatTheUserKeeps_StaysAfterAnotherTry()
    {
        using var bench = WorkBench.Create(isReal: false).With("a=1");
        var usb = bench.Disk.AddDisk("usb");
        usb.HasTrash = false;
        bench.With("usb/b=2");
        var removal = new FileRemoval([bench.Get("usb/b"), bench.Get("a")]);
        bench.OnDelete = static _ => false;
        bench.Disk.OnStep = (step, path) =>
        {
            if (step == "GetNumbersAround" && !path.Contains("usb", StringComparison.Ordinal))
            {
                throw new IOException("The disk is tired.");
            }
        };
        bench.Fail(removal.Run, "The disk is tired.");
        bench.Disk.OnStep = null;
        usb.HasTrash = true;
        bench.Do(removal.Run);
        bench.AssertAll("usb/b=2");
    }

    private static void SetWritable(string path, bool isWritable)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute | (isWritable ? UnixFileMode.UserWrite : 0));
        }
    }

    /// <summary>Does something once, in the moment before a step.</summary>
    private static void OnStep(FilesBench bench, string step, Action action) => bench.Disk.OnStep = (now, _) =>
    {
        if (now == step)
        {
            bench.Disk.OnStep = null;
            action();
        }
    };
}
