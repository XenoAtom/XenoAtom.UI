// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;
using static XenoAtom.UI.Tests.DocumentEditorTests;

namespace XenoAtom.UI.Tests;

/// <summary>The cases of <see cref="TextInputMethodTests"/> in an editor of a document.</summary>
[TestClass]
public sealed class DocumentEditorInputMethodTests
{
    [TestMethod]
    public void TextInWork_TakesThePlaceOfTheSelection_WhichComesBack()
    {
        var editor = new CodeEditor(new TextDocument("one two\nthree"));
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(0, 7));
        Compose(app, "に", 1);
        Assert.AreEqual("に\nthree", GetShownText(editor));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        Assert.AreEqual("one two\nthree", GetShownText(editor));
        Assert.AreEqual((0, 7), (editor.MainCaret.Start, editor.MainCaret.End));
        Assert.IsFalse(editor.Document.IsModified);
        Assert.IsFalse(editor.Document.CanUndo || editor.Document.CanRedo);
        Compose(app, "にほん", 3);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日本" });
        Assert.AreEqual("日本\nthree", editor.Document.ToString());
        app.Run(() => editor.Document.Undo());
        Assert.AreEqual("one two\nthree", GetShownText(editor), "The whole result is one step.");
    }

    [TestMethod]
    public void TextInWork_WithoutAResult_KeepsWhatWasUndone()
    {
        var editor = new CodeEditor(new TextDocument("abc"));
        using var app = Start(editor);
        app.PressKey(Key.End);
        app.Type("d");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.Run(() => editor.SelectRange(0, 1));
        Compose(app, "に", 1);
        Assert.IsFalse(editor.Document.CanRedo, "It is about another text.");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("abcd", editor.Document.ToString());

        app.PressKey(Key.Z, KeyModifiers.Control);
        app.Run(() => editor.SelectRange(0, 1));
        Compose(app, "に", 1);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "二" });
        Assert.IsFalse(editor.Document.CanRedo, "The result is another change.");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("二bc", editor.Document.ToString());
    }

    /// <summary>What was selected is away only while the text in work is there.</summary>
    [TestMethod]
    public void TextInWork_GivesTheSelectionBack_WhenTheEditorGetsAnotherDocument()
    {
        var (first, second) = (new TextDocument("one two\nthree"), new TextDocument("four"));
        var editor = new CodeEditor(first);
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(0, 7));
        Compose(app, "に", 1);
        Assert.AreEqual("\nthree", first.ToString());
        app.Run(() => editor.Document = second);
        app.Turn();
        Assert.AreEqual("one two\nthree", first.ToString());
        Assert.IsFalse(first.IsModified || first.CanUndo || first.CanRedo);
        Assert.AreEqual("four", GetShownText(editor));
        Assert.IsFalse(second.IsModified);
    }

    [TestMethod]
    public void TextInWork_GivesTheSelectionBack_WhenATextBesideTheEditorShowsTheDocumentToo()
    {
        var first = new TextDocument("one two\nthree");
        var editor = new CodeEditor(first);
        using var app = Start(new VStack(new TextBlock(() => string.Create(CultureInfo.InvariantCulture, $"{first.Length} {editor.CaretCount} {editor.MainCaret.Position}")), editor));
        app.Run(() => editor.SelectRange(0, 7));
        Compose(app, "に", 1);
        app.Run(() => editor.Document = new TextDocument("four"));
        app.Turn();
        Assert.AreEqual("one two\nthree", first.ToString());
        Assert.IsFalse(first.IsModified || first.CanUndo || first.CanRedo);
    }

    [TestMethod]
    public void TextInWork_LeavesTheDocumentAsItWas_WhenAnotherOneComes()
    {
        var first = new TextDocument("before");
        var editor = new CodeEditor(first);
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(0, 3));
        Compose(app, "に", 1);
        app.Run(() => editor.Document = new TextDocument("other"));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Cancel });
        Assert.AreEqual("other", GetShownText(editor));
        Assert.AreEqual(("before", false, false), (first.ToString(), first.CanUndo, first.CanRedo));
    }

    [TestMethod]
    public void NoKey_ReachesTheEditor_DuringTheTextInWork()
    {
        var editor = new CodeEditor(new TextDocument("ab\ncd"));
        using var app = Start(editor);
        app.PressKey(Key.End);
        Compose(app, "か", 1);
        foreach (var key in new[] { Key.Enter, Key.Backspace, Key.Down, Key.Escape, Key.Tab })
        {
            app.PressKey(key);
        }

        Assert.AreEqual("abか\ncd", GetShownText(editor));
        Assert.AreEqual("ab\ncd", editor.Document.ToString());
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "蚊" });
        Assert.AreEqual("ab蚊\ncd", editor.Document.ToString());
    }

    [TestMethod]
    [DataRow("focus")]
    [DataRow("window")]
    [DataRow("disabled")]
    [DataRow("hidden")]
    [DataRow("read-only")]
    [DataRow("removed")]
    [DataRow("press")]
    [DataRow("select")]
    [DataRow("document")]
    [DataRow("undo")]
    public void TextInWork_EndsWithoutAResult(string reason)
    {
        var (editor, next) = (new CodeEditor(new TextDocument("ab")), new TextBox());
        var root = new VStack(editor, next);
        using var app = Start(root);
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
                app.Run(() => editor.IsEnabled = false);
                break;
            case "hidden":
                app.Run(() => editor.IsVisible = false);
                break;
            case "read-only":
                app.Run(() => editor.IsReadOnly = true);
                break;
            case "removed":
                app.Run(() => root.Remove(editor));
                break;
            case "select":
                app.Run(editor.SelectAll);
                break;
            case "document":
                app.Run(() => editor.Document = new TextDocument("ab"));
                break;
            case "undo":
                app.Run(() => editor.Edit([new TextEdit(0, 0, "x")]));
                app.Run(() => editor.Document.Undo());
                break;
            default:
                app.MovePointer(GetPoint(editor, 0, 1));
                app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = GetPoint(editor, 0, 1), Button = PointerButton.Left });
                break;
        }

        Assert.AreEqual("ab", editor.Document.ToString());
        if (reason is not ("removed" or "hidden"))
        {
            Assert.AreEqual("ab", GetShownText(editor));
        }

        Assert.AreNotEqual(session, app.OnlyView().TextSession);
    }

    [TestMethod]
    public void TextInWork_IsSeenOnlyAtTheMainCaret_AndTheResultGoesToAll()
    {
        var editor = new CodeEditor(new TextDocument("a\nb\nc"));
        using var app = Start(editor);
        app.Run(() => editor.Select([new EditorCaret(1), new EditorCaret(3), new EditorCaret(5)], 1));
        Compose(app, "か", 1);
        Assert.AreEqual("a\nbか\nc", GetShownText(editor));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "蚊" });
        Assert.AreEqual("a蚊\nb蚊\nc蚊", editor.Document.ToString());
        Assert.AreEqual(3, editor.CaretCount);
        app.Run(() => editor.Document.Undo());
        Assert.AreEqual("a\nb\nc", editor.Document.ToString());
    }

    [TestMethod]
    public void Request_FollowsTheCaretAndTheView()
    {
        var editor = new CodeEditor(new TextDocument(MakeLines(500)));
        using var app = Start(editor);
        var first = app.TextInput!.Value;
        app.PressKey(Key.Down);
        var second = app.TextInput!.Value;
        Assert.AreEqual(first.Area.Top + editor.Lines.RowHeight, second.Area.Top, .01);
        app.PressKey(Key.Right);
        Assert.IsGreaterThan(second.Caret, app.TextInput!.Value.Caret);

        // The list of candidates goes with the text.
        app.Run(() => editor.ScrollPart.ScrollBy(0, 10, Motion.None));
        Assert.AreEqual(second.Area.Top - 10, app.TextInput!.Value.Area.Top, .01);
        app.Run(() => editor.GoTo(400));
        Assert.IsTrue(app.TextInput!.Value.Area.Bottom <= 300 && app.TextInput!.Value.Area.Top >= 0);
    }

    [TestMethod]
    public void Request_HasTheTextAround()
    {
        var editor = new CodeEditor(new TextDocument(new string('a', 100) + "|" + new string('b', 100)));
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(100, 101));
        var request = app.TextInput!.Value;
        Assert.AreEqual(new string('a', 64) + "|" + new string('b', 64), request.TextAround);
        Assert.AreEqual((64, 1), (request.SelectionStart, request.SelectionLength));
    }

    [TestMethod]
    [DataRow("abcd", 4, 2, 0, "ab")]
    [DataRow("abcd", 2, 1, 1, "ad")]
    [DataRow("abcd", 2, 9, 9, "")]
    [DataRow("a😀b", 3, 1, 0, "ab", DisplayName = "Never a half of a character")]
    [DataRow("a😀b", 1, 0, 1, "ab", DisplayName = "Never a half of the next character")]
    public void Delete_RemovesTextAroundTheCaret(string text, int caret, int before, int after, string expected)
    {
        var editor = new CodeEditor(new TextDocument(text));
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(caret, caret));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Delete, DeleteBefore = before, DeleteAfter = after });
        Assert.AreEqual(expected, editor.Document.ToString());
        app.Run(() => editor.Document.Undo());
        Assert.AreEqual(text, editor.Document.ToString());
    }

    [TestMethod]
    public void WhatDoesNotFitTheText_DoesNotFail()
    {
        var editor = new CodeEditor(new TextDocument("😀b"));
        using var app = Start(editor);
        app.PressKey(Key.Right);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "a", Caret = 9, Parts = [new(0, 9, true)] });
        Assert.AreEqual("😀ab", GetShownText(editor));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "今日は", Caret = -1, Parts = [new(0, 2, true), new(2, 1, false)] });
        Assert.AreEqual("😀今日はb", GetShownText(editor));
        Assert.IsNotNull(app.TextInput, "The list of candidates needs a place, also without a caret.");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "a\nb\r", Caret = 1 });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "x\ny" });
        Assert.AreEqual(2, editor.Document.LineCount);
        DocumentEditorViewTests.AssertView(editor);
    }

    private static void Compose(TestApplication app, string text, int caret) => app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = text, Caret = caret });
}
