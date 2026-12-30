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
