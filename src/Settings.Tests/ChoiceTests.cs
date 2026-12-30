// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Settings.Model;
using Settings.Sources;
using Settings.Views;
using Settings.Words;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace Settings.Tests;

/// <summary>The control for one of a few choices.</summary>
[TestClass]
public class ChoiceTests
{
    [TestMethod]
    public void InANarrowWindow_NoWordBreaks()
    {
        using var bench = new ViewBench("look", new SizeF64(900, 640));
        var app = bench.App;
        Assert.IsTrue(app.Exists(Role.RadioGroup, "Skin"));
        app.Resize(new SizeF64(360, 640));
        app.FinishMotion();
        var skin = app.Find(Role.ComboBox, "Skin");
        Assert.AreEqual("Timbre", skin.Value);
        Assert.IsFalse(app.Exists(Role.RadioGroup, "Skin"));

        // The keyboard and the pointer work in it as in the other one.
        skin.Focus();
        app.PressKey(Key.Enter);
        app.FinishMotion();
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.AreEqual("Draft", skin.Value);
        app.Resize(new SizeF64(900, 640));
        app.FinishMotion();
        Assert.IsTrue(app.Exists(Role.RadioGroup, "Skin"));
    }

    [TestMethod]
    public void Schema_CanAskForAList()
    {
        const string schema = """
            { "title": "sound", "properties": {
              "plain": { "type": "string", "enum": ["One", "Two"], "default": "One" },
              "asked": { "type": "string", "enum": ["One", "Two"], "default": "One", "x-editor": "select" },
              "other": { "type": "string", "enum": ["One", "Two"], "default": "One", "x-editor": "carousel" } } }
            """;
        SettingsView view = null!;
        using var app = new TestApplication(() =>
        {
            var clock = Application.Current.TimeProvider;
            view = new SettingsView(new SettingsSession(new PracticeSettings(clock, "Test", schema), new SettingsWords(), clock), new SettingsViewOptions());
            _ = view.LoadAsync();
            return new Window("Test") { Width = 900, Height = 640, Content = view };
        });
        app.WaitUntil(() => app.Exists(Role.ComboBox, "Asked"));
        Assert.IsTrue(app.Exists(Role.RadioGroup, "Plain"));
        Assert.IsTrue(app.Exists(Role.RadioGroup, "Other"));
    }
}
