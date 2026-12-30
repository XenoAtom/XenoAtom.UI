// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Ways on which a part of a password could reach a snapshot, a log or a record, and what an input method can do in one.</summary>
[TestClass]
public sealed class TextSecretEdgeTests
{
    [TestMethod]
    [DataRow("p")]
    [DataRow("PASS")]
    public void MessageWithTheSecretInIt_DoesNotTellWhere(string password)
    {
        // With only the letter hidden, "Enter your •assword" would tell it.
        var box = new PasswordBox().Placeholder("Enter your password").Validate(static _ => "A password needs 8 characters.");
        using var app = TextFieldTests.Start(box);
        var node = app.Find(Role.PasswordBox);
        Assert.AreEqual(("Enter your password", "A password needs 8 characters."), (node.Help, node.Error));
        app.Run(() => box.Set(password));
        node = app.Find(Role.PasswordBox);
        Assert.AreEqual(("•••", "•••"), (node.Help, node.Error));
        app.Run(() => box.Set("xyz"));
        Assert.AreEqual("A password needs 8 characters.", app.Find(Role.PasswordBox).Error);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void KeyThatMovesTheFocusToASecret_IsInNoLog(bool hasFrame)
    {
        // The button goes, and the next key is for its neighbor.
        var (button, box) = (new Button("Next"), new PasswordBox());
        using var app = TextFieldTests.Start(new VStack(button, box), new TestOptions { RecordsChanges = true });
        app.Run(() => button.Focus());
        var key = new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.S };
        if (hasFrame)
        {
            app.Run(() => button.IsVisible = false);
            app.Send(key);
        }
        else
        {
            app.Run(() =>
            {
                button.IsVisible = false;
                app.Window.HandleInput(app.OnlyView(), key);
            });
        }

        Assert.IsTrue(box.IsFocused);
        Assert.DoesNotContain("KeyDown S", app.Inspector.Changes.ToString());
        var path = app.SaveRecord(Path.Combine(AppContext.BaseDirectory, "SecretRecord"));
        Assert.DoesNotContain("KeyDown S", File.ReadAllText(Path.Combine(path, "record.md")));
    }

    [TestMethod]
    public void AccentThatIsAPartOfItsOwn_IsShownInASecret()
    {
        // The letter and its accent are one bullet, and two parts of the text in work.
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Send(new TextInputEvent
        {
            Kind = TextInputEventKind.Composition,
            Text = "a\u0301",
            Caret = 2,
            Parts = [new(0, 1, false), new(1, 1, true)],
        });
        Assert.AreEqual("•", box.Editor.Layout.Text.ToString());
        Assert.AreEqual(1, box.Editor.GetPart(1).Range.End);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "á" });
        Assert.AreEqual(1, box.Length);
    }

    [TestMethod]
    public void KeyThatMovesTheFocusTwice_IsInNoLog()
    {
        // The first field gives the keyboard to a button and hides it, so the password box is the third one that gets it.
        var (field, button, box) = (new TextBox(), new Button("Next"), new PasswordBox());
        using var app = TextFieldTests.Start(new VStack(field, button, box), new TestOptions { RecordsChanges = true });
        app.PressKey(Key.Tab);
        app.Type("a");
        field.Committed += (_, _) =>
        {
            button.Focus();
            button.IsVisible = false;
        };
        app.Run(() =>
        {
            field.IsVisible = false;
            app.Window.HandleInput(app.OnlyView(), new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.S });
        });
        Assert.IsTrue(box.IsFocused);
        Assert.DoesNotContain("KeyDown S", app.Inspector.Changes.ToString());
    }
}
