// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The list of an editor with what can stand at the caret.</summary>
[TestClass]
public sealed class EditorCompletionTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;

    [TestMethod]
    public void TheFirstLetter_OpensTheList_AndTheNextOnesFilterIt()
    {
        var (app, editor, completer) = Start("");
        using var _ = app;
        app.Type("c");
        Assert.AreEqual("Clear Contains Count RemoveAccount", GetShown(app, editor));
        app.Type("o");
        Assert.AreEqual("Contains Count RemoveAccount", GetShown(app, editor));
        Assert.AreEqual("Contains", editor.Completions!.CurrentRow!.Item!.Text);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("Clear Contains Count RemoveAccount", GetShown(app, editor));
        app.Type("ou");
        app.PressKey(Key.Enter);
        Assert.AreEqual("Count", editor.Document.ToString());
        Assert.AreEqual("", GetShown(app, editor));
        Assert.HasCount(1, completer.Requests);
        Assert.AreEqual((0, 1, false), (completer.Requests[0].Start, completer.Requests[0].Position, completer.Requests[0].IsWanted));

        // The letters and the choice are two steps.
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual("cou", editor.Document.ToString());
    }

    [TestMethod]
    public void TheLettersOfTheWord_AreMarkedInEachRow()
    {
        var (app, editor, _) = Start("");
        using var disposed = app;
        app.Type("co");
        app.Turn();
        var part = editor.Completions!;
        CollectionAssert.AreEqual(new[] { "Co", "Co", "co" }, Enumerable.Range(0, part.Found.Count).Select(i => part.FindLetters(part.Found[i]) is var at ? part.All[part.Found[i]].Text[at.Start..at.End] : "").ToArray());
        Assert.AreEqual((0, 2, 700f), part.CurrentRow!.Label.Spans is [var span] ? (span.Start, span.Length, span.Weight) : default);
        Assert.AreEqual(new TextRange(8, 10), part.FindLetters(4));
    }

    [TestMethod]
    public void TheList_LooksRight()
    {
        TextCompletion[] all =
        [
            new("CopyTo") { Kind = TextCompletionKind.Method, Detail = "void" },
            new("Count") { Kind = TextCompletionKind.Property, Detail = "int" },
            new("Counter") { Kind = TextCompletionKind.Type, Detail = "class" },
            new("copy") { Kind = TextCompletionKind.Variable, Detail = "Counter" },
            new("continue") { Kind = TextCompletionKind.Keyword },
            new("something with co") { Icon = Icons.Star },
        ];
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne, Theme.Marcato })
        {
            var editor = new CodeEditor(new TextDocument("")) { Completer = new FixedCompleter(all) };
            using var app = DocumentEditorTests.Start(editor);
            app.Run(() => app.Application.Use(theme));
            app.Type("co");
            app.FinishMotion();
            app.Capture().Verify(theme.Name);
        }
    }

    [TestMethod]
    public void TheKeyboard_StaysInTheEditor()
    {
        var (app, editor, _) = Start("list.");
        using var disposed = app;
        app.Run(() => editor.GoTo(1, 6));
        app.PressKey(Key.Space, Ctrl);
        Assert.AreEqual("Add Clear Contains Count RemoveAccount", GetShown(app, editor));
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.PressKey(Key.Up);
        Assert.IsTrue(editor.IsFocused);
        Assert.AreEqual("Clear", editor.Completions!.CurrentRow!.Item!.Text);
        Assert.AreEqual("Clear", app.Find(Role.TextBox).Node.ActiveItem is { } item ? app.FindAll(Role.ListItem).Single(node => node.Target == item).Name : null);

        // What is written can be another text, with the caret in it.
        app.PressKey(Key.Tab);
        Assert.AreEqual("list.Clear()", editor.Document.ToString());
        Assert.AreEqual(12, editor.Column);
        Assert.AreEqual("", GetShown(app, editor));
    }

    [TestMethod]
    public void ATrigger_OpensTheListWithoutALetter()
    {
        var (app, editor, _) = Start("");
        using var disposed = app;
        app.Type("x");
        Assert.AreEqual("", GetShown(app, editor), "Nothing fits.");
        app.Type(".");
        Assert.AreEqual("Add Clear Contains Count RemoveAccount", GetShown(app, editor));
        app.Type(" ");
        Assert.AreEqual("", GetShown(app, editor));
    }

    [TestMethod]
    public void Esc_AndEachOtherPlace_CloseTheList()
    {
        var (app, editor, completer) = Start("");
        using var _ = app;
        app.Type("c");
        app.PressKey(Key.Escape);
        Assert.AreEqual("", GetShown(app, editor));
        app.Type("l");
        Assert.AreEqual("", GetShown(app, editor), "Nobody wants it for this word.");
        app.PressKey(Key.Space, Ctrl);
        Assert.AreEqual("Clear", GetShown(app, editor));
        app.PressKey(Key.Home);
        app.PressKey(Key.Left);
        Assert.AreEqual("Add Clear Contains Count RemoveAccount", GetShown(app, editor), "At the start of the word all fit.");
        app.PressKey(Key.Escape);
        app.PressKey(Key.End);
        app.PressKey(Key.Space, Ctrl);
        DocumentEditorTests.Press(app, DocumentEditorTests.GetPoint(editor, 0, 1));
        DocumentEditorTests.Release(app, DocumentEditorTests.GetPoint(editor, 0, 1));
        Assert.AreEqual("", GetShown(app, editor));
        Assert.HasCount(3, completer.Requests);
    }

    [TestMethod]
    public void EachCaret_WithTheSameLetters_GetsTheText()
    {
        var (app, editor, _) = Start("a\n\nb");
        using var disposed = app;
        app.Run(() => editor.Select([new EditorCaret(1), new EditorCaret(2), new EditorCaret(4)], 1));
        app.Type(" ");
        app.Type("co");
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        Assert.AreEqual("a Count\n Count\nb Count", editor.Document.ToString());
        Assert.AreEqual(3, editor.CaretCount);
    }

    [TestMethod]
    public void AnAnswerThatIsLate_FitsWhatIsWrittenThen()
    {
        var (app, editor, completer) = Start("");
        using var _ = app;
        completer.Answer = new TaskCompletionSource();
        app.Type("co");
        Assert.AreEqual("", GetShown(app, editor));
        app.Run(completer.Answer.SetResult);
        app.WaitUntil(() => editor.Completions!.IsOpen);
        Assert.AreEqual("Contains Count RemoveAccount", GetShown(app, editor));

        // For another word it is not wanted any more.
        app.PressKey(Key.Escape);
        completer.Answer = new TaskCompletionSource();
        app.Type(" a");
        app.Type(" ");
        Assert.IsTrue(completer.Tokens[^1].IsCancellationRequested);
        app.Run(completer.Answer.SetResult);
        app.Turn();
        Assert.AreEqual("", GetShown(app, editor));
    }

    [TestMethod]
    public void APress_TakesARow()
    {
        var (app, editor, _) = Start("");
        using var disposed = app;
        app.Type("c");
        app.Turn();
        app.Find(Role.ListItem, "Count").Click();
        Assert.AreEqual("Count", editor.Document.ToString());
        Assert.IsTrue(editor.IsFocused);
    }

    private static (TestApplication App, CodeEditor Editor, Completer Completer) Start(string text)
    {
        var completer = new Completer();
        var editor = new CodeEditor(new TextDocument(text)) { Completer = completer };
        return (DocumentEditorTests.Start(editor), editor, completer);
    }

    private static string GetShown(TestApplication app, CodeEditor editor)
    {
        app.Turn();
        if (editor.Completions is not { IsOpen: true } completions)
        {
            return "";
        }

        var shown = new List<string>();
        for (var i = 0; i < completions.Found.Count; i++)
        {
            shown.Add(completions.All[completions.Found[i]].Text);
        }

        return string.Join(' ', shown);
    }

    private sealed class FixedCompleter(TextCompletion[] all) : ITextCompleter
    {
        public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken) => new(all);
    }

    private sealed class Completer : ITextCompleter
    {
        private static readonly TextCompletion[] s_all =
        [
            new("Add") { Detail = "void", Icon = Icons.Plus },
            new("Clear") { NewText = "Clear()", CaretOffset = 6 },
            new("Contains"),
            new("Count") { Detail = "int", Kind = TextCompletionKind.Property },
            new("RemoveAccount"),
        ];

        public List<TextCompletionRequest> Requests { get; } = [];

        public List<CancellationToken> Tokens { get; } = [];

        public TaskCompletionSource? Answer { get; set; }

        public bool IsTrigger(char character) => character == '.';

        public async ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Tokens.Add(cancellationToken);
            if (Answer is { } answer)
            {
                await answer.Task;
            }

            return s_all;
        }
    }
}
