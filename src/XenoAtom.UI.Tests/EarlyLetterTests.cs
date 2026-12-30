// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Letters that come with their key, because the window system was not told yet that a field takes text.</summary>
[TestClass]
public sealed class EarlyLetterTests
{
    [TestMethod]
    public void LettersAfterTheKeyThatMovesTheKeyboard_ReachTheField_InOrder()
    {
        var box = new TextBox();
        using var app = Start(new VStack(new Button("First"), box), Key.F, () => box.Focus());
        Type(app, (Key.F, 'f'), (Key.C, 'c'), (Key.E, 'E'), (Key.None, 'é'), (Key.Backspace, '\0'), (Key.D, 'd'));
        Assert.AreEqual("cEd", box.Text);
    }

    [TestMethod]
    public void TheKeyThatMovesTheKeyboard_WritesNothing_AlsoWhenNobodyHasHandledIt()
    {
        var box = new TextBox();
        using var app = TestApplication.Show(new VStack(new Button("First"), box));
        app.Activate();
        app.Window.OnKeyDown((_, ref _) => box.Focus());
        Type(app, (Key.F, 'f'));
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual("", box.Text);
        Type(app, (Key.C, 'c'));
        Assert.AreEqual("c", box.Text);
    }

    [TestMethod]
    public void AKeyThatDoesSomethingElse_WritesNothing()
    {
        var box = new TextBox();
        using var app = TestApplication.Show(box);
        app.Activate();
        box.Focus();
        box.OnPreviewKeyDown((_, ref e) => e.IsHandled = e.Key == Key.X);
        Type(app, (Key.X, 'x'), (Key.Y, 'y'));
        Assert.AreEqual("y", box.Text);
    }

    [TestMethod]
    public void WhoTakesNoText_GetsNone()
    {
        var pad = new Pad();
        using var app = TestApplication.Show(pad);
        app.Activate();
        pad.Focus();
        Type(app, (Key.C, 'c'));
        Assert.AreEqual((1, 0), (pad.Keys, pad.Texts));
    }

    [TestMethod]
    public void LettersForWhatHasJustOpened_WaitForItsContent()
    {
        // The content of the popup is a structure, which is there only after a frame.
        var box = new TextBox();
        var popup = new Popup(new If(true, () => box)) { TakesKeyboard = true };
        var button = new Button("Open");
        var other = new TextBox();
        using var app = Start(new VStack(other, button), Key.F, () => popup.Open(button));
        Type(app, (Key.F, 'f'), (Key.C, 'c'), (Key.E, 'e'));
        Assert.AreEqual(("ce", ""), (box.Text, other.Text));
    }

    [TestMethod]
    public void ATextInWork_IsNotEndedByAKey()
    {
        var box = new TextBox();
        using var app = TestApplication.Show(box);
        app.Activate();
        box.Focus();
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "に", Caret = 1 });
        Type(app, (Key.N, 'n'));
        Assert.IsTrue(box.Editor.IsComposing);
        Assert.AreEqual("", box.Text);
    }

    private static TestApplication Start(Visual content, Key key, Action action)
    {
        var app = TestApplication.Show(content);
        app.Activate();
        app.Window.OnKeyDown((_, ref e) =>
        {
            if (e.Key == key)
            {
                e.IsHandled = true;
                action();
            }
        });
        return app;
    }

    /// <summary>All keys come before the app has looked at the first one.</summary>
    private static void Type(TestApplication app, params (Key Key, char Character)[] keys)
    {
        app.Run(() =>
        {
            foreach (var (key, character) in keys)
            {
                var input = new InputEvent { Kind = InputEventKind.KeyDown, Key = key, MissedCharacter = new Rune(character), Time = ApplicationInfo.GetTime(app.Window.Application!.TimeProvider) };
                app.Window.HandleInput(app.Window.View!, input);
                app.Window.HandleInput(app.Window.View!, input with { Kind = InputEventKind.KeyUp, MissedCharacter = default });
            }
        });
    }

    private sealed class Pad : Visual
    {
        public int Keys { get; private set; }

        public int Texts { get; private set; }

        protected internal override bool IsFocusable => true;

        protected internal override void OnKeyDown(ref KeyEvent e) => Keys++;

        protected internal override void OnTextInput(in TextInputEvent e) => Texts++;
    }
}
