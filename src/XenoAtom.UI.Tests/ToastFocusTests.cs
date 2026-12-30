// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Who has the keyboard after a message, when a message goes, and how many there are.</summary>
[TestClass]
public sealed class ToastFocusTests
{
    private readonly List<string> _log = [];
    private readonly Command _undo;
    private readonly VStack _stack = new(new Button("First"), new Button("Second"), new TextBox { Text = "Text" });

    public ToastFocusTests() => _undo = new Command("Undo", () => _log.Add("undo")) { Gesture = new KeyGesture(Key.Z, KeyModifiers.Control) };

    [TestMethod]
    public void AClickOnItsButton_GivesTheKeyboardBack_ToWhoHadItLast()
    {
        using var app = Show();
        var (first, text) = (_stack.Children[0], _stack.Children[2]);
        first.Focus();
        Open(app, "One");
        app.PressKey(Key.F6);
        app.PressKey(Key.F6);
        Assert.IsTrue(first.IsFocused);
        text.Focus();
        app.Find(Role.Button, "Undo").Click();
        Assert.IsTrue(text.IsFocused);
        Assert.AreEqual("undo", string.Join(' ', _log));
    }

    [TestMethod]
    public void WhoHasTheKeyboardBack_IsNotKeptAlive()
    {
        using var app = Show();
        var first = Leave(app);
        app.Turn();
        for (var i = 0; i < 3 && first.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(first.IsAlive);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Leave(TestApplication app)
        {
            var button = _stack.Children[0];
            button.Focus();
            app.Run(() => Toast.Show(app.Window, "One", _undo).StaysOpen = true);
            app.PressKey(Key.F6);
            app.PressKey(Key.F6);
            _stack.Children[1].Focus();
            _stack.Remove(button);
            return new WeakReference(button);
        }
    }

    [TestMethod]
    public void WhenTheLastPlaceHasGone_TheNextMessageDoesNotGetTheKeyboard()
    {
        using var app = Show();
        var first = _stack.Children[0];
        first.Focus();
        Open(app, "One");
        Open(app, "Two");
        app.PressKey(Key.F6);
        _stack.Remove(first);
        app.Turn();
        app.PressKey(Key.Escape);
        Assert.HasCount(1, app.FindAll(Role.Status));
        Assert.IsNull(app.Window.FocusedVisual);
    }

    [TestMethod]
    public void TheKeysOfTheCommand_CloseTheNewestMessage_AndItsButtonItsOwn()
    {
        using var app = Show();
        app.Run(() => app.Window.Commands.Add(_undo));
        var toasts = new[] { Open(app, "One"), Open(app, "Two"), Open(app, "Three") };
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("True True False", string.Join(' ', toasts.Select(static toast => toast.IsOpen)));
        app.FindAll(Role.Button, "Undo")[0].Click();
        Assert.AreEqual("False True False", string.Join(' ', toasts.Select(static toast => toast.IsOpen)));
        Assert.HasCount(2, _log);
    }

    [TestMethod]
    public void ACommandThatDoesNotRun_LeavesItsMessage()
    {
        // Nobody hears of this change, so only the last question says no.
        var can = true;
        var command = new Command("Undo", () => _log.Add("undo")) { CanExecute = () => can };
        using var app = Show();
        var toast = Open(app, new TextBlock("One"), command);
        can = false;
        app.Find(Role.Button, "Undo").Click();
        Assert.IsTrue(toast.IsOpen);
        can = true;
        app.Find(Role.Button, "Undo").Click();
        Assert.IsFalse(toast.IsOpen);
        Assert.HasCount(1, _log);
    }

    [TestMethod]
    public void OnlyTheNewest_AreShown_AndOlderOnesComeBack()
    {
        using var app = Show();
        var toasts = Enumerable.Range(1, 6).Select(number => Open(app, $"{number}")).ToArray();
        Assert.AreEqual("4 5 6", GetShown());
        foreach (var status in app.FindAll(Role.Status))
        {
            Assert.IsTrue(app.Window.Bounds.Contains(status.Bounds), $"{status.Bounds}");
        }

        // The one with the keyboard stays.
        app.PressKey(Key.F6);
        toasts = [.. toasts, Open(app, "7")];
        Assert.AreEqual("4 5 6 7", GetShown());
        app.PressKey(Key.Escape);
        Assert.AreEqual("5 6 7", GetShown());

        // Nobody has seen the hidden ones, so their time has not come.
        app.Run(() => Array.ForEach(toasts, static toast => toast.StaysOpen = false));
        app.Advance(TimeSpan.FromSeconds(4.1));
        Assert.AreEqual("1 2 3", GetShown());
        app.Advance(TimeSpan.FromSeconds(20));
        Assert.IsTrue(toasts.All(static toast => !toast.IsOpen));

        string GetShown() => string.Join(' ', app.FindAll(Role.Status).Select(static status => status.Name));
    }

    [TestMethod]
    public void WhatItHasShown_CanBeShownAgain_AndWhatIsSomewhereElseStaysAsItIs()
    {
        using var app = Show();
        var lamp = new Lamp { Text = "Copied" };
        for (var i = 0; i < 2; i++)
        {
            var toast = Open(app, lamp, null);
            app.Run(toast.Close);
            app.FinishMotion();
        }

        var used = _stack.Children[0];
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => Toast.Show(app.Window, used)));
        Assert.AreEqual(VerticalAlignment.Auto, used.VerticalAlignment);
    }

    [TestMethod]
    public void Close_IsForTheUIThread()
    {
        using var app = Show();
        var toast = Open(app, "One");
        Exception? error = null;
        var thread = new Thread(() => error = Assert.ThrowsExactly<InvalidOperationException>(toast.Close));
        thread.Start();
        thread.Join();
        Assert.IsNotNull(error);
        Assert.IsTrue(toast.IsOpen);
    }

    [TestMethod]
    public void TheKeysInAnotherMessage_CloseTheNewestThatOffersIt()
    {
        using var app = Show();
        app.Run(() => app.Window.Commands.Add(_undo));
        var toasts = new[] { Open(app, "One"), Open(app, "Two"), Open(app, new TextBlock("Three"), new Command("View", static () => { })) };
        app.FindAll(Role.Button, "View")[0].Focus();
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("True False True", string.Join(' ', toasts.Select(static toast => toast.IsOpen)));

        // In one that offers it, they mean this one.
        toasts = [toasts[0], Open(app, "Four")];
        app.FindAll(Role.Button, "Undo")[0].Focus();
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("False True", string.Join(' ', toasts.Select(static toast => toast.IsOpen)));
    }

    [TestMethod]
    public void ACommandInOneWindow_LeavesTheMessagesOfAnother()
    {
        using var app = Show();
        var other = new Window("Other") { Width = 300, Height = 200, Content = new Button("Other") };
        app.Run(() => app.Application.Show(other));
        app.Turn();
        var here = Open(app, "One");
        Toast? there = null;
        app.Run(() => (there = Toast.Show(other, "Two", _undo)).StaysOpen = true);
        app.Turn();
        app.Run(() => _undo.Execute(_stack.Children[0]));
        Assert.IsFalse(here.IsOpen);
        Assert.IsTrue(there!.IsOpen);
    }

    [TestMethod]
    public void AMessageThatTheCommandShows_Stays()
    {
        using var app = Show();
        Toast? next = null;
        Command? command = null;
        command = new Command("Next", () => (next = Toast.Show(app.Window, "Two", command)).StaysOpen = true);
        var first = Open(app, new TextBlock("One"), command);
        app.Find(Role.Button, "Next").Click();
        Assert.IsFalse(first.IsOpen);
        Assert.IsTrue(next!.IsOpen);
        app.Run(() => command.Execute(_stack.Children[0]));
        Assert.IsTrue(next!.IsOpen);
        Assert.HasCount(1, app.FindAll(Role.Status));
    }

    [TestMethod]
    public void ACommandThatClosesTheNewestItself_ClosesNoOther()
    {
        using var app = Show();
        Toast? last = null;
        var command = new Command("Undo", () => last!.Close());
        var first = Open(app, new TextBlock("One"), command);
        last = Open(app, new TextBlock("Two"), command);
        app.Run(() => command.Execute(_stack.Children[0]));
        Assert.IsFalse(last.IsOpen);
        Assert.IsTrue(first.IsOpen);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void APopupMeanwhile_LeavesTheWayBack(bool isOfTheMessage)
    {
        using var app = Show();
        var text = _stack.Children[2];
        text.Focus();
        Open(app, "One");
        app.PressKey(Key.F6);
        var button = app.Window.FocusedVisual!;
        app.Run(() => new Popup(new Button("In it")) { TakesKeyboard = true }.Open(isOfTheMessage ? button : _stack));
        app.Turn();
        Assert.AreNotSame(button, app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        Assert.AreSame(button, app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        Assert.AreSame(text, app.Window.FocusedVisual);
    }

    [TestMethod]
    public void WhoIsInAnotherWindowNow_DoesNotGetTheKeyboard()
    {
        using var app = Show();
        var first = _stack.Children[0];
        first.Focus();
        Open(app, "One");
        Open(app, "Two");
        app.PressKey(Key.F6);
        _stack.Remove(first);
        var other = new Window("Other") { Width = 300, Height = 200, Content = first };
        app.Run(() => app.Application.Show(other));
        app.Turn();
        app.FindWindow("Toast").Activate();
        Assert.IsNotNull(app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        Assert.HasCount(1, app.FindAll(Role.Status));
        Assert.IsNull(app.Window.FocusedVisual);
        Assert.IsNull(other.FocusedVisual);
    }

    [TestMethod]
    public void AWindowThatCloses_LetsTheContentOfItsMessagesGo()
    {
        using var app = Show();
        var other = new Window("Other") { Width = 300, Height = 200, Content = new Button("Other") };
        app.Run(() => app.Application.Show(other));
        app.Turn();
        var lamp = new Lamp { Text = "Copied" };
        app.Run(() => Toast.Show(other, lamp).StaysOpen = true);
        app.Turn();
        app.Run(other.Close);
        app.Turn();
        Assert.IsNull(lamp.Parent);
        Assert.IsTrue(Open(app, lamp, null).IsOpen);
    }

    [TestMethod]
    public void TheOneWithTheKeyboard_IsHidden_WhenTheKeyboardLeaves()
    {
        using var app = Show();
        _stack.Children[0].Focus();
        Open(app, "1");
        app.PressKey(Key.F6);
        for (var i = 2; i < 5; i++)
        {
            Open(app, $"{i}");
        }

        Assert.HasCount(4, app.FindAll(Role.Status));
        app.PressKey(Key.F6);
        app.Turn();
        Assert.HasCount(3, app.FindAll(Role.Status));
    }

    [TestMethod]
    public void AHiddenMessage_WakesNobody_AndHasItsWholeTimeWhenItIsSeen()
    {
        using var app = Show();
        Toast? first = null;
        app.Run(() => first = Toast.Show(app.Window, "1"));
        var others = Enumerable.Range(2, 3).Select(number => Open(app, $"{number}")).ToArray();
        app.FinishMotion();
        app.Advance(TimeSpan.FromSeconds(3.7));
        Assert.HasCount(3, app.FindAll(Role.Status));
        app.Run(() => Array.ForEach(others, static toast => toast.Close()));
        app.Turn();
        app.Advance(TimeSpan.FromSeconds(3.5));
        Assert.IsTrue(first!.IsOpen);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(first.IsOpen);
    }

    private TestApplication Show() => new(() => new Window("Toast") { Width = 400, Height = 220, Content = _stack }, new TestOptions());

    private Toast Open(TestApplication app, string text) => Open(app, new TextBlock(text), _undo);

    private static Toast Open(TestApplication app, Visual content, Command? action)
    {
        Toast? toast = null;
        app.Run(() => (toast = Toast.Show(app.Window, content, action)).StaysOpen = true);
        app.Turn();
        return toast!;
    }
}
