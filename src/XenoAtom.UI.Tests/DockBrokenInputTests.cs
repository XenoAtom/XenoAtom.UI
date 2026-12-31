// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A file of an app can be broken, old or from somebody else. It is refused or made right, and nothing that is open is lost.</summary>
[TestClass]
public sealed class DockBrokenInputTests
{
    [TestMethod]
    [DataRow("{\"\\uD800\":1}")]
    [DataRow("{\"documents\":{\"\\uD800\":1}}")]
    public void ANameThatIsNoText_IsRefused(string json)
    {
        Assert.IsFalse(DockLayout.TryParse(json, out _));
        Assert.ThrowsExactly<JsonException>(() => DockLayout.Parse(json));
    }

    [TestMethod]
    [DataRow("{\"current\":42,\"layouts\":{}}")]
    [DataRow("{\"layouts\":{\"other\":{}}}")]
    [DataRow("{\"layouts\":{\"\\uD800\":{}}}")]
    [DataRow("{\"layouts\":{\"edit\":{\"\\uD800\":1}}}")]
    [DataRow("{\"current\":\"\\uD800\",\"layouts\":{\"edit\":{}}}")]
    public void AFileWithNothingForTheApp_ChangesNothing(string json)
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide);
        ide.App.Turn();
        ide.Drag("problems", new PointF64(995, 300));
        ide.App.Run(() => ide.Dock.Show("new.cs", DockPlace.Documents));
        var before = ide.Dock.Layout;
        Assert.IsTrue(ide.Dock.CanUndo);
        ide.App.Run(() => Assert.IsFalse(ide.Dock.LoadLayouts(json)));
        Assert.AreSame(before, ide.Dock.Layout);
        Assert.IsTrue(ide.Dock.CanUndo);
    }

    /// <summary>The file has only another layout, and the one that is shown stays as it is.</summary>
    [TestMethod]
    public void AFileWithAnotherLayout_KeepsTheOneThatIsShown()
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide);
        ide.Dock.AddLayout("run", DockStage.Ide);
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("new.cs", DockPlace.Documents));
        var before = ide.Dock.Layout;
        var run = DockStage.Ide.Move("files", DockPlace.Edge(DockSide.Right)).ToJson();
        ide.App.Run(() => Assert.IsTrue(ide.Dock.LoadLayouts($"{{\"layouts\":{{\"run\":{run}}}}}")));
        Assert.AreSame(before, ide.Dock.Layout);
        ide.App.Run(() => ide.Dock.ShowLayout("run"));
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("files"));
        Assert.IsNotNull(ide.Dock.Layout.GroupOf("new.cs"));
    }

    [TestMethod]
    public void ALayoutThatFollowsAFunction_TakesNoFile()
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide);
        ide.Dock.AddLayout("run", DockStage.Ide);
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Bind.Layout.BindTo(new Computed<DockLayout>(static () => DockStage.Ide)));
        var saved = ide.Dock.SaveLayouts();
        var other = saved.Replace("problems", "warnings", StringComparison.Ordinal);
        ide.App.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => ide.Dock.LoadLayouts(other)));
        ide.App.Run(() => ide.Dock.Bind.Layout.Unbind());
        Assert.DoesNotContain("warnings", ide.Dock.SaveLayouts());
    }

    [TestMethod]
    public void NumbersThatAreTooLarge_AreMadeRight()
    {
        var split = new DockSplit(isVertical: false, [new DockGroup("files"), new DockGroup("outline"), new DockGroup()], [1e308, 1e308, 1e308]);
        var layout = new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Left, split, 200).WithTools(DockSide.Right, new DockGroup("tasks"), 1e300)
            .WithWindow(new DockWindow(new DockGroup("b.cs"), new SizeF64(500, 1e300)) { Place = new PointF64(1e300, -1e300) });
        Assert.IsTrue(double.IsFinite(layout[DockSide.Left]!.Length) && layout[DockSide.Left]!.Length is > 100 and <= 200);
        Assert.AreEqual(1, ((DockSplit)layout[DockSide.Left]!.Content).Shares.Sum(), 1e-9);
        using var ide = new DockStage(layout, new TestOptions { Features = PlatformFeatures.None });
        Assert.IsTrue(ide.Tab("b.cs").Page.IsEffectivelyVisible);
        var place = ide.Place("b.cs");
        Assert.IsTrue(place.Left >= 0 && place.Top >= 0 && place.Right <= 1000 && place.Bottom <= 600, $"{place}");
    }

    [TestMethod]
    public void AMoveBeforeOrToItself_ChangesNoOrder()
    {
        var layout = new DockLayout(new DockGroup("a.cs", "b.cs", "c.cs"));
        foreach (var place in (DockPlace[])[DockPlace.Before("a.cs"), DockPlace.With("a.cs")])
        {
            CollectionAssert.AreEqual(new DockKey[] { "a.cs", "b.cs", "c.cs" }, layout.Move("a.cs", place).Items.Select(static item => item.Key).ToArray());
        }
    }

    /// <summary>A pane is in one place, and the last word counts, whichever side it is.</summary>
    [TestMethod]
    [DataRow(DockSide.Left, DockSide.Right)]
    [DataRow(DockSide.Right, DockSide.Left)]
    public void AToolThatIsGivenToAnotherSide_GoesThere(DockSide from, DockSide to)
    {
        var layout = new DockLayout(new DockGroup("a.cs", "tasks")).WithTools(from, new DockGroup("files", "outline"), 200).WithTools(to, new DockGroup("files", "tasks"), 300);
        Assert.AreEqual((to, to, from), (layout.SideOf("files")!.Value, layout.SideOf("tasks")!.Value, layout.SideOf("outline")!.Value));
        Assert.AreEqual(4, layout.Items.Count());
    }
}
