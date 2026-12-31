// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Editor.Model;
using Editor.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Editor.Tests;

/// <summary>What somebody does with files, folders and tabs, and what other programs do meanwhile.</summary>
[TestClass]
public class WorkTests
{
    private const string Way = "src/Tideline/Station.cs";

    [TestMethod]
    public void WhatFallsOnTheWindow_Opens()
    {
        using var folder = new TempFolder();
        var file = folder.Write("work/a.txt", "one\n");
        using var bench = new EditorBench(disk: new ComputerDisk(null), folder: "");
        Drop(Path.Join(folder.Path, "work"));
        bench.App.WaitUntil(() => bench.Get(() => bench.Session.Folder?.Name == "work"));
        Drop(file);
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Active.Active?.View.Text.Document.CurrentSnapshot.ToString() == "one\n"));

        void Drop(string path)
        {
            bench.App.System.Drag.MoveTo(bench.App.FindWindow(bench.Get(() => bench.Editor.Context.Window.Title)), new PointF64(400, 300));
            bench.App.Find(Role.Text, "Let go to open it");
            bench.App.System.Drag.Drop(path);
            bench.App.FinishMotion();
        }
    }

    [TestMethod]
    public void WhatAnotherProgramWrites_IsThereAMomentLater()
    {
        using var bench = new EditorBench();
        var disk = (PracticeDisk)bench.Disk;
        var (clean, mine) = (bench.Open("readme.md").Text, bench.Open(Way).Text);
        bench.App.Type("mine ");
        disk.Write(bench.Folder.GetPath("readme.md"), "new words\n");
        disk.Write(bench.Folder.GetPath(Way), "theirs\n");

        // The app hears of it, and waits a little for more.
        bench.App.Run(static () => { });
        bench.App.Advance(TimeSpan.FromMilliseconds(200));
        bench.App.WaitUntil(() => bench.Get(() => clean.Document.CurrentSnapshot.ToString() == "new words\n" && mine.Outside == OutsideChange.Changed));
        Assert.IsFalse(bench.Get(() => clean.IsChanged));
        bench.App.FinishMotion();
        bench.App.Find(Role.Button, "Take theirs").Press();
        bench.App.WaitUntil(() => bench.Get(() => !mine.IsChanged));
        Assert.AreEqual("theirs\n", bench.GetText(mine));
    }

    [TestMethod]
    public void AFolderWithAnotherName_TakesItsTextsAndItsOpenFoldersWithIt()
    {
        using var bench = new EditorBench();
        var disk = (PracticeDisk)bench.Disk;
        bench.Expand("src/", "src/Tideline/");
        var text = bench.Open(Way).Text;
        bench.App.Type("mine ");
        var before = disk.TryRead(bench.Folder.GetPath(Way));
        Assert.IsTrue(bench.Wait(() => bench.Session.RenameAsync(bench.Folder.GetPath("src"), "code")));
        Assert.AreEqual(bench.Folder.GetPath("code/Tideline/Station.cs"), bench.Get(() => text.Path));
        Assert.AreEqual(before, disk.TryRead(text.Path!));
        Assert.IsTrue(bench.Get(() => text.IsChanged));
        bench.Wait(text.CheckAsync);
        Assert.AreEqual(OutsideChange.None, bench.Get(() => text.Outside));
        Assert.IsTrue(bench.Wait(() => text.SaveAsync()));
        Assert.StartsWith("mine ", disk.TryRead(text.Path!)!);
        Assert.IsNull(disk.TryRead(bench.Folder.GetPath(Way)));

        // A name that is taken changes nothing.
        Assert.IsFalse(bench.Wait(() => bench.Session.RenameAsync(bench.Folder.GetPath("code"), "data")));
        Assert.Contains("is there already", bench.Told[^1]);
        Assert.AreEqual(bench.Folder.GetPath("code/Tideline/Station.cs"), bench.Get(() => text.Path));
    }

    [TestMethod]
    public void ANameWrittenInTheTree_KeepsTheEnding_AndTheFolderStaysOpen()
    {
        using var bench = new EditorBench();
        bench.Expand("src/", "src/Tideline/");
        var text = bench.Open(Way).Text;
        bench.App.Run(() => bench.Editor.Tree.Tree!.Focus());
        bench.App.PressKey(Key.F2);
        bench.App.Type("Harbor");
        bench.App.PressKey(Key.Enter);
        bench.App.WaitUntil(() => bench.Get(() => text.Name) == "Harbor.cs");

        bench.App.Run(() => bench.Editor.Tree.Tree!.Selection.Clear());
        Assert.IsTrue(bench.Wait(() => bench.Editor.Tree.RevealAsync("src/Tideline/")));
        bench.App.PressKey(Key.F2);
        bench.App.Type("Water");
        bench.App.PressKey(Key.Enter);
        bench.App.WaitUntil(() => bench.Get(() => bench.Folder.GetWay(text.Path!)) == "src/Water/Harbor.cs");
        bench.App.WaitUntil(() => bench.Get(() => bench.Folder.Find("src/Water/Harbor.cs") is not null));
        bench.App.FinishMotion();
        Assert.AreEqual("src/ src/Water/", bench.Get(() => string.Join(' ', bench.Editor.Tree.Expanded.Keys.Order(StringComparer.Ordinal))));
    }

    [TestMethod]
    public void TheTrash_GivesAFileBack_AndATextWithChangesStays()
    {
        using var bench = new EditorBench();
        var disk = (PracticeDisk)bench.Disk;
        var path = bench.Folder.GetPath("data");
        bench.Open("data/settings.jsonc");
        var text = bench.Open("data/stations.json").Text;
        bench.App.Type(" ");
        Assert.IsTrue(bench.Wait(() => bench.Session.MoveToTrashAsync(path)));
        Assert.IsNull(bench.Get(() => bench.Session.Find(bench.Folder.GetPath("data/settings.jsonc"))));
        Assert.AreEqual(OutsideChange.Gone, bench.Get(() => text.Outside));
        Assert.IsNull(bench.Get(() => bench.Folder.Find("data/")));

        bench.App.Find(Role.Button, "Undo").Press();
        bench.App.WaitUntil(() => bench.Get(() => bench.Folder.Find("data/") is not null && text.Outside == OutsideChange.None));
        Assert.IsNotNull(disk.TryRead(bench.Folder.GetPath("data/stations.json")));
    }

    [TestMethod]
    public void AFileWithTheNameOfOneThatIsGone_IsOnceInTheLastFiles()
    {
        using var bench = new EditorBench();
        bench.Open("license.txt");
        bench.App.Run(() => bench.Editor.Active.Active!.Tab.RequestClose());
        bench.App.WaitUntil(() => bench.Get(() => bench.Session.Texts.Count == 0));
        bench.Open("readme.md");
        ((PracticeDisk)bench.Disk).Delete(bench.Folder.GetPath("license.txt"));
        Assert.IsTrue(bench.Wait(() => bench.Session.RenameAsync(bench.Folder.GetPath("readme.md"), "license.txt")));
        CollectionAssert.AreEqual((string[])["license.txt"], bench.Get(() => bench.Session.Recent[0].Files.ToArray()));
    }

    [TestMethod]
    public void ANewFile_GetsItsFolders_AndIsOpen()
    {
        using var bench = new EditorBench();
        bench.Expand("src/", "src/Tideline/");
        bench.Open(Way);
        bench.App.Run(() => bench.Editor.Tree.NewFile.Execute());
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.FinishMotion();
        Assert.AreEqual("New file in src/Tideline", bench.App.Find(Role.Dialog).Name);
        Assert.IsFalse(bench.App.Find(Role.Dialog).Find(Role.Button, "Create").IsEnabled);
        bench.App.Type("moon/Phase.cs");
        bench.App.PressKey(Key.Enter);
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Active.Active!.View.Text.Name) == "Phase.cs");
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Tree.Tree!.Selection.Contains("src/Tideline/moon/Phase.cs")));
        Assert.AreEqual("", ((PracticeDisk)bench.Disk).TryRead(bench.Folder.GetPath("src/Tideline/moon/Phase.cs")));
    }

    [TestMethod]
    public void ATabWithChanges_AsksBeforeItCloses_ButNotWhileAnotherOneHasTheText()
    {
        using var bench = new EditorBench();
        var disk = (PracticeDisk)bench.Disk;
        var path = bench.Folder.GetPath(Way);
        var text = bench.Open(Way).Text;
        bench.App.Type("mine ");
        bench.App.Run(bench.Editor.ToggleTwo);
        bench.App.FinishMotion();
        Close(1);
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Sides[1].IsEmpty));
        Assert.HasCount(0, bench.App.FindAll(Role.Dialog));

        Answer("Cancel");
        Assert.IsFalse(bench.Get(() => bench.Editor.Sides[0].IsEmpty));
        Assert.IsTrue(bench.Get(() => text.IsChanged));

        // A save that fails keeps the tab.
        disk.Writing = _ => throw new IOException("No space is left on the disk.");
        Answer("Save");
        bench.App.WaitUntil(() => bench.Told.Count == 1);
        Assert.IsFalse(bench.Get(() => bench.Editor.Sides[0].IsEmpty));

        disk.Writing = null;
        Answer("Save");
        bench.App.WaitUntil(() => bench.Get(() => bench.Editor.Sides[0].IsEmpty));
        Assert.StartsWith("mine ", disk.TryRead(path)!);
        Assert.IsEmpty(bench.Get(() => bench.Session.Texts));

        void Close(int side) => bench.App.Run(() => bench.Editor.Sides[side].Active!.Tab.RequestClose());

        void Answer(string button)
        {
            Close(0);
            bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
            bench.App.FinishMotion();
            bench.App.Find(Role.Dialog).Find(Role.Button, button).Press();
            bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 0);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatIsWrittenWhileAClosingTextIsSaved_KeepsItOpen(bool closesWindow)
    {
        using var bench = new EditorBench();
        var disk = (PracticeDisk)bench.Disk;
        var text = bench.Open(Way).Text;
        bench.App.Type("mine ");
        using var isWriting = new ManualResetEventSlim();
        using var goesOn = new ManualResetEventSlim();
        disk.Writing = _ =>
        {
            isWriting.Set();
            goesOn.Wait(TimeSpan.FromSeconds(20));
        };
        bench.App.Run(() =>
        {
            if (closesWindow)
            {
                bench.Editor.Context.Window.RequestClose();
            }
            else
            {
                bench.Editor.Active.Active!.Tab.RequestClose();
            }
        });
        bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.FinishMotion();
        bench.App.Find(Role.Dialog).Find(Role.Button, "Save").Press();
        bench.App.WaitUntil(() => isWriting.IsSet);
        bench.App.FinishMotion();
        bench.App.Run(() => text.Document.Insert(0, "more "));
        goesOn.Set();
        bench.App.WaitUntil(() => bench.Get(() => !text.IsSaving));
        bench.App.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsFalse(bench.Get(() => bench.Session.HasEnded));
        Assert.StartsWith("mine ", disk.TryRead(bench.Folder.GetPath(Way))!);
        Assert.AreEqual(text, bench.Get(() => bench.View.Text));
        Assert.StartsWith("more mine ", bench.GetText(text));
        Assert.IsTrue(bench.Get(() => text.IsChanged));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AWindowThatCloses_AsksOnlyWhenChangesWouldBeLost(bool isKept)
    {
        using var folder = new TempFolder();
        using var bench = new EditorBench(store: isKept ? new EditorStore(folder.Path) : null);
        bench.Open(Way);
        bench.App.Type("mine ");
        bench.App.Run(bench.Editor.Context.Window.RequestClose);
        if (!isKept)
        {
            bench.App.WaitUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
            Assert.IsFalse(bench.Get(() => bench.Session.HasEnded));
            bench.App.FinishMotion();
            bench.App.Find(Role.Button, "Discard").Press();
        }

        bench.App.WaitUntil(() => bench.Session.HasEnded);
    }

    [TestMethod]
    public void TheTreeAndTheTab_SayTheSameOfATextWithChanges()
    {
        using var bench = new EditorBench();
        bench.Expand("src/", "src/Tideline/");
        bench.Open(Way);
        bench.App.Type("mine ");
        bench.App.FinishMotion();
        Assert.HasCount(1, bench.App.FindAll(Role.TreeItem, "Station.cs, Not saved"));
        Assert.HasCount(1, bench.App.FindAll(Role.Tab).Where(static tab => tab.Value == "Not saved").ToArray());
    }

    [TestMethod]
    public void ALineThatWasFound_BeginsAtItsStart_UnlessTheMatchWouldNotBeSeen()
    {
        var line = "        var level = station.GetLevel(time) + offset + correction.At(time);";
        var search = new XenoAtom.UI.Text.TextSearch("time", default);
        var found = FolderSearch.FindLines(search, "a.cs", new XenoAtom.UI.Text.TextSnapshot(line), 100, [], default)[0];
        Assert.AreEqual((line.Trim(), 8), found.GetShown(60));
        var (text, start) = found.GetShown(20);
        Assert.StartsWith("…", text);
        var place = found.Matches[0].Start - start;
        Assert.AreEqual("time", text.Substring(place, 4));
        Assert.IsLessThanOrEqualTo(20, place + 4);

        // A long line keeps only a part, and the place of the match stays right.
        var wide = FolderSearch.FindLines(search, "a.js", new XenoAtom.UI.Text.TextSnapshot(new string('x', 5000) + "time" + new string('y', 5000)), 100, [], default)[0];
        foreach (var room in (int[])[1, 8, 40, 4000])
        {
            (text, start) = wide.GetShown(room);
            Assert.AreEqual("time", text.Substring(wide.Matches[0].Start - start, 4));
        }
    }

    [TestMethod]
    public void ASmallWindow_ShowsWhatSomebodyAsksForInThePlaceOfTheCode()
    {
        using var bench = new EditorBench(new SizeF64(560, 700));
        bench.Open(Way);
        Assert.IsTrue(IsSeen(bench.View.Editor));
        bench.App.Run(() => bench.Editor.Context.Commands.ShowTree.Execute());
        bench.App.FinishMotion();
        Assert.IsTrue(IsSeen(bench.Editor.Tree.Filter) && !IsSeen(bench.View.Editor));
        bench.Open("readme.md");
        Assert.IsTrue(!IsSeen(bench.Editor.Tree.Filter) && IsSeen(bench.View.Editor));
        bench.Find("tide");
        Assert.IsTrue(IsSeen(bench.Editor.Find.Question) && !IsSeen(bench.View.Editor));
        bench.App.Run(() => bench.Editor.Context.Commands.FindInFiles.Execute());
        bench.App.Find(Role.Button, "Close the panel").Press();
        bench.App.FinishMotion();
        Assert.IsTrue(IsSeen(bench.View.Editor));

        bool IsSeen(Visual visual) => bench.Get(() => visual is { IsEffectivelyVisible: true, Window: not null, Size.Width: > 200 });
    }
}
