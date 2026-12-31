// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The app goes on while the user holds a pane, and the drop changes nothing but the place of this pane.</summary>
[TestClass]
public sealed class DockDragChangesTests
{
    private static readonly PointF64 s_right = new(995, 300);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WhatTheAppOpensAndRemoves_StaysSo(bool withKeys)
    {
        using var ide = new DockStage(DockStage.Ide);
        Hold(ide, withKeys);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Remove("b.cs").Show("new.cs", DockPlace.Documents));
        Drop(ide, withKeys);
        Assert.AreEqual("a.cs, new.cs", ide.Documents);
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"));
    }

    /// <summary>The user sees at once what the app has changed, also with a hand that rests.</summary>
    [TestMethod]
    public void WhatTheAppOpens_IsSeenDuringTheDrag()
    {
        using var ide = new DockStage(DockStage.Ide);
        Hold(ide, withKeys: false);
        ide.App.Run(() => ide.Dock.Show("new.cs", DockPlace.Documents, takesFocus: false));
        ide.App.Turn();
        Assert.IsTrue(ide.Tab("new.cs").IsEffectivelyVisible);
        Assert.AreEqual(DockSide.Right, ide.Dock.Shown.SideOf("outline"));
        Drop(ide, withKeys: false);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APaneThatTheAppCloses_StaysClosed(bool withKeys)
    {
        using var ide = new DockStage(DockStage.Ide);
        Hold(ide, withKeys);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Close("outline"));
        Drop(ide, withKeys);
        Assert.IsTrue(ide.Dock.Layout.Find("outline")!.Value.IsClosed);
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("outline"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APaneThatIsGone_KeepsItsPlace(bool withKeys)
    {
        using var ide = new DockStage(DockStage.Ide);
        var before = ide.Dock.Layout.ToString();
        Hold(ide, withKeys);
        ide.Missing.Add("outline");
        ide.App.Run(() => ide.Dock.Refresh("outline"));
        Drop(ide, withKeys);
        Assert.AreEqual(before, ide.Dock.Layout.ToString());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALockedLayout_StaysAsItIs(bool withKeys)
    {
        using var ide = new DockStage(DockStage.Ide);
        var before = ide.Dock.Layout.ToString();
        Hold(ide, withKeys);
        ide.App.Run(() => ide.Dock.IsLocked = true);
        Drop(ide, withKeys);
        Assert.AreEqual(before, ide.Dock.Layout.ToString());
    }

    [TestMethod]
    public void AnotherLayout_KeepsItsTools()
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide);
        ide.Dock.AddLayout("run", new DockLayout(new DockGroup()).WithTools(DockSide.Left, DockSplit.Column("output", "outline"), 300));
        ide.App.Turn();
        Hold(ide, withKeys: false);
        ide.App.Run(() => ide.Dock.ShowLayout("run"));
        Drop(ide, withKeys: false);
        Assert.AreEqual((DockSide.Left, DockSide.Right, true), (ide.Dock.Layout.SideOf("output")!.Value, ide.Dock.Layout.SideOf("outline")!.Value, ide.Dock.Layout.GroupOf("files") is null));
    }

    [TestMethod]
    public void AnUndo_StaysDone()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Drag("problems", s_right);
        Hold(ide, withKeys: false);
        ide.App.Run(() => ide.Dock.Undo());
        Drop(ide, withKeys: false);
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf("problems"));
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"));
    }

    /// <summary>The place was named after a tab that is not there any more.</summary>
    [TestMethod]
    public void APlaceBesideAPaneThatIsGone_IsNoPlace()
    {
        using var ide = new DockStage(DockStage.Ide.WithTools(DockSide.Right, new DockGroup("alone"), 200));
        ide.Lift("outline");
        ide.App.MovePointer(new PointF64(ide.Place("alone").Center.X, ide.Place("alone").Center.Y));
        Assert.AreEqual(DockSide.Right, ide.Dock.Shown.SideOf("outline"));
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Remove("alone"));
        ide.App.Turn();
        Assert.AreNotEqual((DockKey)"alone", ide.Dock.Drag!.Place?.Key ?? default);
        ide.App.PointerUp();
        ide.App.Turn();
        Assert.IsTrue(ide.Tab("outline").IsEffectivelyVisible);
        Assert.AreEqual(ide.Dock.Shown, ide.Dock.Layout);
    }

    // ---- The rules of the app

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMoveInsideOfARow_KeepsTheRules(bool withKeys)
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs", "c.cs")));
        ide.Dock.Find("a.cs")!.CanMove = false;
        ide.Dock.Accepts = static (_, _) => false;
        foreach (var name in (string[])["a.cs", "b.cs"])
        {
            if (withKeys)
            {
                ide.Tab(name).Focus();
                ide.App.PressKey(Key.Right, KeyModifiers.Alt);
            }
            else
            {
                var place = ide.Tab(name).GetPositionInWindow() + new SizeF64(20, 12);
                ide.App.MovePointer(place);
                ide.App.PointerDown();
                ide.App.MovePointer(place + new SizeF64(20, 0));
                ide.App.MovePointer(place + new SizeF64(150, 0));
                Assert.AreEqual(name != "a.cs", ide.Tab(name).IsDragged);
                ide.App.PointerUp();
            }

            ide.App.Turn();
            Assert.AreEqual("a.cs, b.cs, c.cs", ide.Documents);
            CollectionAssert.AreEqual(new[] { "a.cs", "b.cs", "c.cs" }, ide.Tab("a.cs").View!.Tabs.Select(static tab => tab.Text).ToArray());
        }
    }

    /// <summary>The rule gets the place of a window that floats, as it will be.</summary>
    [TestMethod]
    public void ARuleForTheMiddle_SeesWhereAWindowFloats()
    {
        using var ide = new DockStage(DockStage.Ide, new TestOptions { Features = PlatformFeatures.None });
        var places = new List<PointF64?>();
        ide.Dock.Accepts = (pane, next) =>
        {
            var place = next.WindowOf(pane.Key)?.Place;
            places.Add(place);
            return place is null;
        };
        ide.Drag("outline", new PointF64(600, 250));
        Assert.IsEmpty(ide.Dock.Layout.Windows);
        Assert.IsTrue(places.Exists(static place => place is not null));
    }

    // ---- The place

    /// <summary>The first move can go directly to the last pixel.</summary>
    [TestMethod]
    [DataRow(999, 300, DockSide.Right)]
    [DataRow(500, 599, DockSide.Bottom)]
    public void TheOutermostEdge_IsAPlace(int x, int y, DockSide side)
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Left, new DockGroup("files"), 200));
        ide.Lift("files");
        ide.App.MovePointer(new PointF64(100, 300));
        ide.App.MovePointer(new PointF64(x, y));
        ide.App.PointerUp();
        Assert.AreEqual(side, ide.Dock.Layout.SideOf("files"));
    }

    /// <summary>A title can follow the width of its group, which the drag changes.</summary>
    [TestMethod]
    public void ATitleThatFollowsTheRoom_DoesNotMoveThePlace()
    {
        DockPane[] panes = null!;
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs")).WithTools(DockSide.Left, new DockGroup("files"), 200), key => panes?.FirstOrDefault(pane => pane.Title == key.Name));
        var view = ide.Tab("a.cs").View!;
        ide.Dock.Find("a.cs")!.Bind.Title.BindTo(new Computed<string>(() => view.Size.Width > 600 ? "a very long name of a file.cs" : "a.cs"));
        ide.App.Turn();
        ide.Lift("files");
        var ground = (DockGround)view.Parent!;
        var drag = ide.Dock.Drag!;
        var point = new PointF64(ide.Tab("b.cs").GetPositionInWindow().X - 20, 12);
        ide.App.MovePointer(new PointF64(500, 300));
        var before = ground.Hit(drag, point);
        ide.App.MovePointer(new PointF64(960, 300));
        Assert.IsLessThan(600, view.Size.Width);
        Assert.AreEqual(before, ground.Hit(drag, point));
        ide.App.PointerUp();
    }

    /// <summary>The open tab of a row stays open while another pane is over it, although it was not the last one with the keyboard.</summary>
    [TestMethod]
    public void TheOpenTab_StaysOpen_WhileAPaneIsOverItsRow()
    {
        var layout = new DockLayout(new DockGroup("doc 1", "doc 2", "doc 3", "doc 4", "doc 5")).WithTools(DockSide.Left, new DockGroup("files"), 200).Activate("doc 4").Activate("doc 1");
        using var ide = new DockStage(layout);
        ide.App.Run(() => ide.Dock.Layout = DockLayout.Parse(ide.Dock.Layout.ToJson().Replace("\"selected\": \"doc 1\"", "\"selected\": \"doc 4\"", StringComparison.Ordinal)));
        ide.App.Turn();
        Assert.AreEqual("doc 4", ide.Tab("doc 1").View!.SelectedTab!.Text);
        Assert.AreEqual("doc 1", ide.Dock.Layout.Recent.First(static key => key.Name.StartsWith("doc", StringComparison.Ordinal)).Name);
        ide.Lift("files");
        ide.App.MovePointer(new PointF64(500, 12));
        Assert.AreEqual("doc 4", ide.Tab("doc 1").View!.SelectedTab!.Text);
        ide.App.PointerUp();
    }

    [TestMethod]
    public void AWindowThatGetsNarrower_CountsItsRowsAgain()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs", "c.cs", "d.cs", "e.cs", "f.cs")).WithTools(DockSide.Left, new DockGroup("files"), 200));
        ide.Lift("files");
        ide.App.MovePointer(new PointF64(600, 12));
        ide.App.Resize(new SizeF64(420, 600));
        ide.App.Turn();
        var row = ide.Tab("a.cs").View!.Row;
        var sum = 0d;
        for (var i = 0; i < 6; i++)
        {
            sum += row.GetWidthWithoutGap(i);
        }

        Assert.IsLessThan(420, sum);
        Assert.IsGreaterThan(0, sum);
        ide.App.PointerUp();
    }

    private static void Hold(DockStage ide, bool withKeys)
    {
        if (!withKeys)
        {
            ide.Lift("outline");
            ide.App.MovePointer(s_right);
        }
        else
        {
            ide.OpenMenu("outline");
            ide.App.Find(Role.MenuItem, UIStrings.English.MovePane).Click();
            ide.App.Find(Role.MenuItem, UIStrings.English.MoveWithKeys).Click();
            for (var i = 0; i < 8 && ide.Dock.Shown.SideOf("outline") != DockSide.Right; i++)
            {
                ide.App.PressKey(Key.Right);
            }
        }

        Assert.AreEqual(DockSide.Right, ide.Dock.Shown.SideOf("outline"));
    }

    private static void Drop(DockStage ide, bool withKeys)
    {
        if (withKeys)
        {
            ide.App.PressKey(Key.Enter);
        }
        else
        {
            ide.App.PointerUp();
        }

        ide.App.Turn();
        Assert.IsNull(ide.Dock.Drag);
        Assert.IsTrue(ReferenceEquals(ide.Dock.Shown, ide.Dock.Layout));
    }
}
