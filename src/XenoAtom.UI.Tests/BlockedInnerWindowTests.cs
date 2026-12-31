// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the keyboard and the pointer do with a window in an area that waits for another one, or that was put away.</summary>
[TestClass]
public sealed class BlockedInnerWindowTests
{
    private readonly WindowArea _area = new();

    [TestMethod]
    public void AModalWindowOnTheScreen_KeepsTheKeyboardFromItsOwner()
    {
        using var app = Start();
        var (field, clicks) = (new TextBox { Name = "Field" }, 0);
        var button = new Button("Delete").Click(() => clicks++);
        var owner = new Window("A") { Content = new VStack(field, button) };
        var other = new Window("Other") { Content = new TextBox { Name = "Other" } };
        var question = new Window("Question") { Owner = owner, IsModal = true };
        app.Run(() => { _area.Show(other); _area.Show(owner); field.Focus(); _area.Show(question); });
        app.Run(() => app.Application.Show(question));
        app.FindWindow("Main").Activate();
        app.Type("secret");
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Space);
        Assert.AreEqual("", field.Text);
        Assert.AreEqual(0, clicks);

        // The neighbor of the owner is no part of the question.
        app.Run(() => { _area.SetPlace(owner, RectF64.FromSize(0, 0, 200, 200)); _area.SetPlace(other, RectF64.FromSize(300, 200, 200, 120)); });
        app.Find(Role.TextBox, "Other").Click();
        app.Type("one");
        Assert.AreEqual("one", ((TextBox)other.Content!).Text);
        app.Run(question.Close);
        app.FindWindow("Main").Activate();
        app.Run(() => field.Focus());
        app.Type("two");
        Assert.AreEqual("two", field.Text);
    }

    [TestMethod]
    public void AModalWindowOnTheScreen_ComesWhenItsOwnerIsPressed_AndLeavesTheOthersToTheUser()
    {
        var platform = new ScriptedPlatform();
        using var run = new ScriptedRun(platform, new Window("Main") { Content = _area }, new TestClock());
        run.Turn();
        var field = new TextBox();
        var owner = new Window("A") { Content = field };
        var question = new Window("Question") { Owner = owner, IsModal = true };
        _area.Show(owner);
        _area.Show(question);
        Application.Current.Show(question);
        run.Turn();
        var shown = platform.Windows.Single(static window => window.Request.Title == "Question");
        Assert.IsFalse(shown.Request.IsModal, "The system would keep all of the window around the owner from the user.");
        run.Window.Sink.StateChanged(WindowState.Active);
        run.Turn();
        platform.Log.Clear();
        run.Window.Sink.Input(new InputEvent { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left, Position = new RectF64(field.GetPositionInWindow(), field.Size).Center });
        run.Turn();
        CollectionAssert.Contains(platform.Log, "Activate Question");
        Assert.IsFalse(field.IsFocused);
    }

    [TestMethod]
    public void CtrlF6_LeavesOutWhatIsInABlockedWindow()
    {
        using var app = Start();
        var inside = new WindowArea();
        var (first, owner, deep, last) = (new Window("First"), new Window("A") { Content = inside }, new Window("Deep"), new Window("Last"));
        app.Run(() =>
        {
            _area.Show(first);
            _area.Show(owner);
            inside.Show(deep);
            _area.Show(last);
            _area.Show(new Window("Question") { Owner = owner, IsModal = true });
            first.Activate();
        });
        app.PressKey(Key.F6, KeyModifiers.Control);
        Assert.IsTrue(last.IsActive);
        app.PressKey(Key.F6, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.IsTrue(first.IsActive);
    }

    [TestMethod]
    public void CtrlF6_LeavesTheOrderBehindADialogOverAllOfThem()
    {
        using var app = Start();
        var (a, b, yes) = (new Window("A"), new Window("B"), new Button("Yes"));
        app.Run(() => { _area.Show(a); _area.Show(b); new Layer { IsModal = true, Content = yes }.Open(app.Window); });
        app.PressKey(Key.F6, KeyModifiers.Control);
        Assert.IsTrue(yes.IsFocused);
        CollectionAssert.AreEqual(new[] { a, b }, _area.Windows.ToArray());
    }

    [TestMethod]
    public void CtrlF6_EndsWhenTheMenuThatItClosesEndsTheApplication()
    {
        using var app = Start();
        var menu = new Layer { Content = new Button("Close"), IsDismissedOutside = true };
        menu.Closed += _ => app.Window.Close();
        app.Run(() => { var window = new Window("A"); _area.Show(window); menu.Open(window); });
        app.PressKey(Key.F6, KeyModifiers.Control);
        Assert.IsFalse(app.IsRunning);
    }

    [TestMethod]
    public void TheOnlyWindow_IsNotActiveWhenItIsPutAway()
    {
        using var app = Start();
        var window = new Window("A") { Content = new TextBlock("Text") };
        app.Run(() => _area.Show(window));
        Assert.IsTrue(window.IsActive);
        app.Run(() => window.State = WindowState.Hidden);
        Assert.IsFalse(window.IsActive);
        app.PressKey(Key.F4, KeyModifiers.Control);
        Assert.IsTrue(window.IsOpen);
        app.Run(window.Activate);
        Assert.IsTrue(window.IsActive);
        Assert.IsFalse(window.State.HasFlag(WindowState.Hidden));
    }

    private TestApplication Start()
    {
        var app = new TestApplication(() => new Window("Main") { TitleBar = null, Content = _area, Width = 600, Height = 400 });
        app.Activate();
        return app;
    }
}
