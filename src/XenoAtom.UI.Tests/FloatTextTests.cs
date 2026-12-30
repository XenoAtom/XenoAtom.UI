// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Fields in what floats, and what floats while somebody writes.</summary>
[TestClass]
public sealed class FloatTextTests
{
    private readonly Button _button = new("Rename");
    private readonly TextBox _field = new() { Text = "Prelude", Width = 120 };

    [TestMethod]
    [DataRow("dialog")]
    [DataRow("window")]
    [DataRow("popup")]
    public void FieldThatOpens_HasItsTextSelected(string what)
    {
        using var app = Show(_button);
        app.Activate();
        app.Run(() =>
        {
            switch (what)
            {
                case "dialog":
                    _ = new Dialog("Rename", _field).ShowAsync(_button);
                    break;
                case "window":
                    _ = new Dialog("Rename", _field).ShowAsync();
                    break;
                case "popup":
                    new Popup(_field).Open(_button);
                    break;
            }
        });
        if (what == "window")
        {
            app.FindWindow("Rename").Activate();
        }

        Assert.IsTrue(_field.IsFocused);
        app.Type("Fugue");
        Assert.AreEqual("Fugue", _field.Text, "Who opens it wants to write another one.");
    }

    [TestMethod]
    public void Writing_ClosesTheHint()
    {
        _field.Tooltip("How others find it");
        using var app = Show(_field);
        app.Activate();
        app.Find(Role.TextBox).Click();
        foreach (var kind in new[] { TextInputEventKind.Composition, TextInputEventKind.Commit })
        {
            app.LeavePointer();
            app.Advance(TimeSpan.FromSeconds(1));
            app.Find(Role.TextBox).Hover();
            app.Advance(TimeSpan.FromMilliseconds(300));
            app.Turn();
            Assert.HasCount(1, app.Window.Layers);

            // An input method takes the keys, so the window hears only of the text.
            app.Send(new TextInputEvent { Kind = kind, Text = "と", Caret = 1 });
            Assert.IsEmpty(app.Window.Layers, $"{kind}");
        }

        StringAssert.Contains(_field.Text, "と");
    }

    [TestMethod]
    public void Toast_DoesNotDisturbAComposition()
    {
        using var app = Show(_field);
        app.Activate();
        app.Find(Role.TextBox).Click();
        app.Run(_field.SelectAll);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "とう", Caret = 2 });
        app.Run(() => Toast.Show(_field, "Saved", new Command("Undo", static () => { })));
        app.PressKey(Key.F6);
        Assert.IsTrue(_field.IsFocused, "The key is for the input method.");
        app.Advance(TimeSpan.FromSeconds(5));
        Assert.IsEmpty(app.Window.Layers);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "東", Caret = 1 });
        Assert.AreEqual("東", _field.Text);
    }

    [TestMethod]
    public void Menu_EndsAComposition()
    {
        var menu = new Menu(new MenuItem("Clear", static () => { }));
        _field.ContextMenu(menu);
        using var app = Show(_field);
        app.Activate();
        app.Find(Role.TextBox).Click();
        app.Run(_field.SelectAll);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "とう", Caret = 2 });
        app.Find(Role.TextBox).RightClick();
        app.Turn();
        Assert.IsTrue(menu.IsOpen);
        app.PressKey(Key.Escape);
        Assert.IsFalse(menu.IsOpen, "The key is for the menu, and not for the input method.");
        Assert.IsTrue(_field.IsFocused);
        Assert.DoesNotContain("とう", _field.Text);
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 400, Height = 240, Content = new VStack(content) });
}
