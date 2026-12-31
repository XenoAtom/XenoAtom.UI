// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Editor.Model;
using Editor.Sources;
using Editor.Views;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace Editor.Tests;

/// <summary>Two things at the same moment, such as a save and a name, never lose a text and never write one that nobody means.</summary>
[TestClass]
public sealed class LossTests
{
    private static readonly string s_root = Path.Join(PracticeDisk.Root, "work");

    public TestContext TestContext { get; set; } = null!;

    // ---- Closing

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnUndoWhileASaveRuns_IsAskedAbout_WhenItsTabOrTheWindowCloses(bool closesWindow)
    {
        var disk = CreateDisk(("a.txt", "old"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        using var gate = new Gate(disk);
        var saving = bench.Get(() => text.SaveAsync());
        bench.App.Run(() => text.Document.Undo());
        Assert.AreEqual("old", bench.GetText(text));
        bench.App.Run(() =>
        {
            if (closesWindow)
            {
                bench.Editor.Context.Window.RequestClose();
            }
            else
            {
                bench.RequestClose();
            }
        });
        bench.App.FinishMotion();
        Assert.IsTrue(bench.Get(() => bench.Session is { HasEnded: false, Texts.Count: 1 }));
        gate.Open();
        bench.App.WaitUntil(() => saving.IsCompleted);
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        Assert.AreEqual("xold", disk.TryRead(Get("a.txt")));
        Assert.IsTrue(bench.Get(() => bench.Session is { HasEnded: false, Texts.Count: 1 }));
    }

    [TestMethod]
    public void ATextThatIsClosedWithoutItsChanges_IsNotWrittenBySaveAll()
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var first = bench.Open("a.txt").Text;
        bench.App.Type("x");
        bench.Open("b.txt");
        bench.App.Type("y");
        using var gate = new Gate(disk);
        var all = GetSaveAll(bench);
        bench.App.Run(() => all.Execute());
        bench.App.WaitUntil(() => first.IsSaving);
        bench.App.Run(bench.RequestClose);
        Answer(bench, "Discard");
        bench.App.WaitUntil(() => bench.Get(() => bench.Session.Texts.Count == 1));
        gate.Open();
        bench.App.WaitUntil(() => bench.Get(() => !all.IsRunning));
        Assert.AreEqual(("xone", "two"), (disk.TryRead(Get("a.txt")), disk.TryRead(Get("b.txt"))));
    }

    [TestMethod]
    public void SaveAll_AsksForTheNamesOfNewTexts()
    {
        var disk = CreateDisk(("a.txt", "one"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.App.Run(() => bench.Editor.Context.Commands.NewText.Execute());
        bench.App.FinishMotion();
        bench.App.Type("an idea");
        var idea = bench.View.Text;
        bench.Open("a.txt");
        bench.App.Type("x");
        var all = GetSaveAll(bench);
        bench.App.Run(() => all.Execute());
        Answer(bench, "Cancel");
        bench.App.WaitUntil(() => bench.Get(() => !all.IsRunning));
        Assert.AreEqual("xone", disk.TryRead(Get("a.txt")), "What has a name does not wait for the question.");
        Assert.IsTrue(bench.Get(() => idea.IsChanged));
        bench.App.Run(() => all.Execute());
        Answer(bench, "Save");
        bench.App.WaitUntil(() => bench.Get(() => !all.IsRunning));
        Assert.IsFalse(bench.Get(() => idea.IsChanged));
        Assert.AreEqual("an idea", disk.TryRead(bench.Get(() => idea.Path)!));
    }

    [TestMethod]
    public void AChangeInATabThatPasses_KeepsIt_AlsoInTheSameMoment()
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Get(() => bench.Editor.Open(Get("a.txt"), stays: false).Text);
        bench.App.WaitUntil(() => bench.Get(() => !text.Document.IsLoading));
        bench.App.Run(() =>
        {
            text.Document.Insert(0, "mine ");
            bench.Editor.Open(Get("b.txt"), stays: false);
        });
        bench.App.FinishMotion();
        Assert.IsTrue(bench.Get(() => bench.Session.Texts.Contains(text)));
        Assert.AreEqual(2, bench.Get(() => bench.Session.Texts.Count));
    }

    /// <summary>The question was about one text, and the user goes on in the other one while the disk works.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ATextThatChangesWhileAnotherOneIsSaved_IsAskedAboutToo(bool closesWindow)
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var first = bench.Open("a.txt").Text;
        bench.App.Type("x");
        var second = bench.Open("b.txt").Text;
        using var gate = new Gate(disk);
        var isClosed = bench.Get(() =>
        {
            if (closesWindow)
            {
                bench.Editor.Context.Window.RequestClose();
                return null;
            }

            return CloseDocuments(bench);
        });
        Answer(bench, "Save");
        bench.App.WaitUntil(() => first.IsSaving);
        bench.App.Run(() => second.Document.Insert(0, "mine "));
        gate.Open();
        Answer(bench, "Cancel");
        bench.App.FinishMotion();
        Assert.AreEqual("xone", disk.TryRead(Get("a.txt")));
        Assert.IsTrue(bench.Get(() => bench.Session is { HasEnded: false } && bench.Session.Texts.Contains(second) && second.IsChanged));
        Assert.IsFalse(isClosed is { Result: true });
    }

    /// <summary>What the user wants to lose is not asked about a second time.</summary>
    [TestMethod]
    public void ATextThatIsDiscarded_IsAskedAboutOnce()
    {
        var disk = CreateDisk(("a.txt", "one"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Open("a.txt");
        bench.App.Type("x");
        bench.App.Run(bench.RequestClose);
        Answer(bench, "Discard");
        bench.App.WaitUntil(() => bench.Get(() => bench.Session.Texts.Count == 0));
        Assert.IsEmpty(bench.App.FindAll(Role.Dialog));
        Assert.AreEqual("one", disk.TryRead(Get("a.txt")));
    }

    /// <summary>The answer was about the text of then. The user has written more in it while another one is saved.</summary>
    [TestMethod]
    public void WhatIsWrittenAfterADiscard_IsAskedAbout()
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var first = bench.Open("a.txt").Text;
        bench.App.Type("x");
        var second = bench.Open("b.txt").Text;
        var isClosed = bench.Get(() => CloseDocuments(bench));
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.Run(() => second.Document.Insert(0, "y"));
        Answer(bench, "Discard", isLast: false);
        using var gate = new Gate(disk);
        Answer(bench, "Save");
        bench.App.WaitUntil(() => second.IsSaving);
        bench.App.Run(() => first.Document.Insert(0, "newer "));
        gate.Open();
        Answer(bench, "Cancel");
        bench.App.WaitUntil(() => isClosed.IsCompleted);
        Assert.IsFalse(isClosed.Result);
        Assert.IsTrue(bench.Get(() => bench.Session.Texts.Contains(first)));
        Assert.AreEqual("newer xone", bench.GetText(first));
    }

    /// <summary>Nobody knows whether a text has changes before its last save has ended, also one that starts after the question.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASaveThatStartsWhileAnotherOneRuns_IsWaitedForToo(bool closesWindow)
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var first = bench.Open("a.txt").Text;
        bench.App.Type("x");
        var second = bench.Open("b.txt").Text;
        using var firstIsWritten = new ManualResetEventSlim();
        using var secondIsWritten = new ManualResetEventSlim();
        disk.Writing = path => (path == Get("a.txt") ? firstIsWritten : secondIsWritten).Wait(TimeSpan.FromSeconds(20));
        try
        {
            var saving = bench.Get(() => first.SaveAsync());
            bench.App.Run(() =>
            {
                if (closesWindow)
                {
                    bench.Editor.Context.Window.RequestClose();
                }
                else
                {
                    _ = CloseDocuments(bench);
                }
            });
            bench.App.Type("y");
            var next = bench.Get(() => second.SaveAsync());
            bench.App.Run(() => second.Document.Undo());
            firstIsWritten.Set();
            bench.App.WaitUntil(() => saving.IsCompleted);
            bench.App.FinishMotion();
            Assert.IsTrue(bench.Get(() => bench.Session is { HasEnded: false } && bench.Session.Texts.Contains(second)));
            secondIsWritten.Set();
            bench.App.WaitUntil(() => next.IsCompleted);
            bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
            Assert.AreEqual("ytwo", disk.TryRead(Get("b.txt")));
        }
        finally
        {
            firstIsWritten.Set();
            secondIsWritten.Set();
        }
    }

    /// <summary>The text has two views, and only one of them closes with the others. The other one goes while the disk works.</summary>
    [TestMethod]
    public void ATextWhoseOtherViewClosesMeanwhile_IsWaitedForToo()
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var second = bench.Open("b.txt").Text;
        bench.App.Type("y");
        var first = bench.Open("a.txt").Text;
        bench.App.Type("x");
        bench.App.Run(() => bench.Editor.Documents.OpenBeside());
        bench.App.FinishMotion();
        var panes = bench.Get(() => bench.Editor.Dock.Panes.Where(static pane => pane.IsDocument).ToArray());
        Assert.HasCount(3, panes);
        using var firstIsWritten = new ManualResetEventSlim();
        using var secondIsWritten = new ManualResetEventSlim();
        disk.Writing = path => (path == Get("a.txt") ? firstIsWritten : secondIsWritten).Wait(TimeSpan.FromSeconds(20));
        try
        {
            var saving = bench.Get(() => (First: first.SaveAsync(), Second: second.SaveAsync()));
            bench.App.Run(() => first.Document.Undo());
            var beside = bench.Get(() => bench.Editor.Dock.ActiveDocument!);
            bench.App.Run(() => _ = bench.Editor.Dock.CloseAsync(panes.Where(pane => pane != beside)));
            bench.App.Run(() => _ = bench.Editor.Dock.CloseAsync([beside]));
            secondIsWritten.Set();
            bench.App.WaitUntil(() => saving.Second.IsCompleted);
            bench.App.FinishMotion();
            Assert.IsTrue(bench.Get(() => bench.Session.Texts.Contains(first)));
            firstIsWritten.Set();
            bench.App.WaitUntil(() => saving.First.IsCompleted);
            bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        }
        finally
        {
            firstIsWritten.Set();
            secondIsWritten.Set();
        }
    }

    [TestMethod]
    public void ATextWhoseSaveRuns_StaysOpen_WhenItsFolderCloses()
    {
        var disk = CreateDisk(("a.txt", "old"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.Open("b.txt");
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        using var gate = new Gate(disk);
        var saving = bench.Get(() => text.SaveAsync());
        bench.App.Run(() => text.Document.Undo());
        bench.App.Run(bench.Editor.CloseFolder);
        bench.App.Turn();
        gate.Open();
        bench.App.WaitUntil(() => saving.IsCompleted);
        bench.App.FinishMotion();
        Assert.AreEqual("a.txt*", bench.GetTabs());
    }

    [TestMethod]
    public void ATextThatIsClosedWithoutItsChanges_IsNotWrittenByTheAnswerForMany()
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var first = bench.Open("a.txt").Text;
        bench.App.Type("x");
        bench.Open("b.txt");
        bench.App.Type("y");
        using var gate = new Gate(disk);
        var isClosed = bench.Get(() => CloseDocuments(bench));
        Answer(bench, "Save");
        bench.App.WaitUntil(() => first.IsSaving);
        bench.App.Run(bench.RequestClose);
        Answer(bench, "Discard");
        bench.App.WaitUntil(() => bench.Get(() => bench.Session.Texts.Count == 1));
        gate.Open();
        bench.App.WaitUntil(() => isClosed.IsCompleted);
        Assert.AreEqual(("xone", "two"), (disk.TryRead(Get("a.txt")), disk.TryRead(Get("b.txt"))));
    }

    [TestMethod]
    public void ATextBesideATool_StaysOpen_WhenTheLayoutIsReset()
    {
        var disk = CreateDisk(("a.txt", "one"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        bench.App.Run(() =>
        {
            var dock = bench.Editor.Dock;
            var tool = dock.Panes.First(static pane => !pane.IsDocument);
            dock.Layout = dock.Layout.Move(dock.ActiveDocument!.Key, DockPlace.With(tool.Key));
        });
        bench.App.Turn();
        bench.App.Run(bench.Editor.Dock.ResetLayout);
        bench.App.Turn();
        Assert.IsTrue(bench.Get(() => bench.Session.Texts.Contains(text)));
        Assert.AreEqual("xone", bench.GetText(text));
    }

    // ---- Names

    [TestMethod]
    public void AFileThatComesDuringASaveUnderAnotherName_Stays()
    {
        var disk = CreateDisk(("a.txt", "old"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        WriteTheirsDuringTheNextWrite(disk);
        Assert.IsFalse(bench.Wait(() => text.SaveAsync(Get("b.txt"), replacesChanges: false)));
        Assert.AreEqual("theirs", disk.TryRead(Get("b.txt")));
        Assert.AreEqual((Get("a.txt"), true), bench.Get(() => (text.Path, text.IsChanged)));
        Assert.Contains("there already", bench.Told[^1]);

        // The next save goes to its own file, and asks as before.
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("xold", disk.TryRead(Get("a.txt")));
        disk.Write(Get("a.txt"), "changed");
        bench.App.Run(() => text.Document.Insert(0, "y"));
        Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("changed", disk.TryRead(Get("a.txt")));
    }

    [TestMethod]
    public void AFileThatComesBackDuringASave_Stays()
    {
        var disk = CreateDisk(("a.txt", "old"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        disk.Delete(Get("a.txt"));
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.Gone, bench.Get(() => text.Outside));
        WriteTheirsDuringTheNextWrite(disk);
        Assert.IsFalse(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("theirs", disk.TryRead(Get("a.txt")));
        Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
    }

    [TestMethod]
    public void AnotherNameWithOtherLetters_DoesNotReachATextThatIsOpen()
    {
        using var folder = new TempFolder();
        folder.Write("foo.txt", "foo");
        folder.Write("bar.txt", "bar");
        if (!File.Exists(Path.Join(folder.Path, "FOO.txt")))
        {
            Assert.Inconclusive("Here the letters of a name count.");
        }

        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: folder.Path);
        bench.Open("foo.txt");
        var text = bench.Open("bar.txt").Text;
        Assert.IsFalse(bench.Wait(() => text.SaveAsync(Path.Join(folder.Path, "FOO.txt"), replacesChanges: true)));
        Assert.AreEqual("foo", File.ReadAllText(Path.Join(folder.Path, "foo.txt")));

        // Its own name with other letters is its own file.
        bench.App.Type("x");
        Assert.IsTrue(bench.Wait(() => text.SaveAsync(Path.Join(folder.Path, "BAR.txt"), replacesChanges: true)));
        Assert.AreEqual("xbar", File.ReadAllText(Path.Join(folder.Path, "bar.txt")));
        CollectionAssert.AreEquivalent((string[])["foo.txt", "bar.txt"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).ToArray());
        Assert.AreEqual("bar.txt", bench.Get(() => text.Name));
    }

    [TestMethod]
    public void ASaveThatWaits_GoesToTheNewNameOfTheFile()
    {
        var disk = CreateDisk(("a.txt", "old"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        using var gate = new Gate(disk);
        var first = bench.Get(() => text.SaveAsync());
        var rename = bench.Get(() => bench.Session.RenameAsync(Get("a.txt"), "b.txt"));
        bench.App.Type("y");
        var second = bench.Get(() => text.SaveAsync());
        gate.Open();
        bench.App.WaitUntil(() => first.IsCompleted && second.IsCompleted && rename.IsCompleted);
        Assert.IsTrue(first.Result && second.Result && rename.Result);
        Assert.IsNull(disk.TryRead(Get("a.txt")));
        Assert.AreEqual(("xyold", Get("b.txt")), (disk.TryRead(Get("b.txt")), bench.Get(() => text.Path)));
    }

    [TestMethod]
    public void AFileThatGetsANameWhileItsTextIsSavedUnderAnotherOne_LosesOnlyTheText()
    {
        var disk = CreateDisk(("longname.txt", "old"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("longname.txt").Text;
        bench.App.Type("x");
        using var gate = new Gate(disk);
        var saving = bench.Get(() => text.SaveAsync(Get("b.txt"), replacesChanges: true));
        var rename = bench.Get(() => bench.Session.RenameAsync(Get("longname.txt"), "c.txt"));
        gate.Open();
        bench.App.WaitUntil(() => saving.IsCompleted && rename.IsCompleted);
        Assert.IsTrue(saving.Result && rename.GetAwaiter().GetResult());
        Assert.AreEqual(("old", "xold"), (disk.TryRead(Get("c.txt")), disk.TryRead(Get("b.txt"))));
        Assert.AreEqual(Get("b.txt"), bench.Get(() => text.Path));
    }

    [TestMethod]
    public void AFileDoesNotGetTheNameOfATextThatIsOpen_AlsoWhenThatFileIsGone()
    {
        var disk = CreateDisk(("a.txt", "one"), ("b.txt", "two"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        bench.Open("b.txt");
        disk.Delete(Get("a.txt"));
        bench.Wait(text.CheckAsync);
        Assert.IsFalse(bench.Wait(() => bench.Session.RenameAsync(Get("b.txt"), "a.txt")));
        Assert.Contains("a.txt is open here", bench.Told[^1]);
        Assert.AreEqual((null, "two"), (disk.TryRead(Get("a.txt")), disk.TryRead(Get("b.txt"))));
        Assert.IsTrue(bench.Wait(() => bench.Session.RenameAsync(Get("b.txt"), "c.txt")));
    }

    // ---- Changes by others

    [TestMethod]
    public void AFileThatIsGoneAndThereAgain_AsksWithTheRightChoices()
    {
        var disk = CreateDisk(("a.txt", "old"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        disk.Delete(Get("a.txt"));
        bench.Wait(text.CheckAsync);
        Assert.HasCount(1, bench.App.FindAll(Role.Button, "Save it again"));
        disk.Write(Get("a.txt"), "theirs");
        bench.Wait(text.CheckAsync);
        Assert.HasCount(0, bench.App.FindAll(Role.Button, "Save it again"));
        Assert.HasCount(1, bench.App.FindAll(Role.Button, "Take theirs"));
        Assert.HasCount(1, bench.App.FindAll(Role.Button, "Keep mine"));
    }

    [TestMethod]
    public void ATextWhoseFileWasGoneAtTheStart_TakesTheOneThatComesBack()
    {
        var disk = CreateDisk(("a.txt", "one"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Wait(() => bench.Session.RestoreAsync(CreateKept("b.txt", "kept", stamp: null)))!;
        Assert.AreEqual(OutsideChange.Gone, bench.Get(() => text.Outside));
        disk.Write(Get("b.txt"), "theirs");
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
        bench.Wait(text.ReloadAsync);
        Assert.AreEqual(("theirs", OutsideChange.None, false), (bench.GetText(text), bench.Get(() => text.Outside), bench.Get(() => text.IsChanged)));
        bench.App.Run(() => text.Document.Undo());
        Assert.AreEqual("kept", bench.GetText(text));
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("kept", disk.TryRead(Get("b.txt")));
    }

    [TestMethod]
    public void AQuestionThatUndoHasAnswered_DoesNotComeAgain()
    {
        var disk = CreateDisk(("a.txt", "now"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Wait(() => bench.Session.RestoreAsync(CreateKept("a.txt", "kept", new FileStamp(3, DateTimeOffset.UnixEpoch))))!;
        Assert.AreEqual(OutsideChange.Changed, bench.Get(() => text.Outside));
        bench.App.Run(() => text.Document.Undo());
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.None, bench.Get(() => text.Outside));
        bench.App.Run(() => text.Document.Insert(0, "x"));
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.None, bench.Get(() => text.Outside));
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        Assert.AreEqual("xnow", disk.TryRead(Get("a.txt")));
    }

    // ---- What is kept

    [TestMethod]
    public void AnotherEncodingAlone_IsKeptToo()
    {
        using var folder = new TempFolder();
        var disk = CreateDisk(("a.txt", "old"));
        using var store = new UnsavedStore(folder.Path);
        store.Open();
        using var bench = new EditorBench(disk: disk, folder: s_root);
        bench.App.Run(() => bench.Session.Keep(store));
        var text = bench.Open("a.txt").Text;
        bench.App.Type("x");
        Advance();
        Assert.AreEqual(TextEncoding.Utf8, ReadFormat().Encoding);
        bench.App.Run(() => text.Document.Format = text.Document.Format with { Encoding = TextEncoding.Utf16, HasByteOrderMark = true });
        Advance();
        Assert.AreEqual((TextEncoding.Utf16, true), (ReadFormat().Encoding, ReadFormat().HasByteOrderMark));

        void Advance()
        {
            bench.App.Advance(TimeSpan.FromSeconds(1.1));
            bench.Wait(bench.Session.KeepAllAsync);
        }

        TextFormat ReadFormat()
        {
            using var stream = File.OpenRead(Path.Join(store.Folder, bench.Get(() => bench.Session.GetKeptId(text)) + ".text"));
            return KeptText.Read(stream).Format;
        }
    }

    [TestMethod]
    public void TwoProcessesThatWriteAtOnce_LeaveAWholeFile()
    {
        using var folder = new TempFolder();
        var path = Path.Join(folder.Path, "editor.json");
        using var isStarted = new ManualResetEventSlim();
        using var goesOn = new ManualResetEventSlim();
        Task other = null!;
        OwnFiles.Replace(path, "first", (stream, text) =>
        {
            stream.Write(Encoding.UTF8.GetBytes(text));
            other = Task.Run(() => OwnFiles.Replace(path, "second", (stream, text) =>
            {
                isStarted.Set();
                goesOn.Wait(TimeSpan.FromSeconds(20));
                stream.Write(Encoding.UTF8.GetBytes(text));
            }), TestContext.CancellationToken);
            Assert.IsTrue(isStarted.Wait(TimeSpan.FromSeconds(20)));
        });
        Assert.AreEqual("first", File.ReadAllText(path));
        goesOn.Set();
        other.GetAwaiter().GetResult();
        Assert.AreEqual("second", File.ReadAllText(path));
        Assert.HasCount(1, Directory.GetFiles(folder.Path));
    }

    // ---- In all files

    [TestMethod]
    public void AReplacementWhileAFileIsSavedUnderAnotherName_WritesNeitherOfThem()
    {
        var disk = CreateDisk(("a.txt", "word"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        var search = Search(bench, "word");
        using var gate = new Gate(disk);
        var saving = bench.Get(() => text.SaveAsync(Get("b.txt"), replacesChanges: true));
        var replacing = bench.Get(() => FolderReplacement.RunAsync(bench.Session, search, GetLines(search), "new", null, CancellationToken.None));
        bench.App.Run(() => text.Document.Insert(0, "later "));
        gate.Open();
        bench.App.WaitUntil(() => saving.IsCompleted && replacing.IsCompleted);
        Assert.AreEqual(("word", "word"), (disk.TryRead(Get("a.txt")), disk.TryRead(Get("b.txt"))));
        Assert.AreEqual(("later word", true), (bench.GetText(text), bench.Get(() => text.IsChanged)));
        Assert.HasCount(1, replacing.Result.Left);
    }

    [TestMethod]
    [DataRow("^a+.*$", TextSearchOptions.Pattern, "aold", "anew")]
    [DataRow("one\ntwo", TextSearchOptions.None, "two", "TWO")]
    public void AMatchThatHasChangedWhereNobodySeesIt_IsNotReplaced(string question, TextSearchOptions options, string old, string now)
    {
        var before = new string('a', 1000) + "old\none\ntwo\n";
        var after = before.Replace(old, now, StringComparison.Ordinal);
        var disk = CreateDisk(("a.txt", before), ("b.txt", before));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var search = Search(bench, question, options);
        disk.Write(Get("a.txt"), after);
        var done = Replace(bench, search, "x");
        Assert.AreEqual(after, disk.TryRead(Get("a.txt")));
        Assert.AreNotEqual(before, disk.TryRead(Get("b.txt")));
        Assert.AreEqual((1, 1), (done.FileCount, done.Left.Count));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFileThatIsGone_DoesNotComeBackWithAReplacement(bool isOpen)
    {
        var disk = CreateDisk(("a.txt", "word"), ("b.txt", "word"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        if (isOpen)
        {
            bench.Open("a.txt");
            bench.Open("b.txt");
        }

        var search = Search(bench, "word");
        disk.Delete(Get("a.txt"));
        var done = Replace(bench, search, "new");
        Assert.AreEqual((null, "new"), (disk.TryRead(Get("a.txt")), disk.TryRead(Get("b.txt"))));
        Assert.AreEqual("a.txt", done.Left.Single().Way);
        disk.Delete(Get("b.txt"));
        Assert.HasCount(1, bench.Wait(done.UndoAsync));
        Assert.IsNull(disk.TryRead(Get("b.txt")));
    }

    [TestMethod]
    [DataRow("^", "")]
    [DataRow("base", "wave")]
    public void AReplacementThatFails_LeavesTheStepsOfTheUser(string pattern, string replacement)
    {
        var disk = CreateDisk(("a.txt", "base"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var text = bench.Open("a.txt").Text;
        bench.App.Type("mine");
        bench.Wait(() => text.SaveAsync());
        bench.App.Run(() =>
        {
            text.Document.Insert(0, "redo ");
            text.Document.Undo();
        });
        Assert.IsFalse(bench.Get(() => text.IsChanged));
        var search = Search(bench, pattern, TextSearchOptions.Pattern);
        disk.Writing = _ => throw new IOException("The disk is full.");
        Replace(bench, search, replacement);
        Assert.AreEqual(("minebase", false), (bench.GetText(text), bench.Get(() => text.IsChanged)));
        bench.App.Run(() => text.Document.Redo());
        Assert.AreEqual("redo minebase", bench.GetText(text));
        bench.App.Run(() =>
        {
            text.Document.Undo();
            text.Document.Undo();
        });
        Assert.AreEqual("base", bench.GetText(text));
    }

    [TestMethod]
    public void APlaceThatStaysTheSame_IsNoReplacement()
    {
        var disk = CreateDisk(("a.txt", "word"), ("b.txt", "Word"));
        using var bench = new EditorBench(disk: disk, folder: s_root);
        var done = Replace(bench, Search(bench, "word"), "word");
        Assert.AreEqual((1, 1), (done.FileCount, done.MatchCount));
        Assert.AreEqual("word", disk.TryRead(Get("b.txt")));
    }

    // ---- Helpers

    private static string Get(string way) => Path.Join(s_root, way);

    private static PracticeDisk CreateDisk(params ReadOnlySpan<(string Way, string Text)> files)
    {
        var disk = new PracticeDisk(TimeProvider.System);
        foreach (var (way, text) in files)
        {
            disk.Write(Get(way), text);
        }

        return disk;
    }

    private static KeptText CreateKept(string way, string text, FileStamp? stamp) => new("1", Get(way), way, stamp, new TextFormat(TextEncoding.Utf8, false, LineBreak.LineFeed), new TextSnapshot(text));

    private static Command GetSaveAll(EditorBench bench) => bench.Get(() => bench.Editor.Context.Window.Commands.Single(static command => command.Text == "Save all"));

    private static Task<bool> CloseDocuments(EditorBench bench) => bench.Editor.Dock.CloseAsync([.. bench.Editor.Dock.Panes.Where(static pane => pane.IsDocument)]);

    private static void Answer(EditorBench bench, string button, bool isLast = true)
    {
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.FinishMotion();
        bench.App.Find(Role.Dialog).Find(Role.Button, button).Press();
        if (isLast)
        {
            bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 0);
        }
        else
        {
            // The next question comes in its place.
            bench.App.FinishMotion();
        }
    }

    private static void WriteTheirsDuringTheNextWrite(PracticeDisk disk) => disk.Writing = path =>
    {
        disk.Writing = null;
        disk.Write(path, "theirs");
    };

    private static FolderSearch Search(EditorBench bench, string text, TextSearchOptions options = TextSearchOptions.None)
    {
        var search = bench.Get(() => FolderSearch.Start(new SearchQuestion(text, options), bench.Disk, s_root, new Dictionary<string, TextSnapshot>()));
        bench.App.WaitUntil(() => bench.Get(() => !search.IsRunning));
        return search;
    }

    private static IEnumerable<FoundLine> GetLines(FolderSearch search) => search.Files.OfType<FoundFile>().SelectMany(static file => file.Lines).OfType<FoundLine>();

    private static FolderReplacement Replace(EditorBench bench, FolderSearch search, string replacement)
        => bench.Wait(() => FolderReplacement.RunAsync(bench.Session, search, GetLines(search), replacement, null, CancellationToken.None));

    /// <summary>Holds each write until it opens.</summary>
    private sealed class Gate : IDisposable
    {
        private readonly ManualResetEventSlim _isOpen = new();
        private readonly PracticeDisk _disk;

        public Gate(PracticeDisk disk)
        {
            _disk = disk;
            disk.Writing = _ => _isOpen.Wait(TimeSpan.FromSeconds(20));
        }

        public void Open() => _isOpen.Set();

        public void Dispose()
        {
            _disk.Writing = null;
            Open();
        }
    }
}
