// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.TextFieldKeyTests;

namespace XenoAtom.UI.Tests;

/// <summary>Undo, the clipboard and the menu of a field.</summary>
[TestClass]
public sealed class TextFieldCommandTests
{
    [TestMethod]
    [DataRow(KeyboardStyle.Windows)]
    [DataRow(KeyboardStyle.Linux)]
    [DataRow(KeyboardStyle.Mac)]
    public void Keys_CutCopyPasteUndoAndRedo(KeyboardStyle style)
    {
        var box = new TextBox().Text("one two");
        using var app = TextFieldTests.Start(box, new TestOptions { KeyboardStyle = style });
        var primary = style == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control;
        app.PressKey(Key.Tab);
        app.Run(() => box.Editor.Select(4, new TextPosition(7)));
        app.PressKey(Key.C, primary);
        Assert.AreEqual("two", app.System.Clipboard.Text);
        app.PressKey(Key.X, primary);
        Assert.AreEqual("one |", Write(box));
        app.PressKey(Key.V, primary);
        app.PressKey(Key.V, primary);
        Assert.AreEqual("one twotwo|", Write(box));
        app.PressKey(Key.Z, primary);
        app.PressKey(Key.Z, primary);
        app.PressKey(Key.Z, primary);
        Assert.AreEqual("one Atwo|", Write(box));
        app.PressKey(style == KeyboardStyle.Windows ? Key.Y : Key.Z, style == KeyboardStyle.Windows ? primary : primary | KeyModifiers.Shift);
        Assert.AreEqual("one |", Write(box));
        app.PressKey(Key.A, primary);
        Assert.AreEqual("Aone |", Write(box));
    }

    [TestMethod]
    [DataRow(KeyboardStyle.Windows)]
    [DataRow(KeyboardStyle.Linux)]
    public void SecondKeys_DoTheSame(KeyboardStyle style)
    {
        var box = new TextBox().Text("one");
        using var app = TextFieldTests.Start(box, new TestOptions { KeyboardStyle = style });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Insert, KeyModifiers.Control);
        Assert.AreEqual("one", app.System.Clipboard.Text);
        app.System.Clipboard.Text = null;
        app.PressKey(Key.Delete, KeyModifiers.Shift);
        Assert.AreEqual(("", "one"), (box.Text, app.System.Clipboard.Text));
        app.PressKey(Key.Insert, KeyModifiers.Shift);
        Assert.AreEqual("one", box.Text);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("", box.Text);
        app.PressKey(style == KeyboardStyle.Windows ? Key.Z : Key.Y, style == KeyboardStyle.Windows ? KeyModifiers.Control | KeyModifiers.Shift : KeyModifiers.Control);
        Assert.AreEqual("one", box.Text);
    }

    [TestMethod]
    public void Paste_KeepsTheOrder_WhenTheAnswerIsLate()
    {
        var box = new TextBox().Text("a selected z");
        using var app = TextFieldTests.Start(box);
        app.System.Clipboard.Text = "1";
        app.PressKey(Key.Tab);
        app.Run(() => box.Editor.Select(2, new TextPosition(10)));
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a Aselected| z", Write(box));

        // The letter takes the place of the selection, and it was written after the paste.
        app.Type("x");
        Assert.AreEqual("a x| z", Write(box));
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Type("y");
        app.PressKey(Key.Home);
        app.Type(">");
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual(">|a 1x1y z", Write(box));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(">|a 1xy z", Write(box));
    }

    [TestMethod]
    public void TwoPastes_AtTheSamePlace_KeepTheirOrder()
    {
        var box = new TextBox().Text("abc").MaxLength(5);
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.System.Clipboard.Text = "123";
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.V, KeyModifiers.Control);
        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual("12312|", Write(box));
    }

    [TestMethod]
    [DataRow("focus")]
    [DataRow("undo")]
    [DataRow("read-only")]
    [DataRow("disabled")]
    [DataRow("removed")]
    public void LatePaste_IsDropped_WhenNobodyWantsItAnyMore(string reason)
    {
        var (box, next) = (new TextBox(), new TextBox());
        var row = new VStack(box, next);
        using var app = TextFieldTests.Start(row);
        app.System.Clipboard.Text = "late";
        app.PressKey(Key.Tab);
        app.Type("a");
        app.System.Clipboard.IsBusy = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        switch (reason)
        {
            case "focus":
                // It is dropped also when the keyboard comes back.
                app.PressKey(Key.Tab);
                app.PressKey(Key.Tab, KeyModifiers.Shift);
                break;
            case "undo":
                app.PressKey(Key.Z, KeyModifiers.Control);
                break;
            case "read-only":
                app.Run(() => box.IsReadOnly = true);
                break;
            case "disabled":
                app.Run(() => box.IsEnabled = false);
                break;
            default:
                app.Run(() => row.Remove(box));
                break;
        }

        app.System.Clipboard.IsBusy = false;
        Assert.AreEqual((reason == "undo" ? "" : "a", ""), (box.Text, next.Text));
    }

    [TestMethod]
    public void BusyOrRefusingClipboard_DoesNoHarm()
    {
        var box = new TextBox().Text("abc");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.System.Clipboard.Fails = true;
        app.PressKey(Key.V, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.AreEqual("", box.Text);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("abc", box.Text);
        Assert.IsNull(app.System.Clipboard.Text);
    }

    [TestMethod]
    public void Password_GivesNothing_AndKeepsTheKeysFromOthers()
    {
        var box = new PasswordBox();
        var row = new VStack(box, new Button("Next"));
        using var app = TextFieldTests.Start(row);
        var undone = 0;
        app.Run(() => app.Window.Commands.Add(new Command("Undo all", () => undone++) { Gesture = KeyGesture.Primary(Key.Z) }));
        app.PressKey(Key.Tab);
        app.Type("secret");
        app.PressKey(Key.A, KeyModifiers.Control);
        foreach (var key in (Key[])[Key.C, Key.X, Key.Z])
        {
            app.PressKey(key, KeyModifiers.Control);
        }

        app.PressKey(Key.Insert, KeyModifiers.Control);
        app.PressKey(Key.Delete, KeyModifiers.Shift);
        Assert.IsNull(app.System.Clipboard.Text);
        Assert.AreEqual(0, undone);
        Assert.AreEqual(6, box.Length);
        Assert.IsTrue(box.Use(static characters => characters.SequenceEqual("secret")));

        app.System.Clipboard.Text = "other";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.IsTrue(box.Use(static characters => characters.SequenceEqual("other")));

        // A tool sees the menu, and nothing of the secret. The menu goes with the field.
        OpenMenu(app, box, 1);
        CollectionAssert.AreEqual((string[])["Paste", "Select all"], app.FindAll(Role.MenuItem).Select(static item => item.Name).ToArray());
        app.PressKey(Key.Escape);
        app.PressKey(Key.F10, KeyModifiers.Shift);
        Assert.AreEqual(2, app.FindAll(Role.MenuItem).Count);
        app.Run(() => row.Remove(box));
        Assert.IsFalse(app.Exists(Role.MenuItem));
    }

    [TestMethod]
    public void Menu_WorksOnTheSelection_AndIsNoEndOfTheEdit()
    {
        var committed = 0;
        var (box, button) = (new TextBox().OnCommitted(_ => committed++), new Button("Next"));
        using var app = TextFieldTests.Start(new VStack(box, button));
        app.PressKey(Key.Tab);
        app.Type("one two");
        app.Run(() => box.Editor.Select(0, new TextPosition(3)));
        OpenMenu(app, box, 2);
        Assert.IsTrue(app.Find(Role.MenuItem, "Copy").IsEnabled);
        Assert.IsFalse(app.Find(Role.MenuItem, "Redo").IsEnabled);
        app.Find(Role.MenuItem, "Cut").Click();
        Assert.IsFalse(app.Exists(Role.MenuItem));
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual(("| two", "one", 0), (Write(box), app.System.Clipboard.Text, committed));

        // Beside the selection, the press is about its own place.
        app.Run(() => box.Editor.Select(0, new TextPosition(2)));
        OpenMenu(app, box, 4);
        Assert.IsFalse(app.Find(Role.MenuItem, "Copy").IsEnabled);
        app.Find(Role.MenuItem, "Paste").Click();
        Assert.AreEqual((" twoone|", 0), (Write(box), committed));

        // With the keyboard, and then away from the field.
        app.PressKey(Key.F10, KeyModifiers.Shift);
        app.Find(Role.MenuItem, "Select all").Click();
        Assert.AreEqual("A twoone|", Write(box));
        app.PressKey(Key.F10, KeyModifiers.Shift);
        Assert.IsTrue(app.Exists(Role.MenuItem));
        app.Find(Role.Button).Focus();
        Assert.AreEqual(0, committed);
        app.PressKey(Key.Escape);
        Assert.AreEqual(1, committed);
    }

    [TestMethod]
    public void App_CanReplaceTheMenuAndACommand()
    {
        var asked = 0;
        var box = new TextBox().Text("abc").ContextMenu(() => new Menu(new MenuItem("Mine", () => { })));
        var plain = new TextBox().Text("abc");
        box.Commands.Add(new Command("Before", () => asked++) { Gesture = KeyGesture.Primary(Key.C) });
        using var app = TextFieldTests.Start(new VStack(box, plain));
        app.PressKey(Key.Tab);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual((1, null), (asked, app.System.Clipboard.Text));
        app.PressKey(Key.F10, KeyModifiers.Shift);
        Assert.AreEqual("Mine", app.Find(Role.MenuItem).Name);
        app.PressKey(Key.Escape);

        // Also when the field has its own already.
        app.PressKey(Key.Tab);
        app.Run(() => plain.Commands.Add(new Command("After", () => asked++) { Gesture = KeyGesture.Primary(Key.C) }));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual((2, null), (asked, app.System.Clipboard.Text));
    }

    [TestMethod]
    public void ReadOnly_CanBeCopied_AndNotCut()
    {
        var box = new TextBox().Text("abc").IsReadOnly(true);
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.IsNull(app.System.Clipboard.Text);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("abc", app.System.Clipboard.Text);
        app.System.Clipboard.Text = "no";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("abc", box.Text);
    }

    [TestMethod]
    public void Drag_GoesOn_WhileThePointerRestsBeyondTheEdge()
    {
        var box = new TextBox().Text(string.Join(' ', Enumerable.Repeat("word", 40))).Width(120);
        using var app = TextFieldTests.Start(box);
        var start = GetPoint(box, 1);
        Press(app, start);
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(200, start.Y), HeldButtons = PointerButtons.Left });
        var first = box.Editor.Selection.Length;
        app.Advance(TimeSpan.FromMilliseconds(200));
        var second = box.Editor.Selection.Length;
        Assert.IsGreaterThan(first, second);
        app.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(box.Text.Length - 1, box.Editor.Selection.Length);

        // The timer has ended with the text, and the button ends it too.
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(-50, start.Y), HeldButtons = PointerButtons.Left });
        app.Advance(TimeSpan.FromMilliseconds(100));
        Release(app, new PointF64(-50, start.Y));
        var last = box.Editor.Selection;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(last, box.Editor.Selection);
        Assert.IsGreaterThan(10, last.Caret.Index);
    }

    private static void OpenMenu(TestApplication app, TextField box, int index)
    {
        var at = GetPoint(box, index);
        app.MovePointer(at);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = at, Button = PointerButton.Right, HeldButtons = PointerButtons.Right });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = at, Button = PointerButton.Right });
    }
}
