// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Files.Tests;

/// <summary>What somebody does with files: with the keyboard, the pointer, the menus and other apps.</summary>
[TestClass]
public sealed class ActionTests
{
    [TestMethod]
    public void ANewFolder_GetsItsNameAtOnce()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.App.PressKey(Key.N, KeyModifiers.Control | KeyModifiers.Shift);
        bench.PassUntil(() => bench.Files.Active.List.Grid.IsEditing, "Nobody can write the name of the new folder.");
        bench.App.Type("Old ones");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Names is ["Old ones", ..] && bench.View.GetSelected() is [{ Name: "Old ones" }]);
        Assert.IsNotNull(bench.Source.Look(bench.Path("Letters/Old ones")));

        // The tree has it too, and both steps go back.
        bench.PassUntil(() => bench.Pane.Current!.Children.Items is [{ Name: "Old ones" }] || !bench.Pane.Current.Children.IsLoaded);
        bench.Undo();
        bench.PassUntil(() => bench.Names is ["New folder", ..]);
        bench.Undo();
        bench.PassUntil(() => bench.Names is ["Contract.pdf", "Garden.txt", "To the school.txt"]);
    }

    [TestMethod]
    public void F2_WritesAnotherName_WithoutTheEnding()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.F2);
        bench.App.Type("Zoo");
        bench.App.PressKey(Key.Enter);
        CollectionAssert.Contains(bench.Names, "Zoo.txt", "The new name is there at once.");
        bench.PassUntil(() => bench.Names is ["Contract.pdf", "To the school.txt", "Zoo.txt"] && bench.View.GetSelected() is [{ Name: "Zoo.txt" }]);

        // One that is there already stays, and so does the old name.
        bench.App.PressKey(Key.F2);
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.Type("Contract.pdf");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.App.GetTree().Contains("Contract.pdf is there already", StringComparison.Ordinal));
        CollectionAssert.AreEqual((string[])["Contract.pdf", "To the school.txt", "Zoo.txt"], bench.Names);
    }

    [TestMethod]
    public void Undo_MeansTheRenameThatStillRuns()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Contract.pdf").Click();
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.Files.Changes.UndoName == "Delete Contract.pdf");
        using var gate = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "Rename")
            {
                gate.Wait();
            }
        };
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.F2);
        bench.App.Type("Zoo");
        bench.App.PressKey(Key.Enter);
        Assert.AreEqual("Rename Garden.txt", bench.Files.Changes.UndoName);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        gate.Set();
        bench.PassUntil(() => bench.Files.Changes.UndoName == "Delete Contract.pdf");
        CollectionAssert.AreEquivalent((string[])["Garden.txt", "To the school.txt"], bench.Disk.GetNames("Letters").ToArray());
    }

    /// <summary>The rename and its undo are over before the folder was read once. For the disk nothing has changed, and the list has shown the new name already.</summary>
    [TestMethod]
    public void AQuickUndoOfARename_BringsTheNameBack()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Pass(3);
        var letters = bench.Path("Letters");
        using var gate = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, path) =>
        {
            if (step == "Read" && path == letters)
            {
                gate.Wait();
            }
        };
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.F2);
        bench.App.Type("Zoo");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Disk.GetNames("Letters").Contains("Zoo.txt") && bench.Files.Changes.UndoName == "Rename Garden.txt");
        CollectionAssert.Contains(bench.Names, "Zoo.txt");
        bench.Undo();
        gate.Set();
        bench.PassUntil(() => bench.Names is ["Contract.pdf", "Garden.txt", "To the school.txt"] && bench.View.GetSelected() is [{ Name: "Garden.txt" }]);
    }

    [TestMethod]
    public void Delete_IsTheTrash_AndTheMessageHasUndo()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.Down, KeyModifiers.Shift);
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.Names is ["Contract.pdf"]);
        CollectionAssert.AreEquivalent((string[])["Garden.txt", "To the school.txt"], bench.Disk.Trash.ToArray());

        // The files are gone before the work has ended, and the message comes with its end.
        bench.PassUntil(() => bench.App.Exists(Role.Button, "Undo: Delete 2 items"));
        bench.App.Find(Role.Button, "Undo: Delete 2 items").Click();
        bench.PassUntil(() => bench.Names.Length == 3 && bench.View.GetSelected().Count == 2);
        Assert.IsEmpty(bench.Disk.Trash);
    }

    [TestMethod]
    public void CutAndPaste_Move_AndCopyAndPaste_Copy()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.X, KeyModifiers.Control);
        bench.Open("Code");
        bench.App.Find(Role.Grid, "Files").Focus();
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.Names.Contains("Garden.txt") && bench.View.GetSelected() is [{ Name: "Garden.txt" }]);
        Assert.IsNull(bench.Source.Look(bench.Path("Letters/Garden.txt")));

        // In the same folder a copy gets another name.
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.Names.Contains("Garden 2.txt"));
        Assert.IsNotNull(bench.Source.Look(bench.Path("Code/Garden.txt")));
        bench.Undo();
        bench.Undo();
        bench.PassUntil(() => bench.Source.Look(bench.Path("Letters/Garden.txt")) is not null);
        bench.PassUntil(() => bench.Names is ["data", "kettle.cs", "kettle.zip", "readme.md"]);
    }

    [TestMethod]
    public void ADrag_GoesToAFolder_InTheListInTheTreeAndInTheWay()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Open("Code");
        bench.Drag("readme.md", bench.Row("data"));
        bench.PassUntil(() => bench.Source.Look(bench.Path("Code/data/readme.md")) is not null && bench.Names.Length == 3);
        bench.Drag("kettle.cs", bench.App.Find(Role.TreeItem, "Letters"));
        bench.PassUntil(() => bench.Source.Look(bench.Path("Letters/kettle.cs")) is not null && bench.Names.Length == 2);
        bench.Drag("kettle.zip", bench.App.Find(Role.Link, "Practice disk"));
        bench.PassUntil(() => bench.Source.Look(bench.Path("kettle.zip")) is not null && bench.Names is ["data"]);

        // To its own place nothing goes, and no work begins.
        bench.Drag("data", bench.App.Find(Role.TreeItem, "Code"));
        bench.Pass(.3);
        Assert.AreEqual("Move kettle.zip", bench.Files.Changes.UndoName);
    }

    [TestMethod]
    public void AnotherDisk_GetsACopy()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Disk.AddDisk("Stick");
        bench.App.PressKey(Key.F5);
        bench.PassUntil(() => bench.Names.Contains("Stick"));
        bench.PassUntil(() => bench.App.FindAll(Role.TreeItem, static node => node.Name == "Stick").Count == 1);
        bench.Drag("Letters", bench.Row("Stick"));
        bench.PassUntil(() => bench.Source.Look(bench.Path("Stick/Letters/Garden.txt")) is not null);
        Assert.IsNotNull(bench.Source.Look(bench.Path("Letters/Garden.txt")));
        bench.PassUntil(() => bench.Files.Changes.UndoName == "Copy Letters");
    }

    [TestMethod]
    public void AQuestion_IsForTheWholeWork_OrForOneFile()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.Disk.Write("Code/Garden.txt", "another");
        bench.Disk.Write("Code/Contract.pdf", "another");
        bench.Open("Letters");
        bench.App.Find(Role.Grid, "Files").Focus();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.Row("Garden.txt").DragTo(bench.App.Find(Role.TreeItem, "Code"));
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        StringAssert.Contains(bench.App.GetTree(), "Contract.pdf is in Code already");
        bench.App.PressKey(Key.Escape);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 0);

        // Longer than a double click, because the same row is pressed again.
        bench.Pass(1);
        Assert.HasCount(3, bench.Names, "Escape is for all of it.");

        bench.Row("Garden.txt").DragTo(bench.App.Find(Role.TreeItem, "Code"));
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.Find(Role.CheckBox, "Do the same for all others like this").Click();
        bench.App.Find(Role.Button, "Replace").Click();
        bench.PassUntil(() => bench.Names.Length == 0);
        CollectionAssert.AreEquivalent((string[])["Contract.pdf", "Garden.txt"], bench.Disk.Trash.ToArray());
        bench.Undo();
        bench.PassUntil(() => bench.Names.Length == 3 && bench.Disk.Trash.Count == 0);
    }

    [TestMethod]
    public void WhatTheTrashDoesNotTake_StaysUnlessSomebodySaysSo()
    {
        using var bench = new FilesBench();
        bench.Disk.Main.HasTrash = false;
        bench.Open("Letters");
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);

        // Enter is the safe answer.
        Assert.IsTrue(bench.App.Find(Role.Button, "Keep").IsFocused);
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 0);
        bench.Pass(.5);
        Assert.HasCount(3, bench.Names);

        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.Find(Role.Button, "Delete for good").Click();
        bench.PassUntil(() => bench.Names.Length == 2);
        bench.Undo();
        bench.PassUntil(() => bench.App.GetTree().Contains("Garden.txt was deleted for good. Nothing was undone.", StringComparison.Ordinal));
        Assert.IsNull(bench.Files.Changes.UndoName);
    }

    [TestMethod]
    public void ALongCopy_ShowsWhereItIs_AndCanBeCanceled()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        using var gate = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "CopyPart")
            {
                gate.Wait();
            }
        };
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.Pass(1.5);
        bench.App.Find(Role.ProgressBar, "Copy Garden.txt");

        // Another name does not wait for it, and a second copy does.
        bench.Row("Contract.pdf").Click();
        bench.App.PressKey(Key.F2);
        bench.App.Type("Paper");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Source.Look(bench.Path("Letters/Paper.pdf")) is not null);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.Pass(1.5);
        StringAssert.Contains(bench.App.GetTree(), "Waits for the work before it");

        foreach (var button in bench.App.FindAll(Role.Button, static node => node.Name == "Cancel"))
        {
            button.Click();
        }

        gate.Set();
        bench.PassUntil(() => bench.App.FindAll(Role.ProgressBar).Count == 0);
        bench.Pass(.5);
        CollectionAssert.AreEqual((string[])["Garden.txt", "Paper.pdf", "To the school.txt"], bench.Names);
        Assert.HasCount(3, bench.Disk.GetNames("Letters"), "No part of the copy is left.");
    }

    [TestMethod]
    public void FilesOfAnotherApp_ComeAsACopy_AndGoOutWithTheirPaths()
    {
        using var temp = new TempFolder();
        temp.Write("disk/here/a.txt", "1");
        temp.Write("other/b.txt", "2");
        using var bench = new FilesBench(create: _ => new ComputerFiles(new FolderOfTrash(temp), temp.Get("disk")));
        bench.Open("here");
        bench.App.System.Drag.MoveTo(bench.App.Find(Role.Grid, "Files"));
        bench.App.System.Drag.Drop(temp.Get("other/b.txt"));
        bench.PassUntil(() => bench.Names is ["a.txt", "b.txt"]);
        Assert.IsTrue(File.Exists(temp.Get("other/b.txt")));

        // What was cut in another app moves.
        temp.Write("other/c.txt", "3");
        bench.App.System.Clipboard.Data = new ClipboardData { Files = new FileList([temp.Get("other/c.txt")]), IsCut = true };
        bench.App.Find(Role.Grid, "Files").Focus();
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.Names is ["a.txt", "b.txt", "c.txt"]);
        Assert.IsFalse(File.Exists(temp.Get("other/c.txt")));

        bench.Row("a.txt").Click();
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual(temp.Get("disk/here/a.txt"), bench.App.System.Clipboard.Data!.Files!.Single().Path);
    }

    [TestMethod]
    public void AFolderInTheTree_GetsAnotherName_AndGoesIntoTheTrash()
    {
        using var bench = new FilesBench();
        bench.ShowTree();
        bench.App.Find(Role.TreeItem, "Letters").Click();
        bench.PassUntil(() => bench.Pane.Current!.Name == "Letters");
        bench.App.PressKey(Key.F2);
        bench.App.Type("Mail");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Pane.Current!.Name == "Mail" && bench.Names.Length == 3);
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.Pane.Current!.Name == "Practice disk" && !bench.Names.Contains("Mail"));

        // The disk itself has no other name here, and nobody deletes it.
        bench.App.Find(Role.TreeItem, "Practice disk").Click();
        bench.App.PressKey(Key.F2);
        Assert.IsFalse(bench.Files.Tree.IsRenaming);
        bench.App.PressKey(Key.Delete);
        bench.Pass(.5);
        Assert.AreEqual("Delete Mail", bench.Files.Changes.UndoName);
    }

    [TestMethod]
    public void TheMenu_IsAboutTheRowBelowIt()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Row("Garden.txt").RightClick();
        bench.App.Find(Role.MenuItem, "Copy").Click();
        bench.App.Find(Role.Grid, "Files").ShowMenu();
        bench.App.Find(Role.MenuItem, "Paste").Click();
        bench.PassUntil(() => bench.Names.Contains("Garden 2.txt"));
        bench.Row("Contract.pdf").RightClick();
        bench.App.Find(Role.MenuItem, "Move to trash").Click();
        bench.PassUntil(() => bench.Names is ["Garden.txt", "Garden 2.txt", "To the school.txt"] or ["Garden 2.txt", "Garden.txt", "To the school.txt"]);
    }

    [TestMethod]
    public void AWindowThatStaysForACopy_StillFollowsTheFolder()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        using var gate = new ManualResetEventSlim();
        bench.Disk.OnStep = (step, _) =>
        {
            if (step == "CopyPart")
            {
                gate.Wait();
            }
        };
        bench.Row("Garden.txt").Click();
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.App.Application.BackgroundTasks.Count == 1);
        bench.App.Run(() => bench.App.Window.RequestClose());
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 1);
        bench.App.PressKey(Key.Escape);
        bench.PassUntil(() => bench.App.FindAll(Role.Dialog).Count == 0);
        gate.Set();
        bench.PassUntil(() => bench.Names.Contains("Garden 2.txt"), "Nobody reads the folder any more.");
    }
}
