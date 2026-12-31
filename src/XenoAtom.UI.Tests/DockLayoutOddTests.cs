// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Tests;

/// <summary>Layouts from odd input, and what of a layout stays when something in it moves.</summary>
[TestClass]
public sealed class DockLayoutOddTests
{
    [TestMethod]
    [DataRow(DockSide.Bottom)]
    [DataRow(DockSide.Left)]
    public void APaneThatStandsTwiceInNewTools_IsThereOnce(DockSide side)
    {
        var layout = new DockLayout("x").WithTools(DockSide.Left, new DockGroup("y"), 200).WithTools(side, DockSplit.Column("x", "x"), 180);
        Assert.AreEqual(side, layout.SideOf("x"));
        Assert.AreEqual(1, layout.Items.Count(static item => item.Key == "x"));
    }

    [TestMethod]
    [DataRow(double.Epsilon, 1d)]
    [DataRow(1e-6, 1e9)]
    [DataRow(double.Epsilon, double.Epsilon)]
    [DataRow(double.NaN, double.PositiveInfinity)]
    public void TinyShares_AreRight(double first, double second)
    {
        var layout = DockLayout.Empty.WithTools(DockSide.Left, new DockSplit(false, [DockSplit.Row("a", "b"), new DockGroup()], [first, second]), 200);
        var tools = layout[DockSide.Left]!;
        Assert.AreEqual(1, ((DockSplit)tools.Content).Shares.Sum(), 1e-9);
        Assert.IsGreaterThanOrEqualTo(1, tools.Length);
        Assert.AreEqual(layout, DockLayout.Parse(layout.ToJson()));
    }

    [TestMethod]
    [DataRow(double.Epsilon)]
    [DataRow(1e-310)]
    [DataRow(1.5)]
    public void ATinySide_StaysOne_WhenAPartOfItGoes(double length)
    {
        var layout = DockLayout.Empty.WithTools(DockSide.Left, DockSplit.Row("a", "b"), length).Remove("a");
        Assert.IsGreaterThanOrEqualTo(1, layout[DockSide.Left]!.Length);
        Assert.AreEqual(layout, DockLayout.Parse(layout.ToJson()));
    }

    /// <summary>A window or a side of the defaults comes with what is known of it.</summary>
    [TestMethod]
    public void ANewTool_ComesIntoTheWindowOfItsNeighbor()
    {
        var saved = DockLayout.Empty.WithWindow(CreateWindow("files"));
        var layout = saved.WithNewToolsOf(DockLayout.Empty.WithWindow(CreateWindow("files", "new")));
        Assert.HasCount(1, layout.Windows);
        Assert.AreEqual("workspace", layout.WindowOf("new")!.Id);
        Assert.AreSame(layout.GroupOf("files"), layout.GroupOf("new"));

        static DockWindow CreateWindow(params string[] keys) => new(new DockGroup([.. keys.Select(static key => new DockItem(key))]), new SizeF64(400, 300)) { Id = "workspace" };
    }

    [TestMethod]
    public void NewToolsThatAreFolded_ComeFolded()
    {
        var defaults = DockStage.Ide.WithTools(DockSide.Right, DockSplit.Column("search", "tests"), 310).Fold(DockSide.Right, true);
        var layout = DockStage.Ide.WithNewToolsOf(defaults);
        Assert.IsTrue(layout.GroupOf("search")!.IsFolded && layout.GroupOf("tests")!.IsFolded);
        Assert.AreNotSame(layout.GroupOf("search"), layout.GroupOf("tests"));

        // One that comes into a group that is there takes it as it is.
        layout = DockStage.Ide.WithNewToolsOf(DockStage.Ide.Add(new DockItem("search"), DockPlace.With("files")).Fold("files", true));
        Assert.AreEqual(("files", false), (layout.GroupOf("search")!.Items[0].Key.Name, layout.GroupOf("search")!.IsFolded));
    }

    /// <summary>The large group covers all others, so what goes beside one of them has to be seen.</summary>
    [TestMethod]
    public void TheLargeGroup_IsItNoMore_WhenItGoesBesideAnotherOne()
    {
        var layout = new DockLayout(DockSplit.Row("a.cs", "b.cs")).Maximize("a.cs");
        Assert.IsNull(layout.Move("a.cs", DockPlace.Beside("b.cs", DockSide.Bottom)).Maximized);
        Assert.IsNull(layout.MoveGroup("a.cs", DockPlace.Beside("b.cs", DockSide.Bottom)).Maximized);

        // In its own row nothing goes anywhere.
        layout = new DockLayout(new DockGroup("a.cs", "b.cs")).Maximize("a.cs");
        Assert.IsNotNull(layout.Move("a.cs", DockPlace.With("b.cs")).Maximized);
        Assert.IsNotNull(layout.Move("b.cs", DockPlace.Before("a.cs")).Maximized);
    }

    [TestMethod]
    public void APaneThatGoesIntoAFoldedGroup_BringsItBack()
    {
        var layout = DockStage.Ide.Fold(DockSide.Left, true);
        Assert.IsFalse(layout.Move("output", DockPlace.With("files")).GroupOf("output")!.IsFolded);
        Assert.IsFalse(layout.Move("output", DockPlace.Tools(DockSide.Left)).GroupOf("output")!.IsFolded);
        Assert.IsFalse(layout.MoveGroup("output", DockPlace.With("files")).GroupOf("output")!.IsFolded);
        Assert.IsTrue(layout.Move("output", DockPlace.With("files")).GroupOf("outline")!.IsFolded);
    }
}
