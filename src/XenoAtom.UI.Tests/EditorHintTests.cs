// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What an editor says about the word at the pointer.</summary>
[TestClass]
public sealed class EditorHintTests
{
    private const string Text = "one two\nthree four\nfive";

    [TestMethod]
    public void TheHint_ComesWhenThePointerRests_AndGoesWithIt()
    {
        var editor = Create();
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        MoveTo(app, editor, 1, 7);
        Assert.IsFalse(editor.HasHint);
        Rest(app);
        Assert.IsTrue(editor.HasHint);
        Assert.IsTrue(app.Exists(Role.Tooltip, "Not known"));

        // In the same word it stays, and in another one it goes.
        MoveTo(app, editor, 1, 9);
        Assert.IsTrue(editor.HasHint);
        MoveTo(app, editor, 1, 1);
        Assert.IsFalse(editor.HasHint);
        Rest(app);
        Assert.IsFalse(editor.HasHint, "There is nothing to say.");

        MoveTo(app, editor, 1, 7);
        Rest(app);
        app.PressKey(Key.Right);
        Assert.IsFalse(editor.HasHint, "It is in the way of who writes.");
    }

    [TestMethod]
    public void TheSignOfALine_SaysTheSame()
    {
        var editor = Create();
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        app.MovePointer(new PointF64(editor.Margins[0].GetPositionInWindow().X + 8, DocumentEditorTests.GetPoint(editor, 1, 0).Y));
        Rest(app);
        Assert.IsTrue(app.Exists(Role.Tooltip, "Not known"));
    }

    [TestMethod]
    public void F8_ShowsWhatIsWrong()
    {
        var editor = Create();
        using var app = DocumentEditorTests.Start(editor);
        app.PressKey(Key.F8);
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Tooltip, "Not known"));
        app.PressKey(Key.Down);
        app.Turn();
        Assert.IsFalse(editor.HasHint);
    }

    [TestMethod]
    public void TheApp_AddsWhatItKnows_WhenItKnowsIt()
    {
        var answers = new List<(int Position, TaskCompletionSource<Visual?> Answer, CancellationToken Token)>();
        var editor = Create();
        editor.HintSource = (position, token) =>
        {
            answers.Add((position, new TaskCompletionSource<Visual?>(), token));
            return new ValueTask<Visual?>(answers[^1].Answer.Task);
        };
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        MoveTo(app, editor, 1, 7);
        Rest(app);
        Assert.AreEqual(14, answers.Single().Position, "It is where the word begins.");
        Assert.IsTrue(app.Exists(Role.Tooltip, "Not known"));
        app.Run(() => answers[0].Answer.SetResult(new TextBlock("A number")));
        app.WaitUntil(() => app.Exists(Role.Tooltip, "Not known A number"));

        // An answer that nobody waits for is not shown.
        MoveTo(app, editor, 0, 1);
        Rest(app);
        MoveTo(app, editor, 0, 5);
        Assert.IsTrue(answers[1].Token.IsCancellationRequested);
        app.Run(() => answers[1].Answer.SetResult(new TextBlock("Too late")));
        app.Turn();
        Assert.IsFalse(editor.HasHint);

        // Without a note, the answer opens it.
        Rest(app);
        Assert.IsFalse(editor.HasHint);
        app.Run(() => answers[2].Answer.SetResult(new TextBlock("Another one")));
        app.WaitUntil(() => editor.HasHint);
        app.Run(() => editor.Document.Insert(0, "x"));
        app.Turn();
        Assert.IsFalse(editor.HasHint, "The text is another one.");
    }

    /// <summary>The text for which somebody has asked is not there any more, and the new one can be shorter.</summary>
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public void TheHint_GoesWithTheDocument(bool isOther, bool isAsked)
    {
        var answers = new List<TaskCompletionSource<Visual?>>();
        var editor = Create();
        editor.HintSource = (_, _) =>
        {
            answers.Add(new TaskCompletionSource<Visual?>());
            return new ValueTask<Visual?>(answers[^1].Task);
        };
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        MoveTo(app, editor, 0, 5);
        if (isAsked)
        {
            Rest(app);
            Assert.HasCount(1, answers);
        }

        app.Run(() =>
        {
            if (isOther)
            {
                editor.Document = new TextDocument("h");
            }
            else
            {
                editor.Document.Load(new TextContent(new TextSnapshot("h"), default));
            }

            if (isAsked)
            {
                // It comes before the next frame.
                answers[0].SetResult(new TextBlock("Too late"));
            }
        });
        Rest(app);
        Assert.IsFalse(editor.HasHint);
        Assert.HasCount(isAsked ? 1 : 0, answers);
    }

    private static CodeEditor Create()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        editor.SetNotes("compiler", [new EditorNote(14, 4, EditorNoteKind.Error) { Text = "Not known" }]);
        return editor;
    }

    private static void MoveTo(TestApplication app, CodeEditor editor, int line, int column)
    {
        app.MovePointer(DocumentEditorTests.GetPoint(editor, line, column) + new SizeF64(2, 0));
        app.Turn();
    }

    private static void Rest(TestApplication app)
    {
        app.Advance(TimeSpan.FromMilliseconds(300));
        app.Turn();
    }
}
