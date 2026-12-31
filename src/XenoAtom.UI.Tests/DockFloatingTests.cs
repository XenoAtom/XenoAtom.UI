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

/// <summary>Panes that float inside of the main window, where the window system has only this one.</summary>
[TestClass]
public sealed class DockFloatingTests
{
    private static readonly TestOptions s_oneWindow = new() { Features = PlatformFeatures.None };

    // In the middle of the documents, where a pane floats.
    private static readonly PointF64 s_middle = new(620, 250);

    private static DockLayout WithFloating => DockStage.Ide.Move("b.cs", DockPlace.Floating(RectF64.FromSize(300, 120, 400, 300)));

    [TestMethod]
    public void InTheMiddle_ItFloatsWhereTheHandHasLetItGo()
    {
        using var ide = new DockStage(DockStage.Ide, s_oneWindow);
        ide.Lift("outline");
        ide.App.MovePointer(s_middle);
        Assert.IsNull(Floating(ide, "outline"), "Until the drop there is only its light.");
        ide.App.PointerUp();

        var tab = ide.Tab("outline");
        Assert.IsTrue(tab.Window!.IsInner);
        var corner = tab.GetPositionInWindow();
        Assert.AreEqual(s_middle.X, corner.X + 20, 1);
        Assert.AreEqual(s_middle.Y, corner.Y + 12, 1);
        Assert.IsTrue(ide.Content("outline").IsFocused);
        Assert.AreEqual(1, ide.Made.Count(static name => name == "outline"), "Its content was moved.");
        Assert.HasCount(1, ide.App.Platform.Windows);

        Assert.IsTrue(ide.Dock.Undo());
        ide.App.Turn();
        Assert.IsNull(Floating(ide, "outline"));
        Assert.AreEqual(DockSide.Left, ide.Dock.Layout.SideOf("outline"));
    }

    /// <summary>The window is whole in the area, also when the hand is near to its edge, and the light says so before.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheWindow_IsWhereItsLightWas(bool isRightToLeft)
    {
        using var ide = new DockStage(DockStage.Ide, s_oneWindow);
        ide.App.Run(() => ide.Dock.Window!.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        ide.App.Turn();

        // The cross is at the end of the text.
        var start = ide.Tab("outline").GetPositionInWindow() + new SizeF64(isRightToLeft ? 60 : 20, 12);
        ide.App.MovePointer(start);
        ide.App.PointerDown();
        ide.App.MovePointer(start + new SizeF64(8, 40));
        ide.App.MovePointer(new PointF64(isRightToLeft ? 330 : 670, 270));
        var light = default(RectF64);
        ide.App.Run(() => light = ide.Dock.FindFloatingPlace(ide.Dock.Drag!, new PointF64(isRightToLeft ? 330 : 670, 270))!.Value);
        ide.App.PointerUp();
        var window = Floating(ide, "outline")!;
        var place = new RectF64(window.GetPositionInWindow(), window.Size);
        Assert.AreEqual(light.Left, place.Left, 1);
        Assert.AreEqual(light.Top, place.Top, 1);
        Assert.AreEqual(light.Width, place.Width, 1);
        Assert.AreEqual(light.Height, place.Height, 1);
        Assert.AreEqual(isRightToLeft ? 330 - 60 : 670 - 20, ide.Tab("outline").GetPositionInWindow().X, 1, "The hand is where it has taken the tab.");
    }

    [TestMethod]
    public void OverARowOfTabs_ItJoins_AndAtASideItStandsBeside()
    {
        using var ide = new DockStage(DockStage.Ide, s_oneWindow);
        ide.Drag("outline", ide.Tab("b.cs").GetPositionInWindow() + new SizeF64(40, 12));
        StringAssert.Contains(ide.Documents, "outline");
        Assert.IsTrue(ide.Dock.Undo());
        ide.App.Turn();
        ide.Drag("outline", new PointF64(260, 250));
        Assert.AreEqual(2, DockLayout.GroupsOf(ide.Dock.Layout.Documents).Count());
        Assert.IsNull(Floating(ide, "outline"));
    }

    [TestMethod]
    public void AWindow_TakesOtherPanes_AndGivesItsLastOneBack()
    {
        using var ide = new DockStage(WithFloating, s_oneWindow);
        var window = Floating(ide, "b.cs")!;
        Assert.AreEqual("b.cs", window.Title);
        ide.Drag("outline", ide.Tab("b.cs").GetPositionInWindow() + new SizeF64(90, 12));
        Assert.AreSame(window, Floating(ide, "outline"));

        // At its edge a tool stands beside the others, and not at the side of the main window.
        var place = new RectF64(window.GetPositionInWindow(), window.Size);
        ide.Drag("files", new PointF64(place.Left + 6, place.Center.Y + 20));
        Assert.AreSame(window, Floating(ide, "files"));
        Assert.IsInstanceOfType<DockSplit>(ide.Dock.Layout.WindowOf("files")!.Content);

        foreach (var name in (string[])["files", "outline", "b.cs"])
        {
            ide.Drag(name, ide.Tab("a.cs").GetPositionInWindow() + new SizeF64(30, 12));
            Assert.IsNull(Floating(ide, name), name);
        }

        Assert.IsFalse(window.IsOpen, "It has gone with its last pane.");
        Assert.IsTrue(ide.Dock.Layout.Windows.IsEmpty);
    }

    /// <summary>A pane that is alone takes its window along, which keeps its size.</summary>
    [TestMethod]
    public void ALonePane_FloatsSomewhereElse()
    {
        using var ide = new DockStage(WithFloating, s_oneWindow);
        ide.Lift("b.cs");
        Assert.IsNull(Floating(ide, "b.cs"));
        Assert.HasCount(0, Windows(ide));
        ide.App.MovePointer(new PointF64(560, 230));
        ide.App.PointerUp();
        Assert.AreEqual(new SizeF64(400, 300), ide.Dock.Layout.WindowOf("b.cs")!.Size);
        Assert.HasCount(1, Windows(ide));

        ide.Lift("b.cs");
        var before = ide.Dock.Layout;
        ide.App.MovePointer(new PointF64(620, 260));
        ide.App.PressKey(Key.Escape);
        Assert.AreEqual(before, ide.Dock.Layout);
        Assert.IsNotNull(Floating(ide, "b.cs"));
        Assert.IsTrue(ide.Content("b.cs").IsFocused);
        ide.App.PointerUp();
    }

    [TestMethod]
    public void TheFreePartOfItsTitle_MovesTheWindow_AndTheLayoutKnows()
    {
        string json;
        PointF64 corner;
        using (var ide = new DockStage(WithFloating, s_oneWindow))
        {
            var window = Floating(ide, "b.cs")!;
            corner = window.GetPositionInWindow();
            var free = new PointF64(corner.X + (window.Size.Width / 2), corner.Y + 12);
            ide.App.MovePointer(free);
            ide.App.PointerDown();
            ide.App.MovePointer(free + new SizeF64(30, -40));
            ide.App.PointerUp();
            Assert.AreEqual(new PointF64(330, 80), ide.Dock.Layout.WindowOf("b.cs")!.Place);
            Assert.AreEqual(corner + new SizeF64(30, -40), window.GetPositionInWindow());
            json = ide.Dock.Layout.ToJson();
        }

        // It is there again after the next start.
        using var next = new DockStage(DockLayout.Parse(json), s_oneWindow);
        var again = Floating(next, "b.cs")!;
        Assert.AreEqual(corner + new SizeF64(30, -40), again.GetPositionInWindow());

        // And the app can give it another place.
        next.App.Run(() => next.Dock.Layout = WithFloating);
        Assert.AreEqual(corner, again.GetPositionInWindow());
    }

    [TestMethod]
    public void ItsWindow_ClosesWithItsPanes_WhenNobodySaysNo()
    {
        using var ide = new DockStage(WithFloating, s_oneWindow) { Refuses = true };
        var window = Floating(ide, "b.cs")!;
        ide.App.Run(window.RequestClose);
        Assert.IsTrue(window.IsOpen);
        ide.Refuses = false;
        ide.App.Run(window.RequestClose);
        Assert.IsFalse(window.IsOpen);
        Assert.IsNull(ide.Dock.Layout.Find("b.cs"));
    }

    [TestMethod]
    public void WhenTheMainWindowCloses_TheLayoutKeepsThem()
    {
        using var ide = new DockStage(WithFloating, s_oneWindow);
        ide.App.FindWindow("Test").RequestClose();
        Assert.HasCount(0, ide.App.Platform.Windows);
        Assert.AreEqual(WithFloating, ide.Dock.Layout);
    }

    [TestMethod]
    public void WhenTheViewGoes_TheWindowsGoWithIt()
    {
        using var ide = new DockStage(WithFloating, s_oneWindow);
        var (main, window) = (ide.Dock.Window!, Floating(ide, "b.cs")!);
        ide.App.Run(() => main.Content = null);
        Assert.IsNull(ide.Content("b.cs").SystemWindow);
        ide.App.Run(() => main.Content = ide.Dock);
        Assert.AreSame(window, Floating(ide, "b.cs"));
        Assert.IsNotNull(ide.Content("b.cs").SystemWindow);
    }

    [TestMethod]
    public void TheMenu_AndTheKeys_LetAPaneFloat()
    {
        using var ide = new DockStage(DockStage.Ide, s_oneWindow);
        ide.App.FindWindow("Test").Activate();
        ide.OpenMenu("b.cs");
        ide.App.Find(Role.MenuItem, "Move to").Hover();
        ide.App.Advance(TimeSpan.FromSeconds(1));
        ide.App.Find(Role.MenuItem, "Window of its own").Click();
        Assert.IsNotNull(Floating(ide, "b.cs"));
        Assert.IsTrue(ide.Content("b.cs").IsFocused);

        // Ctrl+Tab goes through all, and brings the window to the front.
        ide.App.Run(() => ide.Dock.Show("files"));
        Assert.IsTrue(ide.Content("files").IsFocused);
        ide.HoldControl(true);
        ide.PressPrimary(Key.Tab);
        ide.HoldControl(false);
        Assert.IsTrue(ide.Content("b.cs").IsFocused);
        Assert.IsTrue(Floating(ide, "b.cs")!.IsActive);
    }

    /// <summary>With several windows of the system the app can still let one float, and an app can want only those.</summary>
    [TestMethod]
    public void AnApp_ChoosesWhereItsWindowsAre()
    {
        using var ide = new DockStage(WithFloating);
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.IsNotNull(Floating(ide, "b.cs"));
        Assert.AreEqual(ThemeColor.Float, ide.Tab("b.cs").View!.PlateColor);

        // Its text and all else stay when it goes to the screen, and back.
        ide.App.Run(() => ide.Dock.Layout = DockStage.Ide.Move("b.cs", DockPlace.Window(new SizeF64(400, 300))));
        Assert.HasCount(2, ide.App.Platform.Windows);
        Assert.IsNull(Floating(ide, "b.cs"));
        Assert.AreEqual(ThemeColor.Plate, ide.Tab("b.cs").View!.PlateColor);
        ide.App.Run(() => ide.Dock.CanHaveWindows = false);
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.IsNotNull(Floating(ide, "b.cs"));
        Assert.AreEqual(ThemeColor.Float, ide.Tab("b.cs").View!.PlateColor);
        Assert.AreEqual(1, ide.Made.Count(static name => name == "b.cs"));
    }

    [TestMethod]
    public void AnApp_CanRefuseWindows()
    {
        using var ide = new DockStage(DockStage.Ide, s_oneWindow);
        ide.Dock.Accepts = static (pane, next) => next.WindowOf(pane.Key) is null;
        var before = ide.Dock.Layout;
        ide.Drag("outline", s_middle);
        Assert.AreEqual(before.SideOf("outline"), ide.Dock.Layout.SideOf("outline"));
        Assert.HasCount(0, Windows(ide));
    }

    [TestMethod]
    [DoNotParallelize]
    public void TheLightOfAWindow_FollowsTheHandWithoutAllocations()
    {
        using var ide = new DockStage(DockStage.Ide, s_oneWindow);
        ide.Lift("outline");
        Move();
        Assert.AreEqual(0, ide.App.Allocations(Move));
        ide.App.PressKey(Key.Escape);

        void Move()
        {
            for (var i = 0; i < 40; i++)
            {
                ide.App.MovePointer(s_middle + new SizeF64(i % 7, i % 5));
            }
        }
    }

    private static Window? Floating(DockStage ide, string name) => ide.Dock.Find(name)!.Tab is { Window: { IsInner: true } window } ? window : null;

    private static Window[] Windows(DockStage ide)
    {
        Window[] windows = [];
        ide.App.Run(() => windows = [.. Application.Current.Windows.Where(static window => window.IsInner)]);
        return windows;
    }
}
