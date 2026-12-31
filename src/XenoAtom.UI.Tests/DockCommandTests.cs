// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a person does with panes besides dragging them: menus, closing, pins, undo, and the rules of the app.</summary>
[TestClass]
public sealed class DockCommandTests
{
    private static readonly UIStrings s_words = UIStrings.English;

    [TestMethod]
    public void ClosingAll_AsksOnce_AndPinnedOnesStay()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup(new DockItem("a.cs") { IsPinned = true }, "b.cs", "c.cs", "d.cs")));
        var asked = new List<string>();
        ide.Dock.Closing += e =>
        {
            asked.Add(string.Join(", ", e.Panes.Select(pane => pane.Title)));
            return ValueTask.CompletedTask;
        };
        ide.OpenMenu("b.cs");
        ide.App.Find(Role.MenuItem, s_words.CloseAllTabs).Click();
        CollectionAssert.AreEqual(new[] { "b.cs, c.cs, d.cs" }, asked);
        Assert.AreEqual("a.cs", ide.Documents);

        Assert.IsTrue(ide.Dock.Undo());
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, c.cs, d.cs", ide.Documents);
        Assert.IsFalse(ide.Dock.CanUndo);
    }

    [TestMethod]
    public void ANo_KeepsAllOpen()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs")));
        ide.Dock.Closing += static async e =>
        {
            await Task.Yield();
            e.IsCanceled = true;
        };
        Task<bool>? closing = null;
        ide.App.Run(() => closing = ide.Dock.CloseAsync(ide.Dock.Panes));
        ide.App.WaitUntil(() => closing!.IsCompleted);
        Assert.IsFalse(closing!.Result);
        Assert.AreEqual("a.cs, b.cs", ide.Documents);
    }

    [TestMethod]
    public void Undo_TakesBackMovesOneByOne_AndKeepsWhatWasOpenedSince()
    {
        using var ide = new DockStage(DockStage.Ide);
        var before = ide.Dock.Layout;
        ide.Drag("problems", new PointF64(995, 300));
        ide.Drag("b.cs", new PointF64(700, 560 - 150));
        ide.Dock.Show("c.cs", DockPlace.Documents);
        ide.App.Turn();
        ide.Dock.Undo();
        ide.App.Turn();
        Assert.AreEqual("a.cs, b.cs, c.cs", ide.Documents);
        ide.Dock.Undo();
        ide.App.Turn();
        Assert.IsNull(ide.Dock.Layout[DockSide.Right]);
        CollectionAssert.AreEqual(before.Items.Select(item => item.Key).ToArray(), ide.Dock.Layout.Items.Where(item => item.Key != "c.cs").Select(item => item.Key).ToArray());
        Assert.IsNotNull(ide.Dock.Layout.GroupOf("c.cs"));
    }

    [TestMethod]
    public void APinnedTab_StandsFirst_AndItsPinTakesThePlaceOfTheCross()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs", "b.cs", "c.cs")));
        ide.OpenMenu("c.cs");
        ide.App.Find(Role.MenuItem, s_words.PinTab).Click();
        Assert.AreEqual("c.cs, a.cs, b.cs", ide.Documents);
        Assert.IsTrue(ide.Tab("c.cs").IsPinned);
        ide.App.Find(Role.Button, s_words.UnpinTab).Click();
        Assert.IsFalse(ide.Tab("c.cs").IsPinned);
        Assert.IsNotNull(ide.Dock.Layout.GroupOf("c.cs"), "The pin does not close it.");
    }

    [TestMethod]
    public void APreview_IsReplaced_UntilSomebodyWantsIt()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs")));
        Preview("b.cs");
        Preview("c.cs");
        Assert.AreEqual("a.cs, c.cs", ide.Documents);
        ide.App.MovePointer(ide.Tab("c.cs").GetPositionInWindow() + new SizeF64(20, 12));
        for (var i = 0; i < 2; i++)
        {
            ide.App.PointerDown();
            ide.App.PointerUp();
        }

        Preview("d.cs");
        Assert.AreEqual("a.cs, c.cs, d.cs", ide.Documents);
        ide.Dock.Find("d.cs")!.IsChanged = true;
        ide.App.Turn();
        Preview("e.cs");
        Assert.AreEqual("a.cs, c.cs, d.cs, e.cs", ide.Documents);

        // Its tab has not heard of the change yet. The keyboard stays in the tool.
        ide.Dock.Show("outline", DockPlace.Tools(DockSide.Right));
        ide.App.Turn();
        ide.Dock.Find("e.cs")!.IsChanged = true;
        ide.Dock.Show(new DockItem("f.cs") { IsPreview = true }, DockPlace.Documents, takesFocus: false);
        ide.App.Turn();
        Assert.AreEqual("a.cs, c.cs, d.cs, e.cs, f.cs", ide.Documents);
        Assert.IsTrue(ide.Content("outline").IsFocused);

        void Preview(string name)
        {
            ide.Dock.Show(new DockItem(name) { IsPreview = true }, DockPlace.Documents);
            ide.App.Turn();
        }
    }

    [TestMethod]
    public void APlaceThatTheAppRefuses_IsNotShown()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.Accepts = static (pane, next) => next.SideOf(pane.Key) is null or DockSide.Left or DockSide.Bottom;
        ide.Drag("problems", new PointF64(995, 300));
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf("problems"));
        ide.OpenMenu("problems");
        ide.App.Find(Role.MenuItem, s_words.MovePane).Click();
        Assert.IsEmpty(ide.App.FindAll(Role.MenuItem, s_words.GetWindowSide(DockSide.Right)));
        ide.App.Find(Role.MenuItem, s_words.GetWindowSide(DockSide.Left)).Click();
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("problems"));
        Assert.IsTrue(ide.Content("problems").IsFocused);
    }

    [TestMethod]
    public void ALockedLayout_LiftsNothing_AndTabsStillClose()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.IsLocked = true;
        ide.App.Turn();
        var place = ide.Tab("b.cs").GetPositionInWindow() + new SizeF64(20, 12);
        ide.App.MovePointer(place);
        ide.App.PointerDown();
        ide.App.MovePointer(place + new SizeF64(10, 200));
        Assert.IsFalse(ide.Tab("b.cs").IsLifted);
        ide.App.PointerUp();
        ide.PressPrimary(Key.W);
        Assert.AreEqual("a.cs", ide.Documents);
    }

    [TestMethod]
    public void TheFreePartOfARow_TakesTheWholeGroup_AndTwoClicksMakeItLarge()
    {
        using var ide = new DockStage(DockStage.Ide);
        var free = new PointF64(ide.Place("output").Left + 400, ide.Tab("output").GetPositionInWindow().Y + 12);
        ide.App.MovePointer(free);
        ide.App.PointerDown();
        ide.App.MovePointer(new PointF64(600, 300));
        ide.App.MovePointer(new PointF64(995, 300));
        ide.App.PointerUp();
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("output"));
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("problems"));
        Assert.IsNull(ide.Dock.Layout[DockSide.Bottom]);

        ide.App.MovePointer(new PointF64(600, 12));
        for (var i = 0; i < 2; i++)
        {
            ide.App.PointerDown();
            ide.App.PointerUp();
        }

        Assert.AreEqual((DockKey?)"a.cs", ide.Dock.Layout.Maximized);
        Assert.AreEqual(DockStage.Size.Width, ide.Place("a.cs").Width);
    }

    [TestMethod]
    public void TheApp_HearsWhatWasOpenedClosedAndMoved()
    {
        using var ide = new DockStage(DockStage.Ide);
        var told = new List<string>();
        ide.Dock.Changed += change => told.Add($"{change.Kind} {change.Pane.Title}");
        ide.Dock.Show("c.cs", DockPlace.Documents);
        ide.App.Turn();
        ide.Drag("problems", new PointF64(995, 300));
        ide.App.Find(Role.Tab, "c.cs").Focus();
        ide.PressPrimary(Key.W);
        ide.App.Turn();
        Assert.AreEqual("Opened c.cs, Moved problems, Closed c.cs", string.Join(", ", told));
    }

    [TestMethod]
    public void OneDocumentTwice_HasTwoViews()
    {
        using var ide = new DockStage(new DockLayout(new DockGroup("a.cs")), static key => key.Name == "a.cs" ? new DockPane("a.cs", static () => new TextBlock("a")) { IsDocument = true, HasSeveralViews = true } : null);
        ide.App.MovePointer(ide.Tab("a.cs").GetPositionInWindow() + new SizeF64(20, 12));
        ide.App.PointerDown(PointerButton.Right);
        ide.App.PointerUp(PointerButton.Right);
        ide.App.Find(Role.MenuItem, s_words.SecondView).Click();
        Assert.AreEqual("a.cs | a.cs (2)", ide.Documents);
    }

    [TestMethod]
    public void WithoutDocuments_TheMiddleHasWhatTheAppWants()
    {
        using var ide = new DockStage(DockStage.Ide);
        var hint = new TextBlock("Open a file");
        ide.Dock.EmptyContent = hint;
        ide.App.Turn();
        Assert.IsNull(hint.Window);
        ide.Dock.Layout = ide.Dock.Layout.Remove("a.cs").Remove("b.cs");
        ide.App.Turn();
        Assert.IsNotNull(hint.Window);
        Assert.IsGreaterThan(200, hint.GetPositionInWindow().X);
    }

    [TestMethod]
    public void TheHead_HasWhatTheOpenPaneBrings()
    {
        var tools = new Button("Find");
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.Show("problems");
        ide.App.Turn();
        ide.Dock.Find("problems")!.Tools = tools;
        ide.App.Turn();
        Assert.IsNotNull(tools.Window);
        Assert.IsGreaterThan(ide.Tab("problems").GetPositionInWindow().X, tools.GetPositionInWindow().X);
        ide.Drag("problems", new PointF64(995, 300));
        Assert.IsNotNull(tools.Window, "They go with their pane.");
        ide.Drag("problems", ide.Tab("output").GetPositionInWindow() + new SizeF64(30, 10));
        Assert.AreEqual(DockSide.Bottom, ide.Dock.Layout.SideOf("problems"));
        Assert.IsNotNull(tools.Window);
        ide.Dock.Show("output");
        ide.App.Turn();
        Assert.IsNull(tools.Window);
    }
}
