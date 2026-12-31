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

/// <summary>Panes in windows of their own.</summary>
[TestClass]
public sealed class DockWindowTests
{
    private static readonly PointF64 s_outside = new(500, -300);

    private static DockLayout WithWindow => DockStage.Ide.Move("b.cs", DockPlace.Window(new SizeF64(500, 400)));

    [TestMethod]
    public void ATabThatLeavesTheWindow_IsAWindowAtThePointer()
    {
        using var ide = new DockStage(DockStage.Ide);
        var main = ide.App.FindWindow("Test");
        main.Activate();
        ide.Lift("outline");
        var before = ide.Dock.Layout;
        main.MovePointer(s_outside);
        Assert.HasCount(2, ide.App.Platform.Windows);
        var window = ide.App.Platform.Windows[1];
        Assert.AreEqual("outline", window.Window!.Title);
        Assert.AreEqual(before, ide.Dock.Layout, "Until the drop nothing has changed.");

        // The pointer still holds the tab where it has taken it, and the window goes with it.
        var tab = ide.Tab("outline");
        Assert.AreSame(window.Window, tab.Window);
        for (var i = 0; i < 3; i++)
        {
            var pointer = new PointF64(s_outside.X + (i * 40), s_outside.Y - (i * 25));
            main.MovePointer(pointer);
            var place = tab.GetPositionInWindow();
            Assert.AreEqual(pointer.X, window.Left + place.X + 20, 1);
            Assert.AreEqual(pointer.Y, window.Top + place.Y + 12, 1);
        }

        ide.App.PointerUp();
        Assert.IsNotNull(ide.Dock.Layout.WindowOf("outline"));
        Assert.AreEqual(1, ide.Made.Count(static name => name == "outline"), "Its content was moved.");
        Assert.IsTrue(ide.Content("outline").IsFocused);
        Assert.IsTrue(window.Window.IsActive);

        // The hand does not hold it any more.
        var left = window.Left;
        main.MovePointer(new PointF64(300, -300));
        Assert.AreEqual(left, window.Left);
        Assert.IsTrue(ide.Dock.Undo());
        ide.App.Turn();
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.AreEqual(before.SideOf("outline"), ide.Dock.Layout.SideOf("outline"));
    }

    [TestMethod]
    public void OverAWindow_ItIsATabAgain()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Lift("outline");
        var main = ide.App.FindWindow("Test");
        main.MovePointer(s_outside);
        main.MovePointer(new PointF64(990, 250));
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.IsTrue(ide.Tab("outline").IsLifted);
        main.MovePointer(s_outside);
        Assert.HasCount(2, ide.App.Platform.Windows);
        main.MovePointer(new PointF64(990, 250));
        ide.App.PointerUp();
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"), ide.Dock.Layout.ToString());
        Assert.IsTrue(ide.Content("outline").IsFocused);
    }

    /// <summary>Such as the one with the settings.</summary>
    [TestMethod]
    public void OverAWindowWithoutPanes_ItStaysAWindow()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Lift("outline");
        ide.App.Run(() => Application.Current.Show(new Window("Settings") { Width = 300, Height = 200, Content = new TextBlock("Settings") }));
        var (main, settings) = (ide.App.Platform.Windows[0], ide.App.Platform.Windows[1]);
        ide.App.FindWindow("Test").MovePointer(new PointF64(settings.Left + 100 - main.Left, settings.Top + 100 - main.Top));
        Assert.HasCount(3, ide.App.Platform.Windows);
        Assert.AreEqual("outline", ide.Tab("outline").Window!.Title);
        ide.App.PointerUp();
        Assert.IsNotNull(ide.Dock.Layout.WindowOf("outline"));
    }

    [TestMethod]
    public void AnApp_CanRefuseAWindow()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Dock.Accepts = static (pane, next) => next.WindowOf(pane.Key) is null;
        var before = ide.Dock.Layout;
        ide.Lift("outline");
        ide.App.FindWindow("Test").MovePointer(s_outside);
        Assert.HasCount(1, ide.App.Platform.Windows);
        ide.App.PointerUp();
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.AreEqual(before.SideOf("outline"), ide.Dock.Layout.SideOf("outline"));
        ide.OpenMenu("outline");
        ide.App.Find(Role.MenuItem, "Move to").Hover();
        ide.App.Advance(TimeSpan.FromSeconds(1));
        Assert.IsEmpty(ide.App.FindAll(Role.MenuItem, static node => node.Name == "Window of its own"));
    }

    [TestMethod]
    public void Escape_BringsItBack()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Lift("outline");
        var before = ide.Dock.Layout;
        var main = ide.App.FindWindow("Test");
        main.MovePointer(s_outside);
        main.Activate();
        ide.App.PressKey(Key.Escape);
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.AreEqual(before.SideOf("outline"), ide.Dock.Layout.SideOf("outline"));
        Assert.IsNotNull(ide.Content("outline").Window);
        ide.App.PointerUp();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ALonePane_TakesItsWindowWithIt(bool drops)
    {
        using var ide = new DockStage(WithWindow);
        var (main, own) = (ide.App.Platform.Windows[0], ide.App.Platform.Windows[1]);
        Assert.AreEqual("b.cs", own.Window!.Title);
        var (tab, window, start) = (ide.Tab("b.cs"), ide.App.FindWindow("b.cs"), new PointF64(own.Left, own.Top));
        var grip = tab.GetPositionInWindow() + new SizeF64(20, 12);
        window.MovePointer(grip);
        ide.App.PointerDown();
        window.MovePointer(grip + new SizeF64(4, 40));
        Assert.HasCount(2, ide.App.Platform.Windows, "It is the same window, at the pointer.");
        Assert.AreEqual(start.Y + 40, own.Top, 1);
        Assert.AreSame(own.Window, tab.Window);

        // Over the documents of the main window.
        MoveOnDesk(new PointF64(main.Left + 600, main.Top + 250));
        Assert.IsTrue(own.IsUnseen);
        Assert.AreSame(main.Window, tab.Window);
        if (drops)
        {
            ide.App.PointerUp();
            Assert.HasCount(1, ide.App.Platform.Windows);
            Assert.IsNull(ide.Dock.Layout.WindowOf("b.cs"));
            Assert.IsTrue(ide.Content("b.cs").IsFocused);
        }
        else
        {
            window.Activate();
            ide.App.PressKey(Key.Escape);
            Assert.IsFalse(own.IsUnseen);
            Assert.AreEqual(start, new PointF64(own.Left, own.Top), "The window is where it was.");
            Assert.AreSame(own.Window, tab.Window);
            ide.App.PointerUp();
        }

        void MoveOnDesk(PointF64 place) => window.MovePointer(new PointF64(place.X - own.Left, place.Y - own.Top));
    }

    /// <summary>With Wayland nobody can move a window, and a finger is no mouse.</summary>
    [TestMethod]
    public void WhereNobodyCanHoldAWindow_ItOpensAtTheDrop()
    {
        using var ide = new DockStage(DockStage.Ide, new TestOptions { Features = PlatformFeatures.SeveralWindows });
        ide.Lift("outline");
        MoveOut();
        Assert.HasCount(1, ide.App.Platform.Windows);
        ide.App.MovePointer(new PointF64(990, 250));
        Assert.IsTrue(ide.Tab("outline").IsLifted);
        MoveOut();
        ide.App.PointerUp();
        Assert.HasCount(2, ide.App.Platform.Windows);
        Assert.AreEqual("outline", ide.Tab("outline").Window!.Title);

        // Alone in its window it goes to the other one, and this closes only at the end. Outside there is nothing more for it.
        var (main, own) = (ide.App.Platform.Windows[0], ide.App.Platform.Windows[1]);
        var (window, grip) = (ide.App.FindWindow("outline"), ide.Tab("outline").GetPositionInWindow() + new SizeF64(20, 12));
        window.MovePointer(grip);
        ide.App.PointerDown();
        window.MovePointer(grip + new SizeF64(4, 60));
        ide.App.Platform.Send(own, new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(-50, 0), HeldButtons = PointerButtons.Left, TargetWindow = -1 });
        Assert.HasCount(2, ide.App.Platform.Windows);
        Assert.AreSame(own.Window, ide.Tab("outline").Window);
        window.MovePointer(new PointF64(main.Left + 990 - own.Left, main.Top + 250 - own.Top));
        Assert.HasCount(2, ide.App.Platform.Windows);
        ide.App.PointerUp();
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.AreEqual(DockSide.Right, ide.Dock.Layout.SideOf("outline"), ide.Dock.Layout.ToString());

        void MoveOut() => ide.App.MovePointer(s_outside);
    }

    /// <summary>The tabs are in the title: beside the buttons of the window, and what is free moves the window.</summary>
    [TestMethod]
    public void TheTabs_StandInTheTitle()
    {
        var dock = new DockView(static key => new DockPane(key.Name, () => new Button(key.Name)) { IsDocument = true }) { Layout = WithWindow };
        using var test = HostingTests.Start(new ScriptedPlatform { Features = PlatformFeatures.SeveralWindows | PlatformFeatures.WindowParts }, new Window("Test") { Width = 1000, Height = 600, Content = dock });
        test.Turn();
        var (tab, parts) = (dock.Find("b.cs")!.Tab!, test.Platform.Windows[1].Parts);
        var title = parts[0];
        Assert.AreEqual(WindowPart.Title, title.Part);
        Assert.AreEqual(tab.Size.Height, title.Bounds.Height);
        var end = tab.View!.EndPart!;
        var menu = RectF64.FromSize(end.GetPositionInWindow().X, end.GetPositionInWindow().Y, end.Size.Width, end.Size.Height);
        foreach (var part in (WindowPart[])[WindowPart.Minimize, WindowPart.Maximize, WindowPart.Close])
        {
            Assert.IsGreaterThanOrEqualTo(menu.Right, parts.Single(other => other.Part == part).Bounds.Left, $"{part} is beside the menu of the pane.");
        }

        // The last one at a place counts.
        Assert.AreEqual(WindowPart.Content, parts.Last(part => part.Bounds.Contains(tab.GetPositionInWindow() + new SizeF64(20, 12))).Part);
        Assert.AreEqual(WindowPart.Title, parts.Last(part => part.Bounds.Contains(new PointF64((tab.GetPositionInWindow().X + tab.Size.Width + menu.Left) / 2, 10))).Part);
    }

    [TestMethod]
    public void ItsWindow_LooksAsTheDockDoes()
    {
        using var ide = new DockStage(WithWindow);
        var (main, own) = (ide.Dock.Window!, ide.Tab("b.cs").Window!);
        Assert.AreSame(Theme.Nocturne, own.Scope!.Theme);

        // For the first time, and then another one.
        foreach (var theme in (Theme[])[Theme.Aubade, Theme.Nocturne])
        {
            ide.App.Run(() => main.Use(theme));
            Assert.AreSame(theme, own.Scope!.Theme);
            Assert.AreSame(theme, ide.Tab("b.cs").Scope!.Theme);
        }

        ide.App.Run(() => main.FlowDirection = FlowDirection.RightToLeft);
        Assert.IsTrue(ide.Tab("b.cs").IsRightToLeft);
        Assert.IsGreaterThan(own.Size.Width / 2, ide.Tab("b.cs").GetPositionInWindow().X);
    }

    /// <summary>As in one window: the pane, the dock, the main window, the application.</summary>
    [TestMethod]
    public void AKey_FindsTheCommandsOfTheMainWindow()
    {
        using var ide = new DockStage(WithWindow);
        var (main, saved) = (ide.Dock.Window!, 0);
        ide.App.Run(() => main.Commands(new Command("Save", () => saved++) { Gesture = KeyGesture.Primary(Key.S) }));
        var own = ide.App.FindWindow("b.cs");
        own.Activate();
        ide.App.Run(() => ide.Content("b.cs").Focus());
        ide.PressPrimary(Key.S);
        Assert.AreEqual(1, saved);
        ide.App.Run(() => Assert.IsTrue(ide.Tab("b.cs").Window!.GetCommands().Any(static command => command.Text == "Save")));

        // The documents in the order of their last use, also those of other windows.
        ide.HoldControl(true);
        ide.PressPrimary(Key.Tab);
        ide.HoldControl(false);
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
        Assert.IsTrue(main.IsActive);

        // A dialog of the main window keeps all that is behind it.
        own.Activate();
        ide.App.Run(() => _ = new Dialog("Wait", null, DialogButton.Ok).ShowAsync(ide.Dock));
        ide.PressPrimary(Key.S);
        Assert.AreEqual(1, saved);
    }

    [TestMethod]
    public void ItsWindow_ClosesWithItsPanes_WhenNobodySaysNo()
    {
        using var ide = new DockStage(WithWindow) { Refuses = true };
        ide.App.FindWindow("b.cs").RequestClose();
        Assert.HasCount(2, ide.App.Platform.Windows);
        ide.Refuses = false;
        ide.App.FindWindow("b.cs").RequestClose();
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.IsNull(ide.Dock.Layout.Find("b.cs"));
    }

    [TestMethod]
    public void WhenTheViewGoes_TheWindowsGo_AndTheLayoutKeepsThem()
    {
        using var ide = new DockStage(WithWindow);
        var main = ide.Dock.Window!;
        ide.App.Run(() => main.Content = null);
        Assert.HasCount(1, ide.App.Platform.Windows);
        Assert.IsNotNull(ide.Dock.Layout.WindowOf("b.cs"));
        ide.App.Run(() => main.Content = ide.Dock);
        Assert.HasCount(2, ide.App.Platform.Windows);
        ide.App.FindWindow("Test").RequestClose();
        Assert.HasCount(0, ide.App.Platform.Windows, "The app ends with its main window.");
    }

    [TestMethod]
    public void AWindow_OpensOthers_WhileTheMainOneIsMinimized()
    {
        using var ide = new DockStage(WithWindow.Move("outline", DockPlace.With("b.cs")));
        ide.App.FindWindow("Test").ChangeState(WindowState.Hidden);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("outline", DockPlace.Window(new SizeF64(300, 300))));
        Assert.HasCount(3, ide.App.Platform.Windows);
        Assert.AreEqual("outline", ide.Tab("outline").Window!.Title);
    }

    /// <summary>What the windows beside the main one have, is there again after the next start.</summary>
    [TestMethod]
    public void WhenTheMainWindowCloses_TheLayoutKeepsAllWindows()
    {
        var layout = DockStage.Ide.Move("outline", DockPlace.Window(new SizeF64(300, 200))).Move("b.cs", DockPlace.Window(new SizeF64(300, 200)));
        using var ide = new DockStage(layout);
        ide.App.FindWindow("Test").RequestClose();
        Assert.HasCount(0, ide.App.Platform.Windows);
        Assert.AreEqual(layout, ide.Dock.Layout);
    }

    [TestMethod]
    public void TheMenu_GivesAPaneAWindow_AndBringsItBack()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.OpenMenu("b.cs");
        ide.App.Find(Role.MenuItem, "Move to").Hover();
        ide.App.Advance(TimeSpan.FromSeconds(1));
        ide.App.Find(Role.MenuItem, "Window of its own").Click();
        Assert.HasCount(2, ide.App.Platform.Windows);
        Assert.IsTrue(ide.Content("b.cs").IsFocused);
    }
}
