// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Tools that are folded into the strips at the edges, and what comes out of them.</summary>
[TestClass]
public sealed class DockStripTests
{
    private static DockLayout Folded => DockStage.Ide.Fold(DockSide.Left, true);

    [TestMethod]
    public void AFoldedSide_LeavesItsIcons_AndOneOpensItAboveTheOthers()
    {
        using var ide = new DockStage(Folded);
        CollectionAssert.DoesNotContain(ide.Made, "files", "What is folded is not made.");
        var code = ide.Place("a.cs");
        var strip = code.Left;
        Assert.IsTrue(strip is > 20 and < 60, $"The strip has {strip}.");

        ide.App.Find(Role.ToggleButton, "files").Click();
        Assert.AreEqual(code, ide.Place("a.cs"), "It lies above and moves nothing.");
        Assert.AreEqual(strip, ide.Place("files").Left);
        Assert.IsTrue(ide.Content("files").IsFocused);
        Assert.IsTrue(ide.Dock.Layout.GroupOf("files")!.IsFolded);
        Assert.AreEqual("files", ide.Dock.ActivePane!.Title);
    }

    [TestMethod]
    public void AnIcon_GoesToTheOtherEdge_WithItsTool()
    {
        var right = new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Right, "files", 200).Fold(DockSide.Right, true);
        var left = new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Left, "files", 200).Fold(DockSide.Left, true);
        using var ide = new DockStage(left);
        foreach (var layout in new[] { right, left, right })
        {
            ide.Dock.Layout = layout;
            ide.App.Turn();
            ide.App.Find(Role.ToggleButton, "files").Click();
            Assert.AreEqual(layout == left, ide.Place("files").Left < 500);
        }
    }

    [TestMethod]
    [DataRow("escape")]
    [DataRow("icon")]
    [DataRow("document")]
    public void WhatIsAbove_GoesWhenItIsDone(string way)
    {
        using var ide = new DockStage(Folded);
        ide.Click(ide.Content("a.cs"));
        ide.App.Find(Role.ToggleButton, "files").Click();
        Assert.IsNotNull(ide.Content("files").Window);
        switch (way)
        {
            case "escape":
                ide.App.PressKey(Key.Escape);
                break;
            case "icon":
                ide.App.Find(Role.ToggleButton, "files").Click();
                break;
            default:
                ide.App.MovePointer(new PointF64(800, 200));
                ide.App.PointerDown();
                ide.App.PointerUp();
                break;
        }

        Assert.IsNull(ide.Content("files").Window);
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
        Assert.IsTrue(ide.Dock.Layout.GroupOf("files")!.IsFolded);
    }

    [TestMethod]
    public void ThePin_BringsItBackIntoTheLayout()
    {
        using var ide = new DockStage(Folded);
        ide.App.Find(Role.ToggleButton, "files").Click();
        ide.App.Find(Role.Button, UIStrings.English.PinPane).Click();
        Assert.IsFalse(ide.Dock.Layout.GroupOf("files")!.IsFolded);
        Assert.IsTrue(ide.Content("files").IsFocused);
        Assert.IsTrue(ide.Dock.Layout.GroupOf("outline")!.IsFolded, "The other group stays folded.");
        Assert.HasCount(1, ide.App.FindAll(Role.ToggleButton));
    }

    [TestMethod]
    public void AlwaysThere_TheIconsOpenAndFoldTheirSide()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.Strips = DockStripMode.Always;
        ide.App.Turn();
        Assert.HasCount(4, ide.App.FindAll(Role.ToggleButton));
        var width = ide.Place("a.cs").Width;
        ide.App.Find(Role.ToggleButton, "files").Click();
        Assert.IsTrue(ide.Dock.Layout.GroupOf("files")!.IsFolded);
        ide.App.Find(Role.ToggleButton, "outline").Click();
        Assert.IsGreaterThan(width, ide.Place("a.cs").Width);
        ide.App.Find(Role.ToggleButton, "problems").Click();
        Assert.IsTrue(ide.Content("problems").IsFocused, "It opens a tab of a side that is there.");
        ide.App.Find(Role.ToggleButton, "files").Click();
        ide.App.Find(Role.ToggleButton, "outline").Click();
        Assert.AreEqual(width, ide.Place("a.cs").Width);
    }

    /// <summary>A half is the middle of the panes, and not of the panes with the strips.</summary>
    [TestMethod]
    [DataRow(DockStripMode.Folded)]
    [DataRow(DockStripMode.Always)]
    public void TheValueOfASeam_CountsBetweenTheStrips(DockStripMode strips)
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Left, new DockGroup("files"), 200));
        ide.Dock.Strips = strips;
        ide.App.Turn();
        ide.App.Find(Role.Splitter).Fill("0.5");
        ide.App.Turn();
        var (files, code) = (ide.Tab("files").View!, ide.Tab("a.cs").View!);
        Assert.AreEqual(code.Size.Width, files.Size.Width, 6, "Both have the same width.");
    }

    [TestMethod]
    public void TheSeamOfAFoldedSide_ChangesItsLength()
    {
        using var ide = new DockStage(Folded);
        ide.App.Find(Role.ToggleButton, "files").Click();
        var place = ide.Place("files");
        ide.App.MovePointer(new PointF64(place.Right + 1, 300));
        ide.App.PointerDown();
        ide.App.MovePointer(new PointF64(place.Right + 51, 300));
        ide.App.PointerUp();
        Assert.AreEqual(place.Width + 50, ide.Place("files").Width);
        Assert.AreEqual(250, ide.Dock.Layout[DockSide.Left]!.Length);
    }

    [TestMethod]
    public void AnIconWithoutRoom_IsInAMenu()
    {
        var names = Enumerable.Range(1, 30).Select(i => $"tool {i}").ToArray();
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Right, new DockGroup([.. names.Select(name => (DockItem)name)]), 200).Fold(DockSide.Right, true));
        Assert.IsLessThan(30, ide.App.FindAll(Role.ToggleButton).Count);
        ide.App.Find(Role.Button, UIStrings.English.AllTools).Click();
        ide.App.Find(Role.MenuItem, "tool 30").Click();
        Assert.IsTrue(ide.Content("tool 30").IsFocused);
    }

    [TestMethod]
    public void WhatWantsAttention_IsQuietWhenSomebodyIsThere()
    {
        using var ide = new DockStage(DockStage.Ide);
        var problems = ide.Dock.Find("problems")!;
        problems.WantsAttention = true;
        ide.App.Turn();
        Assert.IsTrue(problems.WantsAttention);
        ide.Dock.Show("problems");
        ide.App.Turn();
        Assert.IsFalse(problems.WantsAttention);
    }
}
