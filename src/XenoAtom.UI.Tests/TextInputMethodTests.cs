// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A text in work of an input method: what is seen, what the document gets, and how it ends.</summary>
[TestClass]
public sealed class TextInputMethodTests
{
    [TestMethod]
    public void TextInWork_StandsInTheLine_AndNotInTheDocument()
    {
        var box = new TextBox().Text("one two");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        Compose(app, "に", 1);
        Assert.AreEqual("one two", box.Text);
        Assert.AreEqual("に", box.Editor.Layout.Text.ToString());

        // It stands in the place of the selection, which comes back when nothing was chosen.
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        Assert.AreEqual("one two", box.Editor.Layout.Text.ToString());
        Assert.AreEqual((0, 7), (box.Editor.Selection.Start, box.Editor.Selection.End));
        app.PressKey(Key.End);
        Compose(app, "にほん", 3);
        Assert.AreEqual("one twoにほん", box.Editor.Layout.Text.ToString());
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日本" });
        Assert.AreEqual("one two日本", box.Text);

        // The whole result is one step.
        app.Run(() => box.Editor.Undo());
        Assert.AreEqual("one two", box.Editor.Layout.Text.ToString());
    }

    [TestMethod]
    public void AnEmptyResult_DeletesNothing()
    {
        var box = new TextBox().Text("one two");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        Compose(app, "に", 1);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "" });
        Assert.AreEqual("one two", box.Text);
        Assert.AreEqual((0, 7), (box.Editor.Selection.Start, box.Editor.Selection.End));
    }

    /// <summary>Otherwise the result would take the place of the whole text.</summary>
    [TestMethod]
    public void SelectAllOfTheApp_EndsTheTextInWork()
    {
        var box = new TextBox().Text("ab");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        Compose(app, "か", 1);
        app.Run(box.SelectAll);
        Assert.IsFalse(box.Editor.IsComposing);
        Assert.AreEqual("Aab|", TextFieldKeyTests.Write(box));
        Assert.AreEqual("ab", box.Text);
    }

    [TestMethod]
    public void NoKey_ReachesACommandOrTheField_DuringTheTextInWork()
    {
        var (runs, commits, previews) = (0, 0, 0);
        var box = new TextBox().Text("ab").OnCommitted(_ => commits++);
        var next = new Button("Next");
        var root = new VStack(box, next).OnPreviewKeyDown((_, ref _) => previews++);
        root.Commands.Add(new Command("Save", () => runs++) { Gesture = KeyGesture.Primary(Key.S) });
        using var app = TextFieldTests.Start(root);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        Compose(app, "か", 1);
        previews = 0;
        app.PressKey(Key.S, KeyModifiers.Control);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Escape);
        app.PressKey(Key.Tab);
        Assert.AreEqual((0, 0, 0), (runs, commits, previews));
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual("abか", box.Editor.Layout.Text.ToString());
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "蚊" });
        Assert.AreEqual("ab蚊", box.Text);
        app.PressKey(Key.S, KeyModifiers.Control);
        app.PressKey(Key.Enter);
        Assert.AreEqual((1, 1), (runs, commits));
    }

    [TestMethod]
    [DataRow("focus")]
    [DataRow("window")]
    [DataRow("disabled")]
    [DataRow("hidden")]
    [DataRow("read-only")]
    [DataRow("removed")]
    [DataRow("press")]
    public void TextInWork_EndsWithoutAResult(string reason)
    {
        var (box, next) = (new TextBox().Text("ab"), new TextBox());
        var root = new VStack(box, next);
        using var app = TextFieldTests.Start(root);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        Compose(app, "か", 1);
        var session = app.OnlyView().TextSession;
        switch (reason)
        {
            case "focus":
                app.Run(() => next.Focus());
                break;
            case "window":
                app.ChangeState(WindowState.None);
                break;
            case "disabled":
                app.Run(() => box.IsEnabled = false);
                break;
            case "hidden":
                app.Run(() => box.IsVisible = false);
                break;
            case "read-only":
                app.Run(() => box.IsReadOnly = true);
                break;
            case "removed":
                app.Run(() => root.Remove(box));
                break;
            default:
                app.MovePointer(new PointF64(20, 15));
                app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(20, 15), Button = PointerButton.Left });
                break;
        }

        Assert.IsFalse(box.Editor.IsComposing);
        Assert.AreEqual("ab", box.Text);
        Assert.AreNotEqual(session, app.OnlyView().TextSession);
    }

    [TestMethod]
    public void OldResult_IsForNobody_AndALetterAfterTabIsForTheNextField()
    {
        var (box, next) = (new TextBox(), new TextBox());
        using var app = TextFieldTests.Start(new VStack(box, next));
        app.PressKey(Key.Tab);
        Compose(app, "か", 1);
        var window = app.OnlyView().Window;
        var session = app.OnlyView().TextSession;
        app.Run(() =>
        {
            next.Focus();
            window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "かき", Caret = 2 }, session);
            window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "柿" }, session);

            // The composition has ended, so this is a letter from the keyboard.
            window.HandleInput(app.OnlyView(), new InputEvent { Kind = InputEventKind.KeyDown, Key = Key.X });
            window.HandleText(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "x" }, session);
        });
        Assert.AreEqual(("", "x"), (box.Text, next.Text));
        Assert.IsFalse(next.Editor.IsComposing);
    }

    [TestMethod]
    public void TextInWork_ShowsItsPartsAndItsCaret()
    {
        var box = new TextBox().Text("😀b");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        app.PressKey(Key.Left);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "今日は", Caret = 0, SelectionLength = 2, Parts = [new(0, 2, true), new(2, 1, false)] });
        Assert.AreEqual((new TextRange(2, 4), true), box.Editor.GetPart(0));
        Assert.AreEqual((new TextRange(4, 5), false), box.Editor.GetPart(1));
        Assert.AreEqual(2, box.Editor.SeenCaret!.Value.Index);

        // An input method can hide the caret. The list of candidates still needs a place.
        Compose(app, "今日は", -1);
        Assert.IsNull(box.Editor.SeenCaret);
        Assert.IsNotNull(app.TextInput);

        // What does not fit the text comes from outside, and must not fail in a frame.
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "a", Caret = 9, Parts = [new(0, 9, true)] });
        Assert.AreEqual(3, box.Editor.SeenCaret!.Value.Index);
        Assert.AreEqual(0, box.Editor.PartCount);
    }

    [TestMethod]
    public void Request_FollowsTheCaret()
    {
        var box = new TextBox().Width(100);
        var place = new VStack(box) { Margin = new InsetsF64(10, 20, 0, 0) };
        using var app = TextFieldTests.Start(place);
        app.PressKey(Key.Tab);
        var first = app.TextInput!.Value;
        Assert.AreEqual(TextInputKind.Text, first.Kind);
        app.Type("abc");
        var second = app.TextInput!.Value;
        Assert.AreEqual(first.Area, second.Area);
        Assert.IsGreaterThan(first.Caret, second.Caret);

        // The caret stays in the field when the text is longer.
        app.Type("a long text that does not have room");
        Assert.IsLessThanOrEqualTo(second.Area.Width, app.TextInput!.Value.Caret);
        app.Run(() => place.Margin = new InsetsF64(30, 20, 0, 0));
        Assert.AreEqual(second.Area.Left + 20, app.TextInput!.Value.Area.Left);
    }

    [TestMethod]
    public void Request_HasTheTextAround_OnlyForAPlatformThatCanUseIt()
    {
        var box = new TextBox().Text(new string('a', 100) + "|" + new string('b', 100));
        using (var app = TextFieldTests.Start(box))
        {
            app.Run(() => box.Focus());
            app.Run(() => box.Editor.Select(100, new Drawing.Text.TextPosition(101)));
            app.Run(() => box.IsReadOnly = true);
            app.Run(() => box.IsReadOnly = false);
            var request = app.TextInput!.Value;
            Assert.AreEqual(new string('a', 64) + "|" + new string('b', 64), request.TextAround);
            Assert.AreEqual((64, 1), (request.SelectionStart, request.SelectionLength));
        }

        box = new TextBox().Text("abc");
        using (var app = TextFieldTests.Start(box, new TestOptions { Features = PlatformFeatures.TextInput | PlatformFeatures.SeveralWindows }))
        {
            app.PressKey(Key.Tab);
            Assert.IsNull(app.TextInput!.Value.TextAround);
        }
    }

    [TestMethod]
    [DataRow("abcd", 4, 2, 0, "ab")]
    [DataRow("abcd", 2, 1, 1, "ad")]
    [DataRow("abcd", 2, 9, 9, "")]
    [DataRow("a😀b", 3, 1, 0, "ab", DisplayName = "Never a half of a character")]
    [DataRow("a😀b", 1, 0, 1, "ab", DisplayName = "Never a half of the next character")]
    public void Delete_RemovesTextAroundTheCaret(string text, int caret, int before, int after, string expected)
    {
        var box = new TextBox().Text(text);
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Run(() => box.Editor.Select(caret, new Drawing.Text.TextPosition(caret)));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Delete, DeleteBefore = before, DeleteAfter = after });
        Assert.AreEqual(expected, box.Text);
        app.Run(() => box.Editor.Undo());
        Assert.AreEqual(text, box.Editor.Text.ToString());
    }

    [TestMethod]
    public void Delete_KeepsWhatIsSelected()
    {
        var box = new TextBox().Text("abcdef");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Run(() => box.Editor.Select(2, new Drawing.Text.TextPosition(4)));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Delete, DeleteBefore = 1, DeleteAfter = 1 });
        Assert.AreEqual("acdf", box.Text);
        Assert.AreEqual((1, 3), (box.Editor.Selection.Start, box.Editor.Selection.End));
    }

    [TestMethod]
    public void Secret_IsNotTold()
    {
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Type("ab😀");
        Compose(app, "か", 1);
        var request = app.TextInput!.Value;
        Assert.AreEqual((TextInputKind.Secret, (string?)null, 0, 0), (request.Kind, request.TextAround, request.SelectionStart, request.SelectionLength));

        // Not even the text in work is seen.
        Assert.AreEqual("••••", box.Editor.Layout.Text.ToString());
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "蚊" });
        Assert.AreEqual(5, box.Length);
        Assert.AreEqual("ab😀蚊", box.Use(static characters => characters.ToString()));
    }

    private static void Compose(TestApplication app, string text, int caret) => app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = text, Caret = caret });
}

/// <summary>Short ways for the tests of text.</summary>
internal static class TextTestExtensions
{
    /// <summary>Gets what connects the only window with the platform.</summary>
    public static WindowView OnlyView(this TestApplication app) => app.Application.Windows[0].View!;

    /// <summary>Gets where the caret is, from the left edge of the text.</summary>
    public static double GetCaretInView(this TextField box) => box.View.GetCaretLine().Caret;
}
