// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>What another program does in the worst moment of a work: no file of the user goes, and none of somebody else.</summary>
[TestClass]
public sealed class MeanwhileTests
{
    [TestMethod]
    public void AMove_KeepsTheSource_WhenAPartOfTheCopyHasGone()
    {
        using var bench = CreateWithStick().With("a/one=1", "a/two=2");
        OnPublish(bench, part => bench.Disk.Remove($"{part}/one"));
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "still at its old place");
        AssertHas(bench, "a/one=1", "a/two=2");
    }

    [TestMethod]
    public void AMove_KeepsAFile_ThatWasWrittenWithTheSameDateAndSize()
    {
        using var bench = CreateWithStick().With("a/one=old", "a/two=2");
        OnPublish(bench, _ =>
        {
            var date = bench.Source.Look(bench.Get("a/one"))!.Value.Modified;
            bench.Disk.Write("a/one", "NEW");
            bench.Disk.SetNode("a/one", modified: date);
        });
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "still at its old place");
        AssertHas(bench, "a/one=NEW", "a/two=2");
    }

    [TestMethod]
    public void AMove_KeepsAFile_ThatAProgramStillWrites()
    {
        // It has the file open, so another name does not stop it.
        using var bench = CreateWithStick().With("a/one=old", "a/two=2");
        On(bench, "OpenRead", static path => path.EndsWith("/one", StringComparison.Ordinal) && FileNames.IsPart(Path.GetFileName(Path.GetDirectoryName(path))) && !path.Contains("usb", StringComparison.Ordinal), path => bench.Disk.Write(path, "longer"));
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "still at its old place");
        AssertHas(bench, "a/one=longer", "a/two=2");
    }

    [TestMethod]
    [DataRow("a", "old", "x")]
    [DataRow("a/in", "safe", "y")]
    public void AMove_DoesNotDeleteThroughALink_ThatHasComeMeanwhile(string folder, string other, string file)
    {
        using var bench = CreateWithStick().With("a/x=1", "a/in/y=2");
        OnPublish(bench, _ =>
        {
            bench.Disk.Move(folder, other);
            bench.Disk.AddLink(folder, other);
        });
        bench.Fail(bench.CreateTransfer("a", "usb", isMove: true).Run, "still at its old place");
        Assert.IsNotNull(bench.TryRead($"{other}/{file}"));
    }

    [TestMethod]
    public void AfterAnError_NobodyDeletesAFileOfSomebodyElse()
    {
        using var bench = CreateWithStick().With("a=1234567890");
        var count = 0;
        string? part = null;
        bench.Disk.OnStep = (step, path) =>
        {
            if (step == "CopyPart" && ++count == 3)
            {
                part = $"usb/{bench.Disk.GetNames("usb").Single()}";
                bench.Disk.Remove(part);
                bench.Disk.Write(part, "of another program");
                throw new IOException("There is no room on this disk any more.");
            }
        };
        var run = bench.Fail(bench.CreateTransfer("a", "usb", isMove: false).Run, "could not be deleted");
        Assert.IsTrue(run.HasLeftovers);
        Assert.AreEqual("of another program", bench.TryRead(part!));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void FoldersThatComeTogether_AreThoseOfTheQuestion(bool isSource)
    {
        using var bench = CreateWithStick().With("a/x=1", "c/a/y=2", "other/z=3");
        bench.OnConflict = _ =>
        {
            var folder = isSource ? "a" : "c/a";
            bench.Disk.Move(folder, "aside");
            bench.Disk.AddLink(folder, "other");
            return new ConflictAnswer(ConflictChoice.PutTogether, false);
        };
        bench.Fail(bench.CreateTransfer("a", "c", isMove: true).Run, "is another folder now");
        Assert.AreEqual("z=3", string.Join(' ', bench.GetAll("other")));
    }

    [TestMethod]
    public void ADeleteForGood_TakesOnlyWhatWasThereAtTheQuestion()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb").HasTrash = false;
        bench.With("usb/a/one=1", "usb/a/in/two=2");
        var removal = new FileRemoval([bench.Get("usb/a")]);
        bench.OnDelete = _ =>
        {
            bench.Disk.Write("usb/a/in/new", "3");
            return true;
        };
        var run = bench.Fail(removal.Run, "has changed since the question");
        Assert.IsEmpty(run.Steps);
        bench.AssertAll("usb/a/in/new=3", "usb/a/in/two=2", "usb/a/one=1");

        // One that comes even later stays, with all that is not gone by then.
        bench.OnDelete = static _ => true;
        On(bench, "Delete", static _ => true, _ => bench.Disk.Write("usb/a/in/newer", "4"));
        bench.Fail(removal.Run, "Something has come into in");
        bench.AssertAll("usb/a/in/newer=4", "usb/a/one=1");
    }

    [TestMethod]
    public void AnotherTry_DeletesNothingNew()
    {
        using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2");
        var removal = new FileRemoval([bench.Get("a"), bench.Get("b")]);
        bench.Disk.OnStep = (step, path) =>
        {
            if (step == "MoveToTrash" && path.EndsWith('b'))
            {
                throw new IOException("The trash is tired.");
            }
        };
        bench.OnDelete = static _ => throw new IOException("Nobody answers.");
        bench.Fail(removal.Run, "Nobody answers.");
        bench.Disk.OnStep = null;
        bench.With("a=new");
        bench.Do(removal.Run);
        bench.AssertAll("a=new");

        // Also not when it is the one that has failed.
        removal = new FileRemoval([bench.Get("a")]);
        FailSteps(bench, static step => step == "MoveToTrash");
        bench.Fail(removal.Run, "Nobody answers.");
        bench.Disk.OnStep = null;
        bench.Disk.Remove("a");
        bench.With("a=other");
        bench.Fail(removal.Run, "has changed meanwhile");
        bench.AssertAll("a=other");
    }

    [TestMethod]
    public void AnUndoOfACopy_KeepsAFile_ThatChangesDuringItsChecks()
    {
        using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2", "c/");
        var run = bench.Copy("a b", "c");
        On(bench, "Look", path => path == bench.Get("c/a"), _ => bench.Disk.Write("c/b", "changed"));
        bench.Fail(new UndoEntry("It", run.Steps).Run, "b has changed");
        Assert.AreEqual("changed", bench.TryRead("c/b"));
        Assert.IsEmpty(bench.Disk.Trash);
    }

    [TestMethod]
    public void AnUndo_GoesOnlyIntoTheFolderOfBefore()
    {
        foreach (var isLink in (bool[])[true, false])
        {
            using var bench = WorkBench.Create(isReal: false).With("src/x=1", "dest/", "other/");
            var run = bench.Move("src/x", "dest");
            bench.Disk.Remove("src");
            bench.With(isLink ? "src->other" : "src/");
            bench.Fail(new UndoEntry("It", run.Steps).Run, "is not there any more. Nothing was undone.");
            Assert.AreEqual("1", bench.TryRead("dest/x"));
        }
    }

    [TestMethod]
    public void WhoKeepsTheCopy_CanStillUndo()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb").HasTrash = false;
        bench.With("a=1");
        var run = bench.Copy("a", "usb");
        bench.OnDelete = static _ => false;
        bench.Fail(new UndoEntry("It", run.Steps).Run, "a stays, so this is not undone");
        Assert.HasCount(1, run.Steps);
        bench.OnDelete = static _ => true;
        bench.Undo(run);
        bench.AssertAll("a=1", "usb/");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACancelNearTheEnd_LeavesTheSource(bool isMove)
    {
        using (var bench = CreateWithStick().With("a/one=1", "a/two=2"))
        {
            var before = bench.GetAll();
            On(bench, "FinishFolder", static _ => true, _ => bench.Cancel.Cancel());
            var (run, error) = bench.Try(bench.CreateTransfer("a", "usb", isMove).Run);
            Assert.IsInstanceOfType<OperationCanceledException>(error);
            Assert.IsEmpty(run.Steps);
            bench.AssertAll(before);
        }

        if (isMove)
        {
            // The copy has its name, and is compared for the last time.
            using var bench = CreateWithStick().With("a/one=1", "a/two=2");
            OnPublish(bench, _ => bench.Cancel.Cancel());
            var run = bench.Fail(bench.CreateTransfer("a", "usb", isMove).Run, "the move was canceled before its end");
            bench.AssertAll("a/one=1", "a/two=2", "usb/a/one=1", "usb/a/two=2");
            bench.Undo(run);
            bench.AssertAll("a/one=1", "a/two=2", "usb/");
        }
    }

    [TestMethod]
    public void ADiskInAFolder_StaysWhenTwoFoldersComeTogether()
    {
        using var bench = WorkBench.Create(isReal: false).With("a/x=1", "c/a/disk/");
        bench.Disk.AddDisk("a/disk");
        bench.With("a/disk/y=2");
        bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.PutTogether, false);
        bench.Fail(bench.CreateTransfer("a", "c", isMove: true).Run, "is a disk of its own");
        bench.AssertAll("a/disk/y=2", "c/a/disk/", "c/a/x=1");
    }

    [TestMethod]
    public void ANameThatIsStuck_IsTold_AndCanComeBack()
    {
        // Another letter goes over a hidden name, and then neither the new nor the old name is possible.
        foreach (var isBatch in (bool[])[true, false])
        {
            using var bench = WorkBench.Create(isReal: false);
            bench.Disk.AddDisk("usb", isCaseSensitive: false);
            bench.With("usb/a=1");
            var count = 0;
            FailSteps(bench, step => step == "Rename" && ++count > 1);
            var run = bench.Fail(isBatch ? new FileRenames([(bench.Get("usb/a"), "A")]).Run : run => FileSteps.Rename(run, bench.Get("usb/a"), "A"), ".part now");
            bench.Disk.OnStep = null;
            Assert.IsTrue(FileNames.IsPart(bench.Disk.GetNames("usb").Single()));
            bench.Undo(run);
            Assert.AreEqual("a", bench.Disk.GetNames("usb").Single());
        }
    }

    [TestMethod]
    public void AnUndoThatStopsInACircle_LeavesNoHiddenName()
    {
        for (var at = 1; at <= 4; at++)
        {
            using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2", "c=3");
            var before = bench.GetAll();
            var run = bench.Do(new FileRenames([(bench.Get("a"), "b"), (bench.Get("b"), "c"), (bench.Get("c"), "a")]).Run);
            var after = bench.GetAll();
            var count = 0;
            FailSteps(bench, step => step == "Rename" && ++count == at);
            bench.Fail(new UndoEntry("It", run.Steps).Run, "The disk is tired.");
            bench.AssertAll(after);
            bench.Undo(run);
            bench.AssertAll(before);
        }
    }

    [TestMethod]
    public void NamesThatGoBack_LeaveAFileOfSomebodyElse()
    {
        using var bench = WorkBench.Create(isReal: false).With("a=1", "b=2");
        var count = 0;
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Rename" && ++count == 2)
            {
                bench.Disk.Remove("x");
                bench.Disk.Write("x", "foreign");
                throw new IOException("The disk is tired.");
            }
        };
        bench.Fail(new FileRenames([(bench.Get("a"), "x"), (bench.Get("b"), "y")]).Run, "x is another file now");
        bench.AssertAll("b=2", "x=foreign");
    }

    [TestMethod]
    public void AnUndoFromADiskWithOtherRules_GivesTheNamesOfBefore()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb", isCaseSensitive: false).IsStrict = true;
        bench.With("a/letter=1", "a/LETTER=2", "a/12:30/one?=3");
        bench.OnName = static possible => possible;
        var before = bench.GetAll();
        var run = bench.Move("a", "usb");
        CollectionAssert.IsSubsetOf((string[])["usb/a/12_30/one_=3"], bench.GetAll());
        bench.Undo(run);
        bench.AssertAll(before);
    }

    [TestMethod]
    public void AFolderThatNobodyMayChange_LeavesNoPart()
    {
        using var bench = CreateWithStick().With("a/one=1");
        bench.Disk.SetNode("a", marks: FileMarks.ReadOnly);
        On(bench, "FinishFolder", static _ => true, _ => bench.Cancel.Cancel());
        Assert.IsInstanceOfType<OperationCanceledException>(bench.Try(bench.CreateTransfer("a", "usb", isMove: false).Run).Error);
        bench.AssertAll("a/one=1", "usb/");

        if (!OperatingSystem.IsWindows())
        {
            using var real = WorkBench.Create(isReal: true).With("a/", "b/one=1");
            File.SetUnixFileMode(real.Get("a"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
            real.Source.FinishFolder(real.Get("a"), real.Get("b"));
            Assert.AreEqual(UnixFileMode.None, File.GetUnixFileMode(real.Get("b")) & UnixFileMode.UserWrite);
            real.Source.MakeWritable(real.Get("b"));
            real.Source.Delete(real.Get("b/one"), FileKind.File);
            real.AssertAll("a/", "b/");
        }
    }

    [TestMethod]
    public void ALinkThatChangesWhileItIsCopied_IsLeftOut()
    {
        using var bench = WorkBench.Create(isReal: false).With("a/one=1", "a/way->a", "c/");
        On(bench, "Look", path => path.EndsWith("/way", StringComparison.Ordinal) && path.Contains(".part", StringComparison.Ordinal), _ =>
        {
            bench.Disk.Remove("a/way");
            bench.Disk.AddLink("a/way", "c");
        });
        var run = bench.Copy("a", "c");
        Assert.Contains("way was left out", string.Join(' ', run.Notes));
        Assert.AreEqual("a/one=1", string.Join(' ', bench.GetAll("c")));
    }

    [TestMethod]
    public void AFileWithoutANumber_GetsAnotherLetter_AndComesBack()
    {
        using var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb", isCaseSensitive: false).HasNumbers = false;
        bench.With("usb/a=");
        var run = bench.Rename("usb/a", "A");
        Assert.AreEqual("A", bench.Disk.GetNames("usb").Single());
        bench.Undo(run);
        Assert.AreEqual("a", bench.Disk.GetNames("usb").Single());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ARenameOnADiskThatCannotRefuse_ReplacesNothing(bool canLink)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows can always refuse a name.");
            return;
        }

        using var bench = WorkBench.Create(isReal: true).With("a=1", "b=2", "folder/x=3", "empty/", "way->a");
        var before = bench.GetAll();
        foreach (var from in (string[])["a", "folder", "way"])
        {
            foreach (var to in ((string[])["b", "empty", "folder", "way"]).Where(to => to != from))
            {
                var error = Assert.Throws<FileException>(() => NativeFiles.RenameInSteps(bench.Get(from), bench.Get(to), canLink));
                Assert.AreEqual(FileError.NameTaken, error.Error);
            }

            var last = bench.Source.Look(bench.Get(from))!.Value;
            NativeFiles.RenameInSteps(bench.Get(from), bench.Get("new"), canLink);
            Assert.IsNull(bench.Source.Look(bench.Get(from)));
            Assert.IsTrue(bench.Source.Look(bench.Get("new"))!.Value.IsSame(last));
            NativeFiles.RenameInSteps(bench.Get("new"), bench.Get(from), canLink);
            bench.AssertAll(before);
        }

        // A folder cannot go into itself, and nothing is left of the try.
        Assert.Throws<IOException>(() => NativeFiles.RenameInSteps(bench.Get("folder"), bench.Get("folder/new"), canLink));
        bench.AssertAll(before);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ManyProgramsThatWantOneName_LoseNoFile(bool canLink)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows can always refuse a name.");
            return;
        }

        const int Count = 8;
        using var bench = WorkBench.Create(isReal: true);
        for (var round = 0; round < 20; round++)
        {
            bench.With([.. Enumerable.Range(0, Count).Select(i => $"{round}/{i}={i}")]);
            var done = 0;
            Parallel.For(0, Count, i =>
            {
                try
                {
                    NativeFiles.RenameInSteps(bench.Get($"{round}/{i}"), bench.Get($"{round}/new"), canLink);
                    Interlocked.Increment(ref done);
                }
                catch (FileException exception) when (exception.Error == FileError.NameTaken)
                {
                }
            });
            Assert.AreEqual(1, done);
            Assert.AreEqual("01234567", string.Concat(bench.GetAll($"{round}").Select(static file => file[^1]).Order()));
        }
    }

    [TestMethod]
    public void ADeleteDuringARename_TakesTheFileThatTheUserMeans()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        using var gate = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Rename")
            {
                gate.Wait();
            }
        };
        var (from, to) = (bench.Path("Letters/Garden.txt"), bench.Path("Letters/To the school.txt"));
        BackgroundTask delete = null!;
        bench.App.Run(() =>
        {
            _ = bench.Files.Changes.Rename(from, "To the school.txt");
            delete = bench.Files.Changes.Delete([to]);
        });
        bench.Pass(.2);
        gate.Set();
        bench.PassUntil(() => delete.State != BackgroundTaskState.Running);
        Assert.AreEqual("Garden.txt", bench.Disk.Trash.Single());
        Assert.Contains("To the school.txt", bench.Disk.GetNames("Letters"));
    }

    [TestMethod]
    public void DeleteInTheTree_IsForTheFolderWithTheKeyboard()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.ShowTree();
        bench.App.Find(XenoAtom.UI.Accessibility.Role.TreeItem, "Letters").Click();
        bench.WaitForFiles();
        bench.App.PressKey(Key.Down, KeyModifiers.Control);
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.Disk.Trash.Count > 0);
        Assert.AreEqual("Letters", bench.Pane.Current!.Name);
        Assert.AreEqual("Pictures", bench.Disk.Trash.Single());
    }

    internal static WorkBench CreateWithStick()
    {
        var bench = WorkBench.Create(isReal: false);
        bench.Disk.AddDisk("usb");
        return bench;
    }

    /// <summary>Does something once, in the moment before a step.</summary>
    internal static void On(WorkBench bench, string step, Func<string, bool> isPath, Action<string> action)
        => bench.Disk.OnStep = (now, path) =>
        {
            if (now == step && isPath(path))
            {
                bench.Disk.OnStep = null;
                action(path);
            }
        };

    internal static void FailSteps(WorkBench bench, Func<string, bool> fails)
        => bench.Disk.OnStep = (step, _) =>
        {
            if (fails(step))
            {
                throw new IOException("The disk is tired.");
            }
        };

    /// <summary>Does something when the copy is complete, and before it gets its name.</summary>
    internal static void OnPublish(WorkBench bench, Action<string> action)
        => On(bench, "Rename", static path => path.Contains("usb", StringComparison.Ordinal) && FileNames.IsPart(Path.GetFileName(path)), action);

    internal static void AssertHas(WorkBench bench, params string[] files) => CollectionAssert.IsSubsetOf(files, bench.GetAll());
}
