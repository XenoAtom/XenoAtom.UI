// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Files.Model;
using Files.Sources;
using Files.Views;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Testing;

namespace Files.Tests;

/// <summary>The head of a folder, the signs of folders and what a page says.</summary>
[TestClass]
public class LookTests
{
    private static readonly string[] s_endings = ["pdf", "jpg", "mp3", "mp4", "cs", "zip", "ttf", "xyz"];

    /// <summary>Filters for all types need two lines and more with large texts. In a low window they are among the options, so the files keep their room.</summary>
    [TestMethod]
    [DataRow(1012, 350)]
    [DataRow(1012, 430)]
    public void InALowWindow_TheFilesKeepTheirRoom(int width, int height)
    {
        using var bench = new FilesBench(new SizeF64(width, height), Theme.Aubade with { TextScale = 2 }, static time =>
        {
            var disk = new PracticeFiles(time);
            for (var i = 0; i < 24; i++)
            {
                disk.AddFile($"All/File {i}.{s_endings[i % s_endings.Length]}", i < 8 ? 2_000_000 : 1000, i % 2 == 0 ? time.GetUtcNow().UtcDateTime.AddDays(-1) : time.GetUtcNow().UtcDateTime.AddDays(-90));
            }

            disk.AddFolder("All/Folder");
            return disk;
        });
        bench.Open("All");
        bench.Show(FilesView.List);
        bench.Row("Folder").Select();
        bench.App.FinishMotion();
        Assert.IsGreaterThan(50, bench.List.ScrollPart.Bind.Viewport.Peek().Height, bench.App.GetTree());

        bench.App.Find(Role.Button, "View options").Click();
        bench.App.FinishMotion();
        bench.App.Find(Role.ToggleButton, "Pictures").Click();
        Assert.HasCount(3, bench.Names);
    }

    /// <summary>The head has the same height at each place of the list, so a file moves by what somebody scrolls and by nothing else.</summary>
    [TestMethod]
    public void TheHead_KeepsItsHeight_WhileSomebodyScrolls()
    {
        using var bench = new FilesBench(new SizeF64(1200, 700), create: static time =>
        {
            var disk = new PracticeFiles(time);
            for (var i = 0; i < 200; i++)
            {
                disk.AddFile($"Many/File {i:000}.txt", i);
            }

            return disk;
        });
        bench.Open("Many");
        bench.Show(FilesView.List);
        var (chip, row) = (bench.App.Find(Role.ToggleButton, "All").Bounds, bench.Row("File 010.txt").Bounds);
        bench.App.Run(() => bench.List.ScrollPart.ScrollTo(new PointF64(0, 100), Motion.None));
        bench.App.FinishMotion();
        Assert.AreEqual(chip, bench.App.Find(Role.ToggleButton, "All").Bounds);
        Assert.AreEqual(row.Top - 100, bench.Row("File 010.txt").Bounds.Top, .01);
    }

    [TestMethod]
    public void AFolderThatBecomesALink_GetsItsSign()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        var folder = bench.Pane.Current!;
        bench.App.Run(() => bench.Session.SetPinned(folder, true));
        bench.Open("Code");
        bench.App.FinishMotion();
        var before = bench.App.Capture();
        bench.App.Run(() => folder.IsLink = true);
        Assert.IsFalse(before.Pixels.SequenceEqual(bench.App.Capture().Pixels));
    }

    /// <summary>The signs of all folders ask for the open one when they are drawn.</summary>
    [TestMethod]
    [DoNotParallelize]
    public void TheOpenFolder_IsFoundWithoutAnAllocation()
    {
        using var bench = new FilesBench();
        bench.Open("Letters");
        PaneView? active = null;
        for (var i = 0; i < 100; i++)
        {
            active = bench.Files.Active;
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            active = bench.Files.Active;
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsNotNull(active);
    }

    [TestMethod]
    public void TheOptions_TakeAColorBack()
    {
        using var bench = new FilesBench(new SizeF64(1200, 800));
        bench.Open("Letters");
        var folder = bench.Pane.Current!;
        bench.App.Find(Role.Button, "View options").Click();
        bench.App.FinishMotion();
        Assert.IsTrue(bench.App.Find(Role.RadioButton, "No color of its own").IsSelected);
        bench.App.Find(Role.RadioButton, "Rose").Click();
        Assert.AreEqual(FolderColor.Rose, folder.Color);
        bench.App.Find(Role.RadioButton, "No color of its own").Click();
        Assert.IsNull(folder.OwnColor);
        Assert.IsTrue(bench.App.Find(Role.RadioButton, "No color of its own").IsSelected);
    }

    /// <summary>A search also finds what is some folders deeper. It has the color that it has in its own folder.</summary>
    [TestMethod]
    public void WhatASearchFinds_HasItsOwnColor()
    {
        using var bench = new FilesBench(create: static time =>
        {
            var disk = new PracticeFiles(time);
            disk.AddFile("Code/App/data/a.txt", 1);
            disk.AddFile("Code/Other/data/a.txt", 1);
            return disk;
        });
        bench.Open("Code/App/data");
        bench.App.Run(() => bench.Session.SetColor(bench.Pane.Current!, FolderColor.Rose));
        bench.App.Run(() => bench.Pane.Open(bench.Session.Places[0]));
        bench.WaitForFiles();
        bench.App.Find(Role.SearchBox, "Search").Fill("data");
        bench.PassUntil(() => bench.View is { IsSearching: false, Items.Count: 2 });
        var colors = bench.View.Items.Select(entry => (ThemeColor?)bench.Files.Context.GetColor(entry, bench.Pane.Current)).ToArray();
        Assert.HasCount(1, colors.Where(static color => color is null));
        Assert.Contains(FileHues.Get(FolderColor.Rose), colors);
    }

    [TestMethod]
    [DataRow("Letter.pdf", "PDF")]
    [DataRow("archive.tar.gz", "GZ")]
    [DataRow(".env", "")]
    [DataRow(".zshrc", "")]
    [DataRow("readme", "")]
    [DataRow("a.", "")]
    [DataRow("a.longer", "")]
    [DataRow("a.b-c", "")]
    public void APage_HasTheEndingOfItsName(string name, string expected)
    {
        Span<char> ending = stackalloc char[5];
        Assert.AreEqual(expected, ending[..FileArt.WriteEnding(name, ending)].ToString());
    }
}
