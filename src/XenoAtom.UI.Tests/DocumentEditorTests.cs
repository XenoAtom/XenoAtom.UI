// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What somebody does in an editor of a document, with keys, letters and the pointer.</summary>
[TestClass]
public sealed class DocumentEditorTests
{
    private static readonly SizeF64 s_size = new(500, 300);

    [TestMethod]
    public void ALineBreak_InThePlaceOfASpaceBeforeTheCaret_ChangesItsLine()
    {
        var editor = new CodeEditor(new TextDocument("one two three"));
        using var app = Start(editor);
        app.Run(() => editor.GoTo(1, 9));
        app.Run(() => editor.Document.Replace(3, 1, "\n"));
        app.Turn();
        Assert.AreEqual((8, 2, 5), (editor.MainCaret.Position, editor.Line, editor.Column));
        app.Run(() => editor.Document.Undo());
        app.Turn();
        Assert.AreEqual((1, 9), (editor.Line, editor.Column));
    }

    [TestMethod]
    public void Letters_GoToTheCaret_AndAreOneStep()
    {
        var editor = new CodeEditor(new TextDocument("one\ntwo"));
        using var app = Start(editor);
        app.PressKey(Key.Down);
        app.PressKey(Key.End);
        app.Type("ab😀");
        Assert.AreEqual("one\ntwoab😀", editor.Document.ToString());
        Assert.AreEqual((2, 8), (editor.Line, editor.Column));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("one\ntwo", editor.Document.ToString());
        Assert.AreEqual(new EditorCaret(7), editor.MainCaret);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("one\ntwoab😀", editor.Document.ToString());
    }

    [TestMethod]
    public void AReplacedSelection_ComesBackSelected()
    {
        var editor = new CodeEditor(new TextDocument("one two three"));
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(7, 4));
        app.Type("2nd");
        Assert.AreEqual("one 2nd three", editor.Document.ToString());
        while (editor.Document.CanUndo)
        {
            app.PressKey(Key.Z, KeyModifiers.Control);
        }

        Assert.AreEqual(("one two three", new EditorCaret(7, 4)), (editor.Document.ToString(), editor.MainCaret));
        while (editor.Document.CanRedo)
        {
            app.PressKey(Key.Y, KeyModifiers.Control);
        }

        Assert.AreEqual(("one 2nd three", new EditorCaret(7)), (editor.Document.ToString(), editor.MainCaret));
    }

    [TestMethod]
    public void Enter_WritesTheLineBreakOfTheDocument()
    {
        var editor = new CodeEditor(new TextDocument("one\r\ntwo"));
        using var app = Start(editor);
        app.PressKey(Key.End);
        app.PressKey(Key.Enter);
        app.Type("x");
        Assert.AreEqual("one\r\nx\r\ntwo", editor.Document.ToString());
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("one\r\ntwo", editor.Document.ToString());
        app.PressKey(Key.Delete);
        Assert.AreEqual("onetwo", editor.Document.ToString());
    }

    [TestMethod]
    public void Home_GoesToTheFirstLetter_AndThenToTheStart()
    {
        var editor = new CodeEditor(new TextDocument("    one two"));
        using var app = Start(editor);
        app.PressKey(Key.End);
        app.PressKey(Key.Home);
        Assert.AreEqual(4, editor.MainCaret.Position);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, editor.MainCaret.Position);
        app.PressKey(Key.Home);
        Assert.AreEqual(4, editor.MainCaret.Position);
        app.PressKey(Key.End, KeyModifiers.Shift);
        Assert.AreEqual("one two", editor.GetSelectedText());
    }

    [TestMethod]
    public void UpAndDown_KeepTheColumn()
    {
        var editor = new CodeEditor(new TextDocument("0123456789\n01\n\n0123456789"));
        using var app = Start(editor);
        for (var i = 0; i < 7; i++)
        {
            app.PressKey(Key.Right);
        }

        app.PressKey(Key.Down);
        Assert.AreEqual((2, 3), (editor.Line, editor.Column));
        app.PressKey(Key.Down);
        Assert.AreEqual((3, 1), (editor.Line, editor.Column));
        app.PressKey(Key.Down);
        Assert.AreEqual((4, 8), (editor.Line, editor.Column));
        app.PressKey(Key.Down);
        Assert.AreEqual((4, 11), (editor.Line, editor.Column));
        app.PressKey(Key.Home, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual(new EditorCaret(25, 0), editor.MainCaret);
    }

    [TestMethod]
    public void Pages_KeepTheCaretAtItsPlaceInTheView()
    {
        var editor = new CodeEditor(new TextDocument(MakeLines(1000)));
        using var app = Start(editor);
        app.PressKey(Key.Down);
        app.PressKey(Key.PageDown);
        var (line, offset) = (editor.Line, editor.ScrollPart.Offset.Y);
        Assert.IsGreaterThan(10, line);
        Assert.IsGreaterThan(100, offset);
        app.PressKey(Key.PageDown);
        Assert.AreEqual(line - 2, editor.Line - line);
        Assert.AreEqual(2 * offset, editor.ScrollPart.Offset.Y, .01);
        app.PressKey(Key.PageUp);
        app.PressKey(Key.PageUp);
        Assert.AreEqual((2, 0d), (editor.Line, editor.ScrollPart.Offset.Y));
    }

    [TestMethod]
    public void Pointer_SelectsLettersWordsAndLines()
    {
        var editor = new CodeEditor(new TextDocument("first line\nsecond_word here\nthird"));
        using var app = Start(editor);
        Click(app, editor, line: 1, column: 3);
        Assert.AreEqual((2, 4), (editor.Line, editor.Column));
        Click(app, editor, 1, 3, count: 2);
        Assert.AreEqual("second_word", editor.GetSelectedText());
        Click(app, editor, 1, 3, count: 3);
        Assert.AreEqual("second_word here\n", editor.GetSelectedText());
        Click(app, editor, 0, 2);
        Click(app, editor, 1, 4, KeyModifiers.Shift);
        Assert.AreEqual(new EditorCaret(2, 15), editor.MainCaret);
    }

    [TestMethod]
    public void DragOfADoubleClick_SelectsWholeWords_OnBothWays()
    {
        var editor = new CodeEditor(new TextDocument("one two three four"));
        using var app = Start(editor);
        var (two, four, one) = (GetPoint(editor, 0, 5), GetPoint(editor, 0, 16), GetPoint(editor, 0, 1));
        Press(app, two);
        Release(app, two);
        Press(app, two);
        app.MovePointer(four);
        Assert.AreEqual("two three four", editor.GetSelectedText());
        app.MovePointer(one);
        Assert.AreEqual("one two", editor.GetSelectedText());
        Assert.AreEqual(0, editor.MainCaret.Position);
        Release(app, one);
    }

    [TestMethod]
    public void DragBeyondTheEdge_GoesOnWhileThePointerRests()
    {
        var editor = new CodeEditor(new TextDocument(MakeLines(1000)));
        using var app = Start(editor);
        Press(app, GetPoint(editor, 2, 0));
        app.MovePointer(new PointF64(100, s_size.Height + 10));
        var first = editor.Line;
        for (var i = 0; i < 20; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(40));
        }

        var near = editor.Line - first;
        Assert.IsGreaterThanOrEqualTo(15, near);
        app.MovePointer(new PointF64(100, s_size.Height + 400));
        first = editor.Line;
        for (var i = 0; i < 20; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(40));
        }

        Assert.IsGreaterThan(3 * near, editor.Line - first, "It is faster farther away.");
        Assert.AreEqual(editor.Document.GetLine(2).Start, editor.MainCaret.Anchor);
        var last = editor.Line;
        Release(app, new PointF64(100, s_size.Height + 400));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(last, editor.Line);
    }

    [TestMethod]
    public void AltClick_AddsACaret_AndTakesItAway()
    {
        var editor = new CodeEditor(new TextDocument("aa\nbb\ncc"));
        using var app = Start(editor);
        Click(app, editor, 0, 1);
        Click(app, editor, 1, 1, KeyModifiers.Alt);
        Click(app, editor, 2, 1, KeyModifiers.Alt);
        Assert.AreEqual(3, editor.CaretCount);
        app.Type("x");
        Assert.AreEqual("axa\nbxb\ncxc", editor.Document.ToString());
        Click(app, editor, 1, 2, KeyModifiers.Alt);
        Assert.AreEqual(2, editor.CaretCount);
        app.Type("y");
        Assert.AreEqual("axya\nbxb\ncxyc", editor.Document.ToString());
        app.PressKey(Key.Escape);
        Assert.AreEqual(1, editor.CaretCount);
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("aa\nbb\ncc", editor.Document.ToString());
    }

    [TestMethod]
    public void Block_IsAPartOfEachLineThatReachesIt()
    {
        var editor = new CodeEditor(new TextDocument("012345\n01\n012345"));
        using var app = Start(editor);
        Click(app, editor, 0, 3);
        Press(app, GetPoint(editor, 1, 2), KeyModifiers.Shift | KeyModifiers.Alt);
        app.MovePointer(GetPoint(editor, 2, 5));
        Release(app, GetPoint(editor, 2, 5));
        Assert.AreEqual(2, editor.CaretCount);
        Assert.AreEqual("34\n34", editor.GetSelectedText());
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.AreEqual("0125\n01\n0125", editor.Document.ToString());
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("012345\n01\n012345", editor.Document.ToString(), "Each caret gets a line of its own.");
    }

    [TestMethod]
    public void Paste_CleansTheText_AndIsOneStep()
    {
        var editor = new CodeEditor(new TextDocument("a\r\nb"));
        using var app = Start(editor);
        app.System.Clipboard.SetTextAsync("1\n2\0\r3").GetAwaiter().GetResult();
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("1\r\n2\r\n3a\r\nb", editor.Document.ToString());
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("a\r\nb", editor.Document.ToString());
    }

    [TestMethod]
    public void ReadOnly_CanBeSelected_AndNotChanged()
    {
        var editor = new CodeEditor(new TextDocument("one two")) { IsReadOnly = true };
        using var app = Start(editor);
        Assert.IsNull(app.TextInput);
        app.PressKey(Key.Delete);
        app.PressKey(Key.Enter);
        app.PressKey(Key.Right, KeyModifiers.Shift | KeyModifiers.Control);
        Assert.AreEqual("one two", editor.Document.ToString());
        Assert.AreEqual("one ", editor.GetSelectedText());
        Assert.IsFalse(editor.Write("x"));
        app.Run(() => editor.Document.Replace(0, 3, "1"));
        Assert.AreEqual("1 two", editor.Document.ToString());
    }

    [TestMethod]
    public void InputMethod_WritesInTheText_WithoutChangingIt()
    {
        var editor = new CodeEditor(new TextDocument("ab"));
        using var app = Start(editor);
        app.PressKey(Key.Right);
        var before = app.TextInput!.Value;
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "にほ", Caret = 2 });
        Assert.AreEqual("ab", editor.Document.ToString());
        Assert.IsGreaterThan(before.Caret, app.TextInput!.Value.Caret);
        Assert.AreEqual("aにほb", GetShownText(editor));
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "日本" });
        Assert.AreEqual("a日本b", editor.Document.ToString());
        Assert.AreEqual("a日本b", GetShownText(editor));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("ab", editor.Document.ToString());
    }

    [TestMethod]
    public void Tool_ReadsAndWritesTheText()
    {
        var editor = new CodeEditor(new TextDocument("one\ntwo"));
        using var app = Start(editor);
        var node = app.Find(Role.TextBox);
        Assert.AreEqual("one\ntwo", node.Value);
        node.Fill("new\ntext");
        Assert.AreEqual("new\ntext", editor.Document.ToString());
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("one\ntwo", editor.Document.ToString());
    }

    [TestMethod]
    public void TwoEditors_ShowOneDocument_WithCaretsOfTheirOwn()
    {
        var document = new TextDocument("one\ntwo\nthree");
        var (first, second) = (new CodeEditor(document), new CodeEditor(document));
        using var app = Start(new HStack(first, second));
        app.Run(() => second.GoTo(3, 3));
        app.Run(() => first.Focus());
        app.PressKey(Key.Enter);
        app.Type("x");
        Assert.AreEqual((4, 3), (second.Line, second.Column));
        Assert.AreEqual("\nxone\ntwo\nthree", GetShownText(second));
        app.Run(() => second.Focus());
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("one\ntwo\nthree", GetShownText(first));
    }

    internal static TestApplication Start(Visual content) => Start(content, new TestOptions());

    internal static TestApplication Start(Visual content, TestOptions options)
    {
        var app = new TestApplication(() => new Window("Test") { Content = content }, options);
        app.Activate();
        app.Resize(s_size);
        app.PressKey(Key.Tab);
        return app;
    }

    internal static string MakeLines(int count) => string.Join('\n', Enumerable.Range(0, count).Select(static i => i.ToString("Line 0", CultureInfo.InvariantCulture)));

    /// <summary>Gets the text of the glyphs that are made.</summary>
    internal static string GetShownText(DocumentEditor editor)
    {
        var lines = new List<string>();
        foreach (var line in editor.Lines.Shown)
        {
            var text = "";
            foreach (var part in line.Parts)
            {
                text += part.Layout.Text.ToString();
            }

            lines.Add(text);
        }

        return string.Join('\n', lines);
    }

    internal static PointF64 GetPoint(DocumentEditor editor, int line, int column)
    {
        var caret = editor.Lines.GetCaret(new(editor.Document.GetLine(line).Start + column));
        var origin = editor.Surface.TextPart.GetPositionInWindow();
        var places = editor.Surface.Places;
        return new PointF64(origin.X + caret.Left - places.Origin.X + 1, origin.Y + caret.Center.Y - places.Origin.Y);
    }

    private static void Click(TestApplication app, DocumentEditor editor, int line, int column, KeyModifiers modifiers = KeyModifiers.None, int count = 1)
    {
        // Two clicks that do not belong together have some time between them.
        app.Advance(TimeSpan.FromSeconds(1));
        var point = GetPoint(editor, line, column);
        for (var i = 0; i < count; i++)
        {
            Press(app, point, modifiers);
            Release(app, point);
        }
    }

    internal static void Press(TestApplication app, PointF64 point, KeyModifiers modifiers = KeyModifiers.None)
    {
        app.MovePointer(point);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = point, Button = PointerButton.Left, Modifiers = modifiers, HeldButtons = PointerButtons.Left });
    }

    internal static void Release(TestApplication app, PointF64 point)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = point, Button = PointerButton.Left });
}
