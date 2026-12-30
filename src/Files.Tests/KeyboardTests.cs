// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Sources;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace Files.Tests;

/// <summary>All that somebody does who has no pointer.</summary>
[TestClass]
public sealed class KeyboardTests
{
    /// <summary>The keys go to the files from the start, and still when the list of a folder becomes tiles.</summary>
    [TestMethod]
    [DataRow(1500)]
    [DataRow(420)]
    public void TheFiles_HaveTheKeyboard_WhereverSomebodyGoes(int width)
    {
        using var bench = new FilesBench(new SizeF64(width, 640), create: PracticeFiles.CreateSample);
        AssertInFiles(bench);
        bench.App.Type("Pic");
        Assert.AreEqual("Pictures", bench.View.GetSelected().Single().Name);
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Pane.Current?.Name == "Pictures" && bench.List == bench.Files.Active.List.Tiles);
        bench.WaitForFiles();
        AssertInFiles(bench);
        bench.App.PressKey(Key.Down);
        Assert.HasCount(1, bench.View.GetSelected());

        bench.App.PressKey(Key.D3, KeyModifiers.Control);
        bench.WaitForFiles();
        Assert.AreEqual(bench.Files.Active.List.Grid, bench.List);
        AssertInFiles(bench);
        bench.App.PressKey(Key.Up, KeyModifiers.Alt);
        bench.PassUntil(() => bench.Pane.Current?.Name == "Ada");
        bench.WaitForFiles();
        AssertInFiles(bench);
        Assert.AreEqual("Pictures", bench.View.GetSelected().Single().Name, "Where somebody comes from is selected.");

        bench.App.PressKey(Key.T, KeyModifiers.Control);
        bench.WaitForFiles();
        AssertInFiles(bench);
        bench.App.PressKey(Key.Tab, KeyModifiers.Control);
        bench.WaitForFiles();
        AssertInFiles(bench);
        bench.App.PressKey(Key.D, KeyModifiers.Control);
        bench.WaitForFiles();
        AssertInFiles(bench);
        var second = bench.Files.Active;
        bench.App.PressKey(Key.F6);
        bench.WaitForFiles();
        Assert.AreNotEqual(second, bench.Files.Active);
        AssertInFiles(bench);
    }

    [TestMethod]
    public void TheFirstThingOfAll_CanBeARename()
    {
        using var bench = new FilesBench();
        bench.App.PressKey(Key.End);
        var last = bench.Names[^1];
        bench.App.PressKey(Key.F2);
        bench.App.FinishMotion();
        bench.App.Type("Zebra");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Names.Any(static name => name.StartsWith("Zebra", StringComparison.Ordinal)), $"{last} has its old name.");
    }

    [TestMethod]
    [DataRow(FilesView.List)]
    [DataRow(FilesView.Tiles)]
    public void AFile_IsRenamedCopiedDeletedAndBack(FilesView view)
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        bench.Show(view);
        bench.App.Type("Gar");
        bench.App.PressKey(Key.F2);
        bench.App.FinishMotion();
        bench.App.Type("Flowers");
        bench.App.PressKey(Key.Enter);
        bench.PassUntil(() => bench.Names.Contains("Flowers.txt"));
        AssertInFiles(bench);

        bench.App.PressKey(Key.C, KeyModifiers.Control);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        bench.PassUntil(() => bench.Names.Length == 4);
        AssertInFiles(bench);
        bench.App.PressKey(Key.Delete);
        bench.PassUntil(() => bench.Names.Length == 3);
        AssertInFiles(bench);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        bench.PassUntil(() => bench.Names.Length == 4);
        AssertInFiles(bench);
    }

    [TestMethod]
    [DataRow(1500)]
    [DataRow(420)]
    public void ASearch_AMenu_AndTheCommands_GiveTheKeyboardBack(int width)
    {
        using var bench = new FilesBench(new SizeF64(width, 640), create: PracticeFiles.CreateSample);
        bench.App.PressKey(Key.F, KeyModifiers.Control);
        bench.App.Type("lake");
        bench.PassUntil(() => bench.View.Items.Count is > 0 and < 5 && !bench.View.IsSearching);
        bench.App.PressKey(Key.Down);
        AssertInFiles(bench);
        bench.App.PressKey(Key.Down);
        Assert.HasCount(1, bench.View.GetSelected());
        bench.App.PressKey(Key.F, KeyModifiers.Control);
        bench.App.PressKey(Key.Escape);
        bench.PassUntil(() => bench.View.Filter.Term.Length == 0);
        bench.App.PressKey(Key.Escape);
        AssertInFiles(bench);
        bench.WaitForFiles();

        bench.App.PressKey(Key.Home);
        bench.App.PressKey(Key.F10, KeyModifiers.Shift);
        Assert.HasCount(1, bench.App.FindAll(Role.Menu), bench.App.GetTree().ToString());
        bench.App.PressKey(Key.Escape);
        AssertInFiles(bench);

        bench.App.PressKey(Key.K, KeyModifiers.Control);
        bench.App.Type("wall");
        bench.App.PressKey(Key.Enter);
        bench.WaitForFiles();
        Assert.AreEqual(bench.Files.Active.List.Wall, bench.List);
        AssertInFiles(bench);
    }

    /// <summary>In a small window the places and the preview take the place of the files, and the keyboard goes with them.</summary>
    [TestMethod]
    public void WhatTakesThePlaceOfTheFiles_HasTheKeyboard()
    {
        using var bench = new FilesBench(new SizeF64(420, 640), create: PracticeFiles.CreateSample);
        bench.App.PressKey(Key.B, KeyModifiers.Control);
        bench.App.FinishMotion();
        Assert.IsFalse(HasKeyboard(bench, bench.List));
        Assert.IsTrue(HasKeyboard(bench, bench.Files.SideBar.Visual), bench.App.GetTree().ToString());
        bench.App.PressKey(Key.B, KeyModifiers.Control);
        bench.App.FinishMotion();
        AssertInFiles(bench);

        bench.App.Type("Mus");
        bench.App.PressKey(Key.P, KeyModifiers.Control);
        bench.App.FinishMotion();
        Assert.IsFalse(HasKeyboard(bench, bench.List));
        bench.App.PressKey(Key.P, KeyModifiers.Control);
        bench.App.FinishMotion();
        AssertInFiles(bench);
        Assert.AreEqual("Music", bench.View.GetSelected().Single().Name);
    }

    private static void AssertInFiles(FilesBench bench) => Assert.AreSame(bench.List, bench.List.Window?.FocusedVisual, $"{bench.List.Window?.FocusedVisual?.ToString() ?? "Nobody"} has it.\n{bench.App.GetTree()}");

    private static bool HasKeyboard(FilesBench bench, Visual around)
    {
        for (var visual = around.Window?.FocusedVisual; visual is not null; visual = visual.Parent)
        {
            if (visual == around)
            {
                return true;
            }
        }

        return false;
    }
}
