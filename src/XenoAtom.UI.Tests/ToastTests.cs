// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Short messages at the lower edge of a window.</summary>
[TestClass]
public sealed class ToastTests
{
    private readonly Button _button = new("Delete");
    private readonly List<string> _log = [];
    private readonly Command _undo;

    public ToastTests() => _undo = new Command("Undo", context => _log.Add(context.IsFromProgram ? "program" : "person"));

    [TestMethod]
    public void Toast_GoesByItself()
    {
        using var app = Show();
        _button.Focus();
        var toast = Open(app, "In the trash");
        Assert.IsTrue(toast.IsOpen);
        Assert.IsTrue(_button.IsFocused);
        Assert.IsTrue(app.Exists(Role.Status));
        app.Advance(TimeSpan.FromSeconds(3.9));
        Assert.IsTrue(toast.IsOpen);
        app.Advance(TimeSpan.FromSeconds(.2));
        Assert.IsFalse(toast.IsOpen);
        app.Turn();
        Assert.IsEmpty(app.Window.Layers);
        app.Run(toast.Close);
    }

    [TestMethod]
    public void Toast_WaitsForThePointer()
    {
        using var app = Show();
        var toast = Open(app, "In the trash", _undo);
        app.Find(Role.Button, "Undo").Hover();
        app.Advance(TimeSpan.FromSeconds(20));
        Assert.IsTrue(toast.IsOpen);
        app.LeavePointer();
        app.Advance(TimeSpan.FromSeconds(2.1));
        Assert.IsFalse(toast.IsOpen);
    }

    /// <summary>A text can hold a name that somebody has typed or pasted.</summary>
    [TestMethod]
    [DataRow("x", DisplayName = "One word")]
    [DataRow("word ", DisplayName = "Many words")]
    public void LongText_LeavesTheButtonInTheWindow(string part)
    {
        using var app = new TestApplication(() => new Window("Test") { Width = 380, Height = 320, Content = _button });
        Open(app, string.Concat(Enumerable.Repeat(part, 2000)), _undo);
        app.Find(Role.Button, "Undo").Click();
        Assert.HasCount(1, _log);
    }

    [TestMethod]
    public void Button_RunsItsCommand_AndClosesTheToast()
    {
        using var app = Show();
        _button.Focus();
        var toast = Open(app, "In the trash", _undo);
        app.Find(Role.Button, "Undo").Click();
        Assert.IsFalse(toast.IsOpen);
        app.Turn();
        toast = Open(app, "In the trash", _undo);
        app.Find(Role.Button, "Undo").Press();
        Assert.IsFalse(toast.IsOpen);
        Assert.AreEqual("person program", string.Join(' ', _log));
    }

    [TestMethod]
    public void F6_GoesThere_AndBack()
    {
        using var app = Show();
        _button.Focus();
        var toast = Open(app, "In the trash", _undo);
        app.PressKey(Key.F6);
        var undo = app.Window.FocusedVisual;
        Assert.AreEqual(ButtonKind.Quiet, (undo as Button)?.Kind);
        app.Advance(TimeSpan.FromSeconds(20));
        Assert.IsTrue(toast.IsOpen, "The keyboard is on it.");
        app.PressKey(Key.F6);
        Assert.IsTrue(_button.IsFocused, "There is no other pane, so it goes back.");
        app.PressKey(Key.F6);
        Assert.AreSame(undo, app.Window.FocusedVisual);
        app.PressKey(Key.Escape);
        Assert.IsFalse(toast.IsOpen);
        Assert.IsTrue(_button.IsFocused);

        toast = Open(app, "In the trash", _undo);
        app.PressKey(Key.F6);
        app.PressKey(Key.Enter);
        Assert.IsFalse(toast.IsOpen);
        Assert.IsTrue(_button.IsFocused);
        Assert.AreEqual("person", string.Join(' ', _log));
    }

    [TestMethod]
    public void Several_StandAboveEachOther()
    {
        using var app = Show();
        var first = Open(app, "First", _undo);
        app.Advance(TimeSpan.FromSeconds(2));
        var second = Open(app, "Second", _undo);
        Assert.HasCount(1, app.Window.Layers);
        Assert.IsTrue(app.Find(Role.Status, "First").Bounds.Bottom < app.Find(Role.Status, "Second").Bounds.Top);
        app.PressKey(Key.F6);
        app.Advance(TimeSpan.FromSeconds(2.1));
        Assert.AreEqual((false, true), (second.IsOpen && !first.IsOpen, first.IsOpen), "The keyboard is on the first one.");
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.IsFalse(second.IsOpen);
        app.Run(first.Close);
        app.Turn();
        Assert.IsEmpty(app.Window.Layers);
    }

    [TestMethod]
    public void Click_GoesPastIt()
    {
        var clicks = 0;
        _button.Click(() => clicks++);
        using var app = Show();
        Open(app, "In the trash");
        app.Find(Role.Button, "Delete").Click();
        Assert.AreEqual(1, clicks);
        Assert.HasCount(1, app.Window.Layers);
    }

    [TestMethod]
    public void Dialog_MakesItWait()
    {
        using var app = Show();
        var toast = Open(app, "In the trash", _undo);
        app.Run(() => _ = Dialog.AskAsync(app.Window, "Sure?"));
        app.Advance(TimeSpan.FromSeconds(20));
        Assert.IsTrue(toast.IsOpen, "The user has something else to answer.");
        app.PressKey(Key.Escape);
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.IsFalse(toast.IsOpen);
    }

    [TestMethod]
    [DataRow("owner")]
    [DataRow("content")]
    [DataRow("window")]
    public void WhatGoes_TakesNoToastWithIt_ExceptTheWindow(string what)
    {
        using var app = Show();
        app.Run(() => app.Application.Show(new Window("Other")));
        var toast = Open(app, "In the trash", _undo);
        app.Run(() =>
        {
            switch (what)
            {
                case "owner":
                    ((VStack)_button.Parent!).Remove(_button);
                    break;
                case "content":
                    app.Window.Content = new TextBlock("New");
                    break;
                case "window":
                    app.Window.Close();
                    break;
            }
        });
        Assert.AreEqual(what != "window", toast.IsOpen);
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.IsFalse(toast.IsOpen);
    }

    [TestMethod]
    public void SecretOwner_HidesTheText()
    {
        var secret = new Secret(new Button("Show"));
        using var app = TestApplication.Show(new VStack(secret));
        app.Run(() => Toast.Show(secret, "It is 1234"));
        app.Turn();
        Assert.DoesNotContain("1234", app.GetTree());
    }

    [TestMethod]
    public void OwnerWithoutAWindow_IsAnError()
    {
        using var app = Show();
        app.Run(() => Assert.ThrowsExactly<InvalidOperationException>(() => Toast.Show(new Button("Alone"), "Text")));
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    public void Toast_LooksLikeTimbre(string name)
    {
        using var app = Show();
        app.Window.Use(new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name));
        Open(app, "The piece is on the disk");
        Open(app, "3 files are in the trash", _undo);
        app.FinishMotion();
        app.Verify(name);
    }

    private Toast Open(TestApplication app, string text, Command? action = null)
    {
        Toast toast = null!;
        app.Run(() => toast = Toast.Show(_button, text, action));
        app.Turn();
        return toast;
    }

    private TestApplication Show() => new(() => new Window("Test") { Width = 400, Height = 220, Content = new VStack(_button) });

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => semantics.IsSecret = true;
    }
}
