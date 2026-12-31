// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Several layouts with names.</summary>
[TestClass]
public sealed class DockLayoutsTests
{
    private static DockLayout Run => new DockLayout(new DockGroup()).WithTools(DockSide.Right, DockSplit.Column("output", "files"), 300);

    [TestMethod]
    public void AnotherLayout_MovesTheTools_AndKeepsTheDocuments()
    {
        using var ide = Create();
        var row = ide.Tab("files").View;
        var (files, outline) = (ide.Content("files"), ide.Content("outline"));
        ide.Drag("problems", new PointF64(995, 300));
        ide.Dock.ShowLayout("run");
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs", ide.Documents);
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("files"));
        Assert.AreSame(row, ide.Tab("files").View, "The group goes to its place, so somebody sees where it is now.");
        Assert.AreEqual("run", ide.Dock.LayoutName);
        ide.Dock.Show("c.cs", DockPlace.Documents);
        ide.Dock.ShowLayout("edit");
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, c.cs", ide.Documents);
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("files"));
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("problems"), "It remembers what the user has moved.");
        Assert.AreSame(files, ide.Content("files"), "Nothing is made again.");
        Assert.AreSame(outline, ide.Content("outline"), "Also what the other layout did not have.");
        Assert.IsFalse(ide.Dock.ShowLayout("nothing"));

        ide.Dock.ResetLayout();
        ide.App.Turn();
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf("problems"));
        Assert.AreEqual("a.cs, b.cs, c.cs", ide.Documents);
    }

    [TestMethod]
    public void WhatIsSaved_ComesBack_AndANewToolGetsItsPlace()
    {
        string saved;
        using (var ide = Create())
        {
            ide.Dock.ShowLayout("run");
            ide.Dock.Show("c.cs", DockPlace.Documents);
            saved = ide.Dock.SaveLayouts();
        }

        using var next = new DockStage(DockLayout.Empty);
        next.Dock.AddLayout("edit", DockStage.Ide);
        next.Dock.AddLayout("run", Run.WithTools(DockSide.Left, new DockGroup("variables"), 220));
        Assert.IsTrue(next.Dock.LoadLayouts(saved));
        next.App.Turn();
        Assert.AreEqual("run", next.Dock.LayoutName);
        Assert.AreEqual("a.cs, b.cs, c.cs", next.Documents);
        Assert.AreEqual(DockSide.Left, next.Dock.Layout.SideOf("variables"));
        CollectionAssert.AreEqual(new[] { "edit", "run" }, next.Dock.LayoutNames.ToArray());
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("[]")]
    [DataRow("{\"layouts\":{\"edit\":3}}")]
    [DataRow("{\"layouts\":{\"edit\":{\"documents\":3}}}")]
    public void AFileThatIsBroken_ChangesNothing(string? json)
    {
        using var ide = Create();
        var before = ide.Dock.Layout;
        Assert.IsFalse(ide.Dock.LoadLayouts(json));
        Assert.AreEqual(before, ide.Dock.Layout);
    }

    private static DockStage Create()
    {
        var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide);
        ide.Dock.AddLayout("run", Run);
        ide.App.Turn();
        return ide;
    }
}
