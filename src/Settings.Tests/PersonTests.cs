// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Sources;
using Settings.Views;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Settings.Tests;

/// <summary>The settings of a system: a program does not answer for a person, and a person has to see the question first.</summary>
[TestClass]
public sealed class PersonTests
{
    private const string Display = "practice.display";
    private SettingsView _view = null!;
    private StillSettings _source = null!;

    private GroupEditor Group => _view.Page!;

    [TestMethod]
    public void Answer_CountsAfterASecondWithTheQuestion()
    {
        using var app = Open(Display);
        Ask(app);
        app.Advance(TimeSpan.FromSeconds(.4));
        Answer(app);
        Assert.IsTrue(Group.IsAnswerRejected);
        Assert.IsTrue(app.Exists(Role.Text, node => node.Name!.StartsWith("Look at the question for a second", StringComparison.Ordinal)));

        // What is new on the page begins the second again.
        app.Advance(TimeSpan.FromSeconds(.9));
        Answer(app);
        Assert.AreEqual(SaveProgress.NeedsConfirmation, Group.Progress);
        app.Advance(TimeSpan.FromSeconds(.3));
        Answer(app);
        app.Turn();
        Assert.AreEqual(SaveProgress.None, Group.Progress);
        Assert.IsNull(Group.Notice);
        Assert.IsFalse(Group.IsChanged);
    }

    [TestMethod]
    public void TimeInAnotherWindow_DoesNotCount()
    {
        using var app = Open(Display);
        Ask(app);
        app.Advance(TimeSpan.FromSeconds(.8));
        app.ChangeState(WindowState.None);
        app.Advance(TimeSpan.FromSeconds(.5));
        app.Activate();
        app.Advance(TimeSpan.FromSeconds(.5));
        Answer(app);
        Assert.IsTrue(Group.IsAnswerRejected);
    }

    [TestMethod]
    public void TimeBelowAnotherWindow_DoesNotCount()
    {
        using var app = Open(Display);
        Ask(app);
        app.ChangeState(WindowState.Active | WindowState.Covered);
        app.Advance(TimeSpan.FromSeconds(1.5));
        app.ChangeState(WindowState.Active);
        app.Advance(TimeSpan.FromSeconds(.5));
        Answer(app);
        Assert.IsTrue(Group.IsAnswerRejected);
    }

    [TestMethod]
    public void AnswerOfAProgram_NeverCounts()
    {
        using var app = Open(Display);
        Ask(app);
        app.Advance(TimeSpan.FromSeconds(1.5));
        app.Find(Role.Button, "Keep them").Press();
        Assert.IsTrue(Group.IsAnswerRejected);
        Assert.AreEqual(SaveProgress.NeedsConfirmation, Group.Progress);
        app.Advance(TimeSpan.FromSeconds(3));
        Assert.AreEqual(GroupNoticeKind.Undone, Group.Notice!.Kind);
    }

    [TestMethod]
    public void Password_GoesAwayWithTheKeyboard()
    {
        using var app = Open("practice.backup");
        app.Find(Role.TextBox, "Server").Fill("nas");
        app.Find(Role.PasswordBox, "Password").Focus();
        app.Type("correct horse");
        Assert.AreEqual(13, app.Find(Role.PasswordBox, "Password").Value!.Length);

        // The rest of what is not saved stays.
        app.ChangeState(WindowState.None);
        Assert.AreEqual("", app.Find(Role.PasswordBox, "Password").Value);
        Assert.AreEqual("nas", app.Find(Role.TextBox, "Server").Value);
        Assert.IsTrue(Group.IsChanged);
    }

    [TestMethod]
    public void AnswerThatCounts_EndsTheHint_AndGivesTheKeyboardBack()
    {
        using var app = Open(Display);
        app.Find(Role.RadioButton, "Large For a small screen").Select();
        app.Find(Role.RadioButton, "Large For a small screen").Focus();
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.PressKey(Key.S, KeyModifiers.Control);
        Answer(app);
        Assert.IsTrue(Group.IsAnswerRejected);
        app.Advance(TimeSpan.FromSeconds(1.2));
        Answer(app);
        app.Turn();
        Assert.IsFalse(Group.IsAnswerRejected);
        Assert.IsTrue(app.Find(Role.RadioButton, "Large For a small screen").IsFocused);
    }

    private static void Answer(TestApplication app) => app.PressKey(Key.Space);

    private void Ask(TestApplication app)
    {
        app.Find(Role.RadioButton, "Large For a small screen").Select();
        app.PressKey(Key.S, KeyModifiers.Control);
        app.WaitUntil(() => app.Exists(Role.Button, "Keep them"));
        app.FinishMotion();
        app.Find(Role.Button, "Keep them").Focus();
        app.FinishMotion();
    }

    private TestApplication Open(string page)
    {
        var app = new TestApplication(() =>
        {
            _source = new StillSettings(Application.Current.TimeProvider, Schemas.Read(page));
            _view = new SettingsView(new SettingsSession(_source, SettingsWords.English, Application.Current.TimeProvider), new SettingsViewOptions { NeedsPerson = true });
            var window = new Window("System") { Width = 800, Height = 600, Content = _view };
            window.Commands.Add(_view.SaveCommand);
            _ = _view.LoadAsync();
            return window;
        });
        app.Activate();
        app.WaitUntil(() => _view.Page is { IsReady: true });
        app.FinishMotion();
        return app;
    }
}
