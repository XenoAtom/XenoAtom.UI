// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;

namespace Files.Tests;

/// <summary>What changes files, on a disk that is only played and on this computer.</summary>
[TestClass]
public sealed class WorkTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACopy_HasAll_AndUndoPutsItIntoTheTrash(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a/b/one.txt=1", "a/two.txt=2", "a/empty/", "a/link->a/two.txt", "c/");
        var before = bench.GetAll();
        var date = bench.Source.Look(bench.Get("a/two.txt"))!.Value.Modified;
        var run = bench.Copy("a", "c");
        bench.AssertAll("a/b/one.txt=1", "a/empty/", "a/link->", "a/two.txt=2", "c/a/b/one.txt=1", "c/a/empty/", "c/a/link->", "c/a/two.txt=2");
        Assert.AreEqual(date, bench.Source.Look(bench.Get("c/a/two.txt"))!.Value.Modified);
        Assert.AreEqual(bench.Get("c/a"), run.Placed.Single());
        bench.Undo(run);
        bench.AssertAll(before);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACopyIntoItsOwnFolder_GetsAnotherName(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a.txt=1", "b/c=2", ".hidden=3");
        bench.Copy("a.txt b .hidden", "");
        bench.Copy("a.txt", "");
        bench.AssertAll("a.txt=1", "a 2.txt=1", "a 3.txt=1", "b/c=2", "b 2/c=2", ".hidden=3", ".hidden 2=3");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMove_KeepsTheFile_AndUndoMovesItBack(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a/b/one.txt=1", "two.txt=2", "c/");
        var before = bench.GetAll();
        var number = bench.Source.Look(bench.Get("two.txt"))!.Value.Number;
        var run = bench.Move("a two.txt", "c");
        bench.AssertAll("c/a/b/one.txt=1", "c/two.txt=2");
        Assert.AreEqual(number, bench.Source.Look(bench.Get("c/two.txt"))!.Value.Number);
        bench.Undo(run);
        bench.AssertAll(before);
        Assert.IsEmpty(bench.Move("a", "").Steps, "It is there already.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatIsInAnotherOneOfThem_GoesWithIt(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a/b/one.txt=1", "c/");
        bench.Move("a a/b a/b/one.txt", "c");
        bench.AssertAll("c/a/b/one.txt=1");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFolder_DoesNotGoIntoItself_AlsoNotThroughALink(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a/b/one.txt=1", "way->a/b");
        var before = bench.GetAll();
        foreach (var target in (string[])["a", "a/b", "way"])
        {
            foreach (var isMove in (bool[])[true, false])
            {
                bench.Fail(bench.CreateTransfer("a", target, isMove).Run, "cannot go into itself");
            }
        }

        bench.AssertAll(before);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NothingIsReplacedWithoutAQuestion(bool isReal)
    {
        foreach (var isMove in (bool[])[true, false])
        {
            using var bench = WorkBench.Create(isReal).With("a.txt=new", "c/a.txt=old");
            string[] rest = isMove ? [] : ["a.txt=new"];

            var asked = 0;
            bench.OnConflict = conflict =>
            {
                asked++;
                Assert.IsTrue(conflict is { CanReplace: true, HasMore: false, New.Size: 3, Old.Size: 3 });
                return new ConflictAnswer(ConflictChoice.Skip, false);
            };
            Assert.IsEmpty(bench.Do(bench.CreateTransfer("a.txt", "c", isMove).Run).Steps);
            bench.AssertAll("a.txt=new", "c/a.txt=old");

            bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.KeepBoth, false);
            var run = bench.Do(bench.CreateTransfer("a.txt", "c", isMove).Run);
            bench.AssertAll(["c/a.txt=old", "c/a 2.txt=new", .. rest]);
            bench.Undo(run);
            bench.AssertAll("a.txt=new", "c/a.txt=old");

            bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.Replace, false);
            run = bench.Do(bench.CreateTransfer("a.txt", "c", isMove).Run);
            bench.AssertAll(["c/a.txt=new", .. rest]);
            bench.Undo(run);
            bench.AssertAll("a.txt=new", "c/a.txt=old");
            Assert.AreEqual(1, asked);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnAnswerForAll_CountsForFiles_AndNotForFolders(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a=1", "b=2", "d/x=3", "e=4", "c/a=old", "c/b=old", "c/d/y=old", "c/e/z=old");
        var asked = new List<string>();
        bench.OnConflict = conflict =>
        {
            asked.Add(Path.GetFileName(conflict.From));
            return conflict.AreFolders ? new ConflictAnswer(ConflictChoice.Skip, true)
                : new ConflictAnswer(conflict.Old.Kind == FileKind.Folder ? ConflictChoice.Skip : ConflictChoice.Replace, true);
        };
        bench.Move("a b d e", "c");
        Assert.AreEqual("a d e", string.Join(' ', asked));
        bench.AssertAll("c/a=1", "c/b=2", "c/d/y=old", "c/e/z=old", "d/x=3", "e=4");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TwoFolders_ComeTogether(bool isReal)
    {
        foreach (var isMove in (bool[])[true, false])
        {
            using var bench = WorkBench.Create(isReal).With("a/same=new", "a/one=1", "a/in/two=2", "a/in/deep/three=3", "c/a/same=old", "c/a/in/four=4");
            var before = bench.GetAll();
            bench.OnConflict = static conflict => new ConflictAnswer(conflict.AreFolders ? ConflictChoice.PutTogether : ConflictChoice.Replace, true);
            var run = bench.Do(bench.CreateTransfer("a", "c", isMove).Run);
            string[] rest = isMove ? [] : ["a/same=new", "a/one=1", "a/in/two=2", "a/in/deep/three=3"];
            bench.AssertAll(["c/a/same=new", "c/a/one=1", "c/a/in/two=2", "c/a/in/deep/three=3", "c/a/in/four=4", .. rest]);
            bench.Undo(run);
            bench.AssertAll(before);

            // One that is left out keeps its folder.
            bench.OnConflict = static conflict => new ConflictAnswer(conflict.AreFolders ? ConflictChoice.PutTogether : ConflictChoice.Skip, true);
            bench.Do(bench.CreateTransfer("a", "c", isMove).Run);
            bench.AssertAll(["c/a/same=old", "c/a/one=1", "c/a/in/two=2", "c/a/in/deep/three=3", "c/a/in/four=4", "a/same=new", .. rest.Skip(1)]);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFolderThatIsAroundTheFile_IsNotReplaced(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("b/b/one=1", "b/two=2");
        bench.OnConflict = static conflict =>
        {
            Assert.IsFalse(conflict.CanReplace);
            return new ConflictAnswer(ConflictChoice.Replace, true);
        };
        bench.Move("b/b", "");
        bench.AssertAll("b/b/one=1", "b/two=2");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void OneThatFails_DoesNotStopTheOthers_AndAnotherTryDoesOnlyThisOne(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a=1", "b=2", "c/");
        var transfer = bench.CreateTransfer("a missing b", "c", isMove: false);
        var run = bench.Fail(transfer.Run, "missing is not there");
        bench.AssertAll("a=1", "b=2", "c/a=1", "c/b=2");
        Assert.HasCount(2, run.Steps);

        bench.With("missing=3");
        Assert.HasCount(1, bench.Do(transfer.Run).Steps);
        bench.AssertAll("a=1", "b=2", "c/a=1", "c/b=2", "c/missing=3", "missing=3");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnotherName_NeverReplaces_AndUndoGivesTheOldOne(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a=1", "b=2");
        bench.Fail(run => FileSteps.Rename(run, bench.Get("a"), "b"), "There is a b already");
        bench.Fail(run => FileSteps.Rename(run, bench.Get("a"), "x/y"), "no /");
        bench.Fail(run => FileSteps.Rename(run, bench.Get("a"), ".."), "one of the system");
        bench.AssertAll("a=1", "b=2");
        var run = bench.Rename("a", "c");
        bench.AssertAll("b=2", "c=1");
        bench.Undo(run);
        bench.AssertAll("a=1", "b=2");
    }

    [TestMethod]
    [DataRow(false, "letter", "LETTER")]
    [DataRow(true, "letter", "LETTER")]
    [DataRow(false, "caf\u00E9", "cafe\u0301")]
    [DataRow(true, "caf\u00E9", "cafe\u0301")]
    public void ANameThatIsTheSameForTheDisk_IsStillAnotherOne(bool isReal, string name, string other)
    {
        using var bench = WorkBench.Create(isReal);
        var folder = "";
        if (!isReal)
        {
            bench.Disk.AddDisk("loose", isCaseSensitive: false);
            folder = "loose/";
        }

        bench.With($"{folder}{name}=1", $"{folder}x=2");
        if (bench.Source.Look(bench.Get(folder + other)) is null)
        {
            Assert.Inconclusive("For this disk they are two names.");
        }

        var run = bench.Rename(folder + name, other);
        bench.AssertAll($"{folder}{other}=1", $"{folder}x=2");
        bench.Undo(run);
        bench.AssertAll($"{folder}{name}=1", $"{folder}x=2");

        // Another file with the same name is a question, as with each name.
        bench.With($"in/{other}=3");
        bench.OnConflict = static _ => new ConflictAnswer(ConflictChoice.KeepBoth, false);
        bench.Move($"in/{other}", folder.Length > 0 ? "loose" : "");
        bench.AssertAll("in/", $"{folder}{name}=1", $"{folder}{other} 2=3", $"{folder}x=2");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Delete_IsTheTrash_AndUndoBringsItBack(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a/one=1", "two=2", "link->a", "c=3");
        var before = bench.GetAll();
        var run = bench.Delete("a two link");
        bench.AssertAll("c=3");
        bench.Undo(run);
        bench.AssertAll(before);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Undo_DoesNothing_WhenSomethingHasChanged(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("a/one=1", "two=2", "c/");

        // A copy in which somebody has written.
        var run = bench.Copy("a two", "c");
        bench.With("c/a/one=other");
        AssertRefused(run, "a is not as it was left");

        // One that has more in it.
        bench.With("c/a/one=1");
        run = bench.Copy("a", "");
        bench.With("a 2/more=3");
        AssertRefused(run, "a 2 is not as it was left");

        // Something is at the old place.
        run = bench.Move("two", "a");
        bench.With("two=another");
        AssertRefused(run, "There is another two at the old place");
        run = bench.Delete("two");
        bench.With("two=again");
        AssertRefused(run, "There is another two at the old place");

        // The folder has gone.
        run = bench.Move("a/two", "c/a");
        bench.Rename("a", "z");
        AssertRefused(run, "The folder with two is not there any more");

        // The trash is empty.
        if (!isReal)
        {
            run = bench.Delete("two");
            bench.Disk.EmptyTrash();
            AssertRefused(run, "two is not in the trash any more");
        }

        void AssertRefused(WorkRun run, string message)
        {
            var before = bench.GetAll();
            bench.Fail(new UndoEntry("It", run.Steps).Run, message);
            CollectionAssert.AreEqual(before, bench.GetAll());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ANewFolder_HasAFreeName(bool isReal)
    {
        using var bench = WorkBench.Create(isReal).With("New folder/a=1");
        var run = bench.Do(run => FileSteps.CreateFolder(run, bench.Root, "New folder"));
        bench.AssertAll("New folder/a=1", "New folder 2/");
        bench.Undo(run);
        bench.AssertAll("New folder/a=1");
    }

    [TestMethod]
    public void ADeleteForGood_AsksFirst_AndStopsAtLinks()
    {
        foreach (var isReal in (bool[])[false, true])
        {
            using var bench = WorkBench.Create(isReal).With("a/one=1", "a/in/two=2", "a/way->outside", "outside/keep=3");
            var before = bench.GetAll();
            IFileSource source = isReal ? new Files.Sources.ComputerFiles(null) : bench.Source;
            if (!isReal)
            {
                bench.Disk.Main.HasTrash = false;
            }

            var questions = 0;
            bench.OnDelete = _ => questions++ > 0;
            Delete();
            bench.AssertAll(before);
            var run = Delete();
            bench.AssertAll("outside/keep=3");
            Assert.AreEqual(2, questions);
            bench.Fail(new UndoEntry("It", run.Steps).Run, "was deleted for good");

            WorkRun Delete()
            {
                var run = new WorkRun(source, bench, static (_, _) => { }, CancellationToken.None);
                new FileRemoval([bench.Get("a")]).Run(run);
                return run;
            }
        }
    }
}
