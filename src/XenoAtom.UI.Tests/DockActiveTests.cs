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

/// <summary>Which pane is the active one, and which has the keyboard, when panes and windows come and go.</summary>
[TestClass]
public sealed class DockActiveTests
{
    private static readonly SizeF64 s_window = new(400, 300);

    /// <summary>Ctrl+W closes what the user works in, and not what the app has shown beside it.</summary>
    [TestMethod]
    public void APaneThatIsShownInTheBackground_IsNotTheActiveOne()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Click(ide.Content("files"));
        ide.App.Run(() => ide.Dock.Show("b.cs", DockPlace.Documents, takesFocus: false));
        ide.App.Turn();
        Assert.IsTrue(ide.Content("files").IsFocused);
        Assert.AreEqual(("files", "b.cs"), (ide.Dock.ActivePane?.Title, ide.Dock.ActiveDocument?.Title));
        ide.PressPrimary(Key.W);
        ide.App.Turn();
        Assert.IsNotNull(ide.Dock.Layout.Find("b.cs"));
        Assert.IsTrue(ide.Dock.Layout.Find("files") is { IsClosed: true });
    }

    /// <summary>One that covers the active pane takes its place.</summary>
    [TestMethod]
    public void APaneThatIsShownOverTheActiveOne_IsTheActiveOne()
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.Click(ide.Tab("a.cs"));
        ide.App.Run(() => ide.Dock.Show("b.cs", DockPlace.Documents, takesFocus: false));
        ide.App.Turn();
        Assert.AreEqual("b.cs", ide.Dock.ActivePane?.Title);
    }

    /// <summary>The keyboard goes to a neighbor by itself when the app moves a pane. The user has not gone there.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMoveByTheApp_LeavesTheActivePane(bool intoWindow)
    {
        using var ide = new DockStage(DockStage.Ide);
        ide.App.Run(() => ide.Dock.Show("a.cs"));
        ide.App.Turn();
        if (!intoWindow)
        {
            ide.Tab("a.cs").Focus();
        }

        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Move("a.cs", intoWindow ? DockPlace.Window(s_window) : DockPlace.Beside("files", DockSide.Bottom)));
        ide.App.Turn();
        Assert.AreEqual("a.cs", ide.Dock.ActivePane?.Title, string.Join(", ", ide.Dock.Layout.Recent));
        if (!intoWindow)
        {
            Assert.IsTrue(ide.Tab("a.cs").IsFocused);
        }
    }

    [TestMethod]
    public void AfterAFloatingWindowOfTheUserCloses_ThePaneOfBeforeIsActive()
    {
        using var ide = new DockStage(DockStage.Ide.Activate("a.cs").Move("b.cs", DockPlace.Floating(RectF64.FromSize(180, 120, 400, 300))));
        ide.App.Run(() => ide.Dock.Show("files"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("b.cs"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Activate("a.cs").Activate("b.cs"));
        ide.App.Turn();
        ide.App.Run(ide.Tab("b.cs").Window!.RequestClose);
        ide.App.Turn();
        Assert.AreEqual("a.cs", ide.Dock.ActivePane?.Title, string.Join(", ", ide.Dock.Layout.Recent));
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
    }

    /// <summary>The dock is only a part of the window.</summary>
    [TestMethod]
    public void AFloatingWindowThatCloses_LeavesTheKeyboardOutsideOfTheDock()
    {
        using var ide = new DockStage(DockStage.Ide.Move("outline", DockPlace.Floating(RectF64.FromSize(300, 100, 300, 300))));
        var box = ide.Get(() =>
        {
            var box = new TextBox();
            ide.App.Window.Content = null;
            ide.App.Window.Content = new EdgeLayout().Top(box).Center(ide.Dock);
            return box;
        });
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("a.cs"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("outline"));
        ide.App.Turn();
        Assert.IsTrue(ide.Content("outline").IsFocused);
        ide.App.Run(() => box.Focus());
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Close("outline"));
        ide.App.Turn();
        ide.App.Turn();
        Assert.IsTrue(box.IsFocused);
    }

    /// <summary>Nobody has worked in a pane of the main window yet.</summary>
    [TestMethod]
    public void AfterAWindowCloses_SomebodyHasTheKeyboard_AlsoWithoutAPaneOfBefore()
    {
        using var ide = new DockStage(DockStage.Ide.Move("b.cs", DockPlace.Window(s_window)));
        CloseWindowOf(ide, "b.cs");
        Assert.IsTrue(ide.Content("a.cs").IsFocused);
    }

    [TestMethod]
    public void AfterAWindowCloses_AMinimizedOneDoesNotGetTheKeyboard()
    {
        using var ide = new DockStage(DockStage.Ide.Activate("a.cs").Move("b.cs", DockPlace.Window(s_window)).Move("files", DockPlace.Window(s_window)));
        ide.App.Run(() => ide.Tab("b.cs").Window!.State = WindowState.Hidden);
        CloseWindowOf(ide, "files");
        Assert.IsTrue(ide.Content("a.cs").IsFocused, string.Join(", ", ide.Dock.Layout.Recent));
    }

    [TestMethod]
    public void AfterAToolFolds_TheWindowOfThePaneOfBeforeComesToTheFront()
    {
        using var ide = new DockStage(DockStage.Ide.Move("b.cs", DockPlace.Window(s_window)));
        var window = ide.Tab("b.cs").Window!;
        ide.App.FindWindow(window.Title).Activate();
        ide.App.Run(() => ide.Dock.Show("b.cs"));
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("files"));
        ide.App.Turn();
        Assert.IsFalse(window.IsActive);
        ide.App.PressKey(Key.Escape, KeyModifiers.Shift);
        ide.App.Turn();
        ide.App.Turn();
        Assert.IsTrue(window.IsActive && ide.Content("b.cs").IsFocused);
    }

    /// <summary>What is shown is seen, also when nobody gives it the keyboard.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMinimizedWindow_ComesBack_AlsoWithoutTheKeyboard(bool isInside)
    {
        using var ide = new DockStage(DockStage.Ide.Move("b.cs", isInside ? DockPlace.Floating(RectF64.FromSize(300, 100, 400, 300)) : DockPlace.Window(s_window)));
        ide.App.FindWindow("Test").Activate();
        var window = ide.Tab("b.cs").Window!;
        ide.App.Run(() => window.State = WindowState.Hidden);
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("b.cs", DockPlace.Documents, takesFocus: false));
        ide.App.Turn();
        Assert.AreEqual(WindowState.None, window.State & WindowState.Hidden);
    }

    [TestMethod]
    public void TheMinimizedMainWindow_ComesBackForItsPane()
    {
        using var ide = new DockStage(DockStage.Ide.Activate("a.cs").Move("b.cs", DockPlace.Window(s_window)));
        ide.App.FindWindow("Test").ChangeState(WindowState.Hidden);
        ide.App.FindWindow("b.cs").Activate();
        ide.App.Turn();
        ide.App.Run(() => ide.Dock.Show("a.cs"));
        ide.App.Turn();
        Assert.AreEqual(WindowState.None, ide.App.Window.State & WindowState.Hidden);
    }

    [TestMethod]
    public void AToolThatIsAboveTheOthers_GoesOnWithTheTabThatIsChosen()
    {
        using var ide = new DockStage(DockStage.Ide.Fold(DockSide.Bottom, true));
        ide.App.Find(Role.ToggleButton, "output").Click();
        ide.App.Turn();
        ide.Click(ide.Tab("problems"));
        ide.App.Turn();
        Assert.AreEqual<DockKey?>("problems", ide.Dock.PeekedKey);
        ide.App.Run(() => ide.Dock.Layout = ide.Dock.Layout.Close("output"));
        ide.App.Turn();
        Assert.IsNotNull(ide.Tab("problems").Page.Window);

        // Its icon puts it away.
        ide.App.Find(Role.ToggleButton, "problems").Click();
        ide.App.Turn();
        Assert.IsNull(ide.Dock.PeekedKey);
    }

    [TestMethod]
    public void CtrlTabToAnotherWindow_LeavesTheLargeGroup()
    {
        using var ide = new DockStage(DockStage.Ide.Move("b.cs", DockPlace.Window(s_window)).Activate("a.cs").Maximize("a.cs"));
        ide.App.FindWindow("Test").Activate();
        ide.App.Run(() => ide.Dock.Show("a.cs"));
        ide.App.Turn();
        ide.HoldControl(true);
        ide.PressPrimary(Key.Tab);
        ide.HoldControl(false);
        ide.App.Turn();
        Assert.IsTrue(ide.Content("b.cs").IsFocused);
        Assert.AreEqual<DockKey?>("a.cs", ide.Dock.Layout.Maximized);
    }

    private static void CloseWindowOf(DockStage ide, string name)
    {
        var window = ide.Tab(name).Window!;
        ide.App.FindWindow(window.Title).Activate();
        ide.Content(name).Focus();
        ide.App.Turn();
        ide.App.Run(window.RequestClose);
        ide.App.Turn();
        ide.App.Turn();
    }
}
