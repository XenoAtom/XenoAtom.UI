// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.CompilerServices;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A pane that somebody shows is seen, whatever has hidden it, and one that cannot be closed stays.</summary>
[TestClass]
public sealed class DockShownTests
{
    /// <summary>The window that closes gives the keyboard back to the control before, and that is no step of the user.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APaneThatLeavesItsWindow_IsOpenInItsGroup(bool hasSeveralWindows)
    {
        using var ide = new DockStage(DockStage.Ide, new TestOptions { Features = hasSeveralWindows ? new TestOptions().Features : PlatformFeatures.None });
        ide.Click(ide.Content("files"));
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("outline", hasSeveralWindows ? DockPlace.Window(new SizeF64(300, 200)) : DockPlace.Floating(RectF64.FromSize(300, 60, 300, 200))));
        ide.App.Run(() => ide.Dock.Show("outline"));
        ide.App.Turn();
        Assert.IsTrue(ide.Content("outline").IsFocused);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("outline", DockPlace.With("files")));
        ide.App.Turn();
        AssertSeen(ide, "outline");
        Assert.AreEqual((DockKey?)"outline", ide.Dock.Layout.GroupOf("files")!.Selected);
        Assert.IsTrue(ide.Content("outline").IsFocused);
    }

    // ---- A group that covers all others

    [TestMethod]
    public void Show_BringsBackTheOthers_WhenAGroupCoversThem()
    {
        using var ide = new DockStage(DockStage.Ide.Maximize("a.cs"));
        ide.App.Run(() => ide.Dock.Show("outline"));
        ide.App.Turn();
        AssertSeen(ide, "outline");
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Maximize("outline"));
        ide.App.Run(() => ide.Dock.Show("new.cs", DockPlace.Documents));
        ide.App.Turn();
        AssertSeen(ide, "new.cs");

        // A tab of the same group is seen without it.
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Maximize("a.cs"));
        ide.App.Run(() => ide.Dock.Show("b.cs"));
        Assert.IsNotNull(ide.Dock.Layout.Maximized);
    }

    [TestMethod]
    [DataRow("a.cs", "b.cs")]
    [DataRow("b.cs", "a.cs")]
    public void ATabThatIsDraggedOutOfALargeGroup_IsSeenBesideIt(string dragged, string other)
    {
        using var ide = new DockStage(DockStage.Ide.Maximize("a.cs"));
        ide.Drag(dragged, new PointF64(960, 300));
        ide.App.Turn();
        AssertSeen(ide, dragged);
        Assert.IsTrue(ide.Tab(other).Page.IsEffectivelyVisible);
        Assert.AreEqual($"{other} | {dragged}", ide.Documents);
    }

    [TestMethod]
    public void AMoveInTheRowOfALargeGroup_KeepsItLarge()
    {
        var layout = DockStage.Ide.Maximize("a.cs");
        Assert.AreEqual((DockKey?)"a.cs", layout.Move("a.cs", DockPlace.With("b.cs")).Maximized);
        Assert.AreEqual((DockKey?)"a.cs", layout.Move("b.cs", DockPlace.Before("a.cs")).Maximized);
        Assert.AreEqual((DockKey?)"a.cs", layout.Move("files", DockPlace.With("b.cs")).Maximized);
        Assert.AreEqual((DockKey?)"a.cs", layout.Move("b.cs", DockPlace.Window(new SizeF64(400, 300))).Maximized);
        Assert.IsNull(layout.MoveGroup("a.cs", DockPlace.Edge(DockSide.Right)).Maximized);
        Assert.IsNull(layout.Fold("files", true).Fold("files", false).Maximized);
    }

    /// <summary>The pin of a folded tool that is above a large group.</summary>
    [TestMethod]
    public void APinnedTool_IsSeen_AlsoBesideALargeGroup()
    {
        using var ide = new DockStage(DockStage.Ide.Fold(DockSide.Left, true).Maximize("a.cs"));
        ide.App.Find(Role.ToggleButton, "files").Click();
        ide.App.Turn();
        ide.App.Find(Role.Button, UIStrings.English.PinPane).Click();
        ide.App.Turn();
        AssertSeen(ide, "files");
    }

    [TestMethod]
    public void AnIconOfAToolBelowALargeGroup_ShowsIt()
    {
        using var ide = new DockStage(DockStage.Ide.Maximize("a.cs"));
        ide.App.Run(() => ide.Dock.Strips = DockStripMode.Always);
        ide.App.Turn();
        var icon = ide.App.Find(Role.ToggleButton, "files");
        Assert.AreEqual(SemanticToggle.Off, icon.Node.Toggle);
        icon.Click();
        ide.App.Turn();
        AssertSeen(ide, "files");
    }

    // ---- Folded sides

    [TestMethod]
    public void ANewTool_IsSeen_InASideThatIsFolded()
    {
        using var ide = new DockStage(DockStage.Ide.Fold(DockSide.Left, true));
        ide.App.Run(() => ide.Dock.Show("tasks", DockPlace.Tools(DockSide.Left)));
        ide.App.Turn();
        AssertSeen(ide, "tasks");
    }

    /// <summary>A folded tool uses the whole side, although another one has a half of it.</summary>
    [TestMethod]
    public void TheEdgeOfAFoldedTool_FollowsTheHand()
    {
        var layout = new DockLayout(new DockGroup("a.cs")).WithTools(DockSide.Left, DockSplit.Row("files", "outline"), 400).Fold("files", true);
        using var ide = new DockStage(layout);
        ide.App.Find(Role.ToggleButton, "files").Click();
        ide.App.Turn();
        var before = ide.Place("files");
        Assert.AreEqual(400, before.Width, 12);
        ide.App.MovePointer(new PointF64(before.Right, 300));
        ide.App.PointerDown();
        ide.App.MovePointer(new PointF64(before.Right + 50, 300));
        ide.App.PointerUp();
        ide.App.Turn();
        Assert.AreEqual(450, ide.Dock.Layout[DockSide.Left]!.Length, 2);
        Assert.AreEqual(before.Width + 50, ide.Place("files").Width, 2);
    }

    [TestMethod]
    public void Escape_BringsAFoldedToolBack_ThatWasAboveTheOthers()
    {
        using var ide = new DockStage(DockStage.Ide.Fold(DockSide.Left, true));
        ide.App.Find(Role.ToggleButton, "files").Click();
        ide.App.Turn();
        AssertSeen(ide, "files");
        ide.Lift("files");
        ide.App.MovePointer(new PointF64(600, 300));
        ide.App.PressKey(Key.Escape);
        ide.App.PointerUp();
        ide.App.Turn();
        AssertSeen(ide, "files");
        Assert.IsTrue(ide.Dock.Layout.GroupOf("files")!.IsFolded);
    }

    [TestMethod]
    public void AToolThatWasClosedAboveTheOthers_FoldsWithOneKey()
    {
        using var ide = new DockStage(DockStage.Ide.Fold(DockSide.Left, true));
        ide.App.Find(Role.ToggleButton, "files").Click();
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Close("files"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("files"));
        ide.App.Turn();
        AssertSeen(ide, "files");
        ide.App.PressKey(Key.Escape, KeyModifiers.Shift);
        ide.App.Turn();
        Assert.IsTrue(ide.Dock.Layout.GroupOf("files")!.IsFolded);
    }

    [TestMethod]
    [DataRow(60)]
    [DataRow(30)]
    public void AVeryNarrowView_HasNothingOutsideOfItself(int width)
    {
        using var ide = new DockStage(DockStage.Ide.WithTools(DockSide.Right, new DockGroup("tasks"), 200));
        ide.App.Run(() => ide.Dock.Strips = DockStripMode.Always);
        ide.App.Run(() => (ide.Dock.Width, ide.Dock.HorizontalAlignment) = (width, HorizontalAlignment.Start));
        ide.App.Turn();
        var strips = ide.Dock.Children.ToArray().OfType<DockStrip>().Select(strip => new RectF64(new PointF64(strip.GetPositionInWindow().X - ide.Dock.GetPositionInWindow().X, 0), strip.Size)).ToArray();
        Assert.HasCount(2, strips);
        Assert.IsGreaterThanOrEqualTo(0, strips.Min(static strip => strip.Left));
        Assert.IsLessThanOrEqualTo(width, strips.Max(static strip => strip.Right));
        Assert.IsLessThanOrEqualTo(strips.Max(static strip => strip.Left), strips.Min(static strip => strip.Right));
        var area = ide.Dock.Children.ToArray().OfType<DockGround>().Single().Area;
        Assert.IsTrue(area.Left >= 0 && area.Right <= width && area.Width >= 0, $"{area}");
    }

    // ---- Windows

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Show_BringsBackAWindow_ThatIsMinimized(bool hasSeveralWindows)
    {
        using var ide = new DockStage(DockStage.Ide.Move("b.cs", hasSeveralWindows ? DockPlace.Window(new SizeF64(400, 300)) : DockPlace.Floating(RectF64.FromSize(300, 100, 400, 300))), new TestOptions { Features = hasSeveralWindows ? new TestOptions().Features : PlatformFeatures.None });
        ide.App.FindWindow("Test").Activate();
        var window = ide.Tab("b.cs").Window!;
        ide.App.Run(() => window.State = WindowState.Hidden);
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("b.cs"));
        ide.App.Turn();
        Assert.AreEqual(WindowState.None, window.State & WindowState.Hidden);
        Assert.IsTrue(window.IsActive);
        Assert.IsTrue(ide.Content("b.cs").IsFocused);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AWindow_StaysOpen_WithAPaneThatCannotBeClosed(bool hasSeveralWindows)
    {
        var layout = DockStage.Ide.Move("outline", hasSeveralWindows ? DockPlace.Window(new SizeF64(400, 300)) : DockPlace.Floating(RectF64.FromSize(300, 100, 400, 300))).Move("files", DockPlace.With("outline"));
        using var ide = new DockStage(layout, new TestOptions { Features = hasSeveralWindows ? new TestOptions().Features : PlatformFeatures.None });
        ide.Dock.Find("outline")!.CanClose = false;
        var window = ide.Tab("files").Window!;
        ide.App.Run(window.RequestClose);
        ide.App.Turn();
        Assert.IsTrue(ide.Dock.Layout.Find("files")!.Value.IsClosed);
        Assert.IsTrue(window.IsOpen);
        Assert.AreSame(window, ide.Tab("outline").Window);
        ide.Dock.Find("outline")!.CanClose = true;
        ide.App.Run(window.RequestClose);
        ide.App.Turn();
        Assert.IsFalse(window.IsOpen);
    }

    [TestMethod]
    public void TheKeyboard_ComesBackToTheMainWindow_WithTheLastPaneOfAnotherOne()
    {
        using var ide = new DockStage(DockStage.Ide.Activate("a.cs").Move("b.cs", DockPlace.Window(new SizeF64(400, 300))));
        var window = ide.Tab("b.cs").Window!;
        ide.App.FindWindow(window.Title).Activate();
        ide.Content("b.cs").Focus();
        ide.App.Turn();
        ide.App.Run(window.RequestClose);
        ide.App.Turn();
        Assert.IsFalse(window.IsOpen);
        Assert.AreEqual("a.cs", ide.Dock.ActivePane!.Title);
        Assert.IsNotNull(ide.App.Window.FocusedVisual);
    }

    // ---- Several layouts

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AToolInTheMiddleOrInAWindow_KeepsItsContent_InAnotherLayout(bool isInWindow)
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide.Move("outline", isInWindow ? DockPlace.Window(new SizeF64(400, 300)) : DockPlace.With("a.cs")));
        ide.Dock.AddLayout("run", new DockLayout(new DockGroup()).WithTools(DockSide.Left, new DockGroup("files"), 200));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("outline"));
        ide.App.Turn();
        var content = ide.Content("outline");
        ide.App.Run(() => ide.Dock.ShowLayout("run"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.ShowLayout("edit"));
        ide.App.Run(() => ide.Dock.Show("outline"));
        ide.App.Turn();
        Assert.AreSame(content, ide.Content("outline"));
        Assert.AreEqual(1, ide.Made.Count(static name => name == "outline"));
        AssertSeen(ide, "outline");
    }

    [TestMethod]
    public void AWindowWithADocumentAndATool_KeepsBoth_InAnotherLayoutAndBack()
    {
        using var ide = new DockStage(DockLayout.Empty);
        ide.Dock.AddLayout("edit", DockStage.Ide.Move("b.cs", DockPlace.Window(new SizeF64(400, 300))).Move("outline", DockPlace.With("b.cs")));
        ide.Dock.AddLayout("run", new DockLayout(new DockGroup()).WithTools(DockSide.Left, new DockGroup("files"), 200));
        ide.App.Turn();
        foreach (var name in (string[])["run", "edit"])
        {
            ide.App.Run(() => ide.Dock.ShowLayout(name));
            ide.App.Turn();
            CollectionAssert.AllItemsAreUnique(ide.Dock.Layout.Groups.Select(static group => group.Id).ToArray());
        }

        AssertSeen(ide, "b.cs", hasFocus: false);
        AssertSeen(ide, "outline", hasFocus: false);
    }

    // ---- Memory

    [TestMethod]
    public void TheListOfPanes_KeepsNoneThatIsClosedLater()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.App.Run(() => ide.Dock.Show("gone.cs", DockPlace.Documents));
        ide.App.Turn();
        ide.HoldControl(true);
        ide.PressPrimary(Key.Tab);
        ide.App.PressKey(Key.Escape, KeyModifiers.Control);
        ide.HoldControl(false);
        ide.App.ExpectCollected(Close(ide));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Close(DockStage ide)
    {
        var pane = new WeakReference(ide.Dock.Find("gone.cs"));
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Remove("gone.cs"));
        ide.App.Turn();
        ide.Forget("gone.cs");
        return pane;
    }

    private static void AssertSeen(DockStage ide, string name, bool hasFocus = true)
    {
        var page = ide.Tab(name).Page;
        Assert.IsTrue(page is { IsEffectivelyVisible: true, Size.Width: > 0 } && page.Window is not null, $"{name} is not seen.\n{ide.Dock.Layout}");
        if (hasFocus)
        {
            Assert.AreEqual(name, ide.Dock.ActivePane!.Title);
            Assert.IsNotNull(page.SystemWindow!.FocusedVisual, $"{name} has no focus.");
        }
    }
}
