// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Dialogs above a window, and as a window of their own.</summary>
[TestClass]
public sealed class DialogTests
{
    private static readonly DialogButton[] s_buttons = [DialogButton.Save, DialogButton.Discard, DialogButton.Cancel];

    private readonly Button _button = new("Close");
    private readonly List<string> _log = [];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Escape_AndTheKeyboard_GiveAnAnswer(bool hasOwner)
    {
        using var app = Show();
        foreach (var (key, expected) in new[] { (Key.Escape, "Cancel"), (Key.Enter, "Cancel"), (Key.Space, "Cancel") })
        {
            _button.Focus();
            var dialog = Open(app, hasOwner, null, s_buttons);
            Assert.AreEqual("Cancel", GetFocused(app), "The safe answer has the keyboard.");
            app.PressKey(key);
            Expect(app, dialog, expected, isPerson: true);
            Assert.IsTrue(_button.IsFocused);
        }

        _button.Focus();
        var other = Open(app, hasOwner, null, s_buttons);
        app.PressKey(Key.Tab);
        Assert.AreEqual("Save", GetFocused(app), "Tab goes around in it.");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreEqual("Discard", GetFocused(app));
        app.PressKey(Key.Enter);
        Expect(app, other, "Discard", isPerson: true);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Click_GivesAnAnswer(bool hasOwner)
    {
        using var app = Show();
        var dialog = Open(app, hasOwner, null, s_buttons);
        FindKey(app, hasOwner, "Save").Click();
        Expect(app, dialog, "Save", isPerson: true);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Form_HasTheKeyboard_AndEnterGivesTheMainAnswer(bool hasOwner)
    {
        using var app = Show();
        var isComplete = new State<bool>(false);
        var field = new Field();
        var dialog = Open(app, hasOwner, new VStack(new TextBlock("Name"), field), DialogButton.OK with { CanChoose = () => isComplete.Value }, DialogButton.Cancel);
        Assert.IsTrue(field.IsFocused);
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.IsTrue(dialog.Dialog.IsOpen, "The form is not complete.");
        isComplete.Value = true;
        app.Turn();
        app.PressKey(Key.Enter);
        Expect(app, dialog, "OK", isPerson: true);

        // The content is still in the dialog, and a field does not keep Escape for itself.
        var again = Reopen(app, dialog.Dialog, hasOwner);
        Assert.IsTrue(field.IsFocused);
        app.PressKey(Key.Escape);
        Expect(app, again, "Cancel", isPerson: true);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Program_IsNoPerson(bool hasOwner)
    {
        using var app = Show();
        var dialog = Open(app, hasOwner, null, s_buttons);
        FindKey(app, hasOwner, "Save").Press();
        Expect(app, dialog, "Save", isPerson: false);
        dialog = Reopen(app, dialog.Dialog, hasOwner);
        app.Run(() => dialog.Dialog.Answer(DialogButton.Discard));
        Expect(app, dialog, "Discard", isPerson: false);
        dialog = Reopen(app, dialog.Dialog, hasOwner);
        app.Run(dialog.Dialog.Close);
        Expect(app, dialog, "Cancel", isPerson: false);
        app.Run(dialog.Dialog.Close);
        Assert.ThrowsExactly<ArgumentException>(() => dialog.Dialog.Answer(DialogButton.Yes));
    }

    [TestMethod]
    [DataRow("goes")]
    [DataRow("closes")]
    [DataRow("reloads")]
    public void OwnerThatGoes_GivesTheSafeAnswerOnce(string how)
    {
        using var app = Show();
        app.Run(() => app.Application.Show(new Window("Other")));
        var dialog = Open(app, hasOwner: true, null, s_buttons);
        app.Run(() =>
        {
            if (how == "goes")
            {
                ((VStack)app.Window.Content!).Remove(_button);
            }
            else if (how == "closes")
            {
                app.Window.Close();
            }
            else
            {
                app.Window.Content = new TextBlock("New");
            }
        });
        Expect(app, dialog, "Cancel", isPerson: false);
        Assert.HasCount(1, _log);
    }

    [TestMethod]
    public void LastWindowThatCloses_AnswersToo()
    {
        using var app = Show();
        Task<DialogButton>? first = null;
        app.Run(() => first = Dialog.AskAsync(_button, "Save?", s_buttons));
        app.Run(app.Window.Close);
        Assert.IsFalse(app.IsRunning);
        app.Dispose();
        Assert.IsTrue(first!.Wait(TimeSpan.FromSeconds(10)), "The answer comes on another thread, because who waits may have something to save.");
        Assert.AreEqual(DialogButton.Cancel, first.Result);
    }

    [TestMethod]
    [DataRow("Cancel", true)]
    [DataRow("Discard", false)]
    public void WindowThatTheUserCloses_AsksFirst(string choice, bool staysOpen)
    {
        using var app = Show();
        app.Window.Closing += async e =>
        {
            var answer = await Dialog.AskAsync(app.Window, "Save?", s_buttons);
            _log.Add(answer.Text);
            e.IsCanceled = answer == DialogButton.Cancel;
        };
        app.RequestClose();
        app.RequestClose();
        Assert.IsEmpty(_log, "The second request does not end the question.");
        app.Find(Role.Button, choice).Click();
        app.Turn();
        Assert.AreEqual(choice, string.Join(' ', _log));
        Assert.AreEqual(staysOpen, app.IsRunning);
    }

    [TestMethod]
    public void WindowOfADialog_ThatTheUserCloses_GivesTheSafeAnswer()
    {
        using var app = Show();
        var dialog = Open(app, hasOwner: false, null, s_buttons);
        app.FindWindow("Save the changes?").RequestClose();
        Expect(app, dialog, "Cancel", isPerson: false);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Dialog_ClosesAllMenusAndPopups(bool isFromMenu)
    {
        // Each of them has a window of its own, which would lie over the dialog.
        using var app = Show(new SizeF64(130, 60));
        var dialog = new Dialog("Sure?", null, DialogButton.OK, DialogButton.Cancel);
        Task<DialogButton> answer = null!;
        Popup popup = null!;
        var ask = new Button("Ask").Click(() => answer = dialog.ShowAsync(popup.Content));
        var menu = new Menu(new MenuItem("More", new MenuItem("Ask", () => answer = dialog.ShowAsync(_button))));
        popup = new Popup(new VStack(new Probe(100, 200), ask)) { IsDismissedOutside = false };
        app.Run(() =>
        {
            popup.Open(_button);
            if (isFromMenu)
            {
                menu.Open(_button);
            }
        });
        app.Turn();
        if (isFromMenu)
        {
            app.Find(Role.MenuItem, "More").Click();
            app.Turn();
            app.Find(Role.MenuItem, "Ask").Click();
        }
        else
        {
            app.Find(Role.Button, "Ask").Click();
        }

        app.Turn();
        Assert.IsTrue(dialog.IsOpen);
        Assert.HasCount(1, app.Window.Layers);
        Assert.IsFalse(popup.IsOpen);
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.AreEqual(DialogButton.Cancel, answer.Result);
    }

    [TestMethod]
    public void EscapeInADialog_ClosesItsMenuFirst()
    {
        using var app = Show();
        var button = new Button("Kind");
        var popup = new Popup(new Button("Inner"));
        var dialog = Open(app, hasOwner: true, button, DialogButton.OK, DialogButton.Cancel);
        app.Run(() => popup.Open(button));
        app.Turn();
        app.PressKey(Key.Escape);
        Assert.IsFalse(popup.IsOpen);
        Assert.IsTrue(dialog.Dialog.IsOpen);
        app.PressKey(Key.Escape);
        Expect(app, dialog, "Cancel", isPerson: true);
    }

    [TestMethod]
    public void WhatIsBehind_CannotBeUsed()
    {
        using var app = Show();
        var clicks = 0;
        _button.Click(() => clicks++);
        app.Window.Commands.Add(new Command("Save", () => clicks++) { Gesture = KeyGesture.Primary(Key.S) });
        _button.Focus();
        var dialog = Open(app, hasOwner: true, null, s_buttons);
        app.PressKey(Key.S, KeyModifiers.Control);
        var error = Assert.ThrowsExactly<TestFailedException>(() => app.Find(Role.Button, "Close").Click());
        StringAssert.Contains(error.Message, "covers");
        Assert.AreEqual(0, clicks);
        Assert.IsTrue(dialog.Dialog.IsOpen);
        Assert.AreEqual("Save the changes?", app.Find(Role.Dialog).Name);
    }

    [TestMethod]
    public void SmallWindow_KeepsTheButtons()
    {
        using var app = Show(new SizeF64(300, 160));
        var dialog = Open(app, hasOwner: true, new TextBlock(string.Join(" ", Enumerable.Repeat("A long text that nobody reads.", 60))) { MaxWidth = 260 }, s_buttons);
        app.Turn();
        FindKey(app, hasOwner: true, "Save").Click();
        Expect(app, dialog, "Save", isPerson: true);
    }

    [TestMethod]
    public void WrongButtons_AreAnError()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new Dialog("x", null, DialogButton.OK, DialogButton.OK));
        Assert.ThrowsExactly<ArgumentNullException>(() => new Dialog("x", null, null!, DialogButton.OK));
        Assert.ThrowsExactly<InvalidOperationException>(() => { _ = new Dialog("x", null).ShowAsync(new Button("Nowhere")); });
    }

    [TestMethod]
    public void SecretOwner_HidesTheDialog()
    {
        var secret = new Secret(new Button("Show"));
        using var app = TestApplication.Show(new VStack(secret));
        app.Run(() => _ = new Dialog("It is 1234", null).ShowAsync(secret));
        app.Turn();
        Assert.DoesNotContain("1234", app.GetTree());
        app.PressKey(Key.Escape);
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    public void Dialog_LooksLikeTimbre(string name)
    {
        using var app = Show(new SizeF64(420, 240));
        app.Window.Use(new[] { Theme.Nocturne, Theme.Aubade, Theme.Marcato }.Single(theme => theme.Name == name));
        _button.Focus();
        app.PressKey(Key.Tab);
        app.Run(() => _ = Dialog.AskAsync(_button, "Remove melody.printing?", "Two apps use this service: Files and Notes. They cannot print until you install it again.",
            new DialogButton("Remove") { IsDangerous = true }, new DialogButton("Keep") { IsMain = true, IsSafe = true }));
        app.FinishMotion();
        app.Verify(name);
    }

    [TestMethod]
    public void WindowOfADialog_IsAsLargeAsItsContent()
    {
        using var app = Show();
        app.Run(() => _ = new Dialog("Remove melody.printing?", new TextBlock("They cannot print."), DialogButton.OK, DialogButton.Cancel).ShowAsync());
        app.FinishMotion();
        app.FindWindow("Remove melody.printing?").Capture().Verify();
    }

    private TestApplication Show(SizeF64 size = default)
        => new(() => new Window("Test") { Width = size == default ? 500 : size.Width, Height = size == default ? 300 : size.Height, Content = new VStack(_button) });

    private (Dialog Dialog, Task<DialogButton> Answer) Open(TestApplication app, bool hasOwner, Visual? content, params DialogButton[] buttons)
        => Reopen(app, new Dialog("Save the changes?", content, buttons), hasOwner);

    private (Dialog Dialog, Task<DialogButton> Answer) Reopen(TestApplication app, Dialog dialog, bool hasOwner)
    {
        Task<DialogButton> answer = null!;
        app.Run(() => answer = AskAsync());
        app.Turn();
        if (!hasOwner)
        {
            app.FindWindow(dialog.Title).Activate();
        }

        Assert.IsTrue(dialog.IsOpen);
        return (dialog, answer);

        async Task<DialogButton> AskAsync()
        {
            var chosen = await (hasOwner ? dialog.ShowAsync(_button) : dialog.ShowAsync());
            _log.Add(chosen.Text);
            return chosen;
        }
    }

    private static void Expect(TestApplication app, (Dialog Dialog, Task<DialogButton> Answer) dialog, string expected, bool isPerson)
    {
        app.Turn();
        Assert.IsTrue(dialog.Answer.IsCompletedSuccessfully);
        Assert.AreEqual((expected, isPerson, false), (dialog.Answer.Result.Text, dialog.Dialog.IsAnsweredByPerson, dialog.Dialog.IsOpen));
    }

    private static TestNode FindKey(TestApplication app, bool hasOwner, string text)
        => hasOwner ? app.Find(Role.Button, text) : app.FindWindow("Save the changes?").Find(Role.Button, text);

    private static string? GetFocused(TestApplication app)
    {
        var focused = app.Application.Windows[^1].FocusedVisual as Button;
        return (focused?.Content as TextBlock)?.Text;
    }

    private sealed class Secret : Visual
    {
        public Secret(Visual content) => AddChild(content);

        protected internal override void Describe(ref Semantics semantics) => semantics.IsSecret = true;
    }

    private sealed class Field : Visual
    {
        protected internal override bool IsFocusable => true;

        protected internal override bool IsTextTarget => true;

        protected override SizeHints OnMeasure(Rendering.MeasureContext context) => new(new SizeF64(100, 24));
    }
}
