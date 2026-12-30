// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A form, a menu in a menu, a dialog and a toast, with the keyboard alone and with the pointer alone.</summary>
[TestClass]
public sealed class AcceptanceTests
{
    private readonly DocumentForm _form = new();

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void KeyboardAlone(bool hasWindows)
    {
        using var app = Show(hasWindows);
        Type(Key.Tab, "New");
        Type(Key.Enter, "New", "new");
        Type(Key.Right, "Save");
        Type(Key.Space, "Save", "saved");
        Assert.IsFalse(_form.SaveButton.IsEffectivelyEnabled, "Everything is saved.");
        Type(Key.Home, "New");
        Type(Key.Enter, "New", "new");
        app.PressKey(Key.S, KeyModifiers.Control);
        Assert.AreEqual("saved", _form.TakeDone(), "The key works in the whole window.");

        // The toolbar is one stop, and remembers where the keyboard was.
        Type(Key.Tab, "Name");
        app.PressKey(Key.F10, KeyModifiers.Shift);
        app.Turn();
        Assert.AreEqual("Copy", DocumentForm.GetFocused(app.Window), "The menu of the right button.");
        app.Type("p");
        Assert.AreEqual("Paste", DocumentForm.GetFocused(app.Window));
        Type(Key.Enter, "Name", "pasted");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreEqual("New", DocumentForm.GetFocused(app.Window));
        Type(Key.End, "More");

        Type(Key.Enter, "Rename…");
        Assert.AreEqual(hasWindows ? 1 : 0, CountWindows(app), "Everything is saved, so the first item is off.");
        Type(Key.Down, "Export");
        Type(Key.Right, "As sound");
        Type(Key.Down, "As a picture");
        Type(Key.Enter, "More", "exported");
        Assert.IsEmpty(app.Window.Layers);

        // The dialog has the safe answer chosen, and Escape gives it.
        Type(Key.Enter, "Rename…");
        Type(Key.End, "Remove…");
        Type(Key.Enter, "Keep");
        Assert.HasCount(1, app.Window.Layers, "The menus have closed before.");
        Type(Key.Tab, "Remove");
        Type(Key.Tab, "Keep");
        app.PressKey(Key.S, KeyModifiers.Control);
        Type(Key.Escape, "More", "Keep");
        Assert.IsTrue(_form.Dialog!.IsAnsweredByPerson);

        // A form in a dialog: the field has the keyboard, and Enter gives the main answer.
        Type(Key.Enter, "Rename…");
        Type(Key.Enter, "New name");
        app.PressKey(Key.Backspace);
        Assert.AreEqual("", _form.NewName!.Text, "All of the old name was selected.");
        Type(Key.Enter, "New name");
        Assert.IsTrue(_form.Dialog.IsOpen, "A name is missing.");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "とう", Caret = 2 });
        Type(Key.Enter, "New name");
        Type(Key.Escape, "New name");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "東", Caret = 1 });
        app.Type(" Fugue");
        Type(Key.Enter, "More", "renamed to 東 Fugue");
        Assert.AreEqual("東 Fugue", _form.Name.Text);

        Type(Key.Enter, "Rename…");
        app.Type("r");
        Assert.AreEqual("Remove…", DocumentForm.GetFocused(app.Window));
        Type(Key.Enter, "Keep");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Type(Key.Enter, "More", "Remove");
        Assert.IsTrue(_form.Toast!.IsOpen);
        Type(Key.F6, "Undo");
        Type(Key.Enter, "More", "undone");
        Assert.IsFalse(_form.Toast.IsOpen);

        void Type(Key key, string focused, string done = "")
        {
            app.PressKey(key);
            app.Turn();
            Assert.AreEqual(done, _form.TakeDone(), $"{key}");
            Assert.AreEqual(focused, DocumentForm.GetFocused(app.Window), $"{key}");
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PointerAlone(bool hasWindows)
    {
        using var app = Show(hasWindows);
        Click(Role.Button, "New", "new");
        app.Find(Role.Button, "Save").Hover();
        app.Advance(TimeSpan.FromMilliseconds(300));
        Assert.IsTrue(app.Window.Layers is [{ IsPassive: true }], "The hint of the button.");
        Click(Role.Button, "Save", "saved");
        Assert.IsEmpty(app.Window.Layers);
        Click(Role.TextBox, "Name");
        app.Find(Role.TextBox, "Name").RightClick();
        app.Turn();
        Click(Role.MenuItem, "Copy", "copied");

        Click(Role.Button, "More");
        app.Find(Role.MenuItem, "Export").Hover();
        app.Advance(TimeSpan.FromMilliseconds(300));
        app.Turn();
        Assert.HasCount(2, app.Window.Layers);
        Assert.AreEqual(hasWindows ? 2 : 0, CountWindows(app));
        Click(Role.MenuItem, "As a picture", "exported");
        Assert.IsEmpty(app.Window.Layers);

        Click(Role.Button, "More");
        Click(Role.MenuItem, "Remove…");
        Click(Role.Button, "Keep", "Keep");
        Click(Role.Button, "More");
        Click(Role.MenuItem, "Remove…");
        Click(Role.Button, "Remove", "Remove");
        Assert.IsTrue(_form.Toast!.IsOpen);
        Click(Role.Button, "Undo", "undone");
        Assert.IsFalse(_form.Toast.IsOpen);
        app.Turn();
        Assert.IsEmpty(app.Window.Layers);

        void Click(Role role, string name, string done = "")
        {
            app.Find(role, name).Click();
            app.Turn();
            Assert.AreEqual(done, _form.TakeDone(), name);
        }
    }

    private TestApplication Show(bool hasWindows) => new(() => _form.CreateWindow(hasWindows ? 330 : 500, hasWindows ? 130 : 320), new TestOptions { Features = hasWindows ? PlatformFeatures.Popups | PlatformFeatures.Transparency : PlatformFeatures.None });

    private static int CountWindows(TestApplication app) => app.Window.Layers.Count(static layer => layer.View is not null);
}
