// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The places where the parts of an editor meet: carets inside a character, matches without a length, folds beside a word, and a text in work.</summary>
[TestClass]
public sealed class EditorEdgeTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;
    private const KeyModifiers Shift = KeyModifiers.Shift;
    private const string Emoji = "😀";

    // ---- A run that only reads

    /// <summary>A computed value must only read, and the editor has not gone with the document yet.</summary>
    [TestMethod]
    [DataRow("insert", false)]
    [DataRow("insert", true)]
    [DataRow("remove", false)]
    [DataRow("remove", true)]
    [DataRow("join", false)]
    [DataRow("undo", false)]
    [DataRow("undo", true)]
    [DataRow("load", false)]
    [DataRow("load", true)]
    [DataRow("document", false)]
    [DataRow("document", true)]
    public void AComputed_ReadsTheCarets_RightAfterAChange(string change, bool isComposing)
    {
        var editor = new CodeEditor(new TextDocument("zero\none two\nthree"));
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.Document.Insert(0, "- "));
        app.Run(() => editor.Select([new EditorCaret(2), new EditorCaret(7, 10), new EditorCaret(15, 20)], 1));
        if (isComposing)
        {
            app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "\u306b", Caret = 1 });
        }

        app.Run(() =>
        {
            var state = new Computed<string>(GetState);
            Assert.AreEqual(GetState(), state.Value);
            var document = editor.Document;
            switch (change)
            {
                case "insert":
                    document.Insert(3, "x\ny");
                    break;
                case "remove":
                    document.Remove(1, 7);
                    break;
                case "join":
                    // Two of the carets are at the same place now.
                    document.Remove(2, 6);
                    break;
                case "undo":
                    document.Undo();
                    break;
                case "load":
                    document.Load(new TextContent(new TextSnapshot("a"), document.Format));
                    break;
                default:
                    editor.Document = new TextDocument("other");
                    break;
            }

            var read = state.Value;
            var line = editor.Line;
            Assert.AreEqual(read, state.Value);
            Assert.AreEqual(line, editor.Line, "A read tells nobody anything.");
            Assert.AreEqual(GetState(), read, "This is where the editor goes.");
            Assert.AreEqual(read, state.Value);
        });
        app.Turn();

        string GetState()
        {
            var carets = Enumerable.Range(0, editor.CaretCount).Select(editor.GetCaret).Select(static caret => string.Create(CultureInfo.InvariantCulture, $"{caret.Anchor}-{caret.Position}"));
            return $"{string.Join(' ', carets)} {editor.MainCaret.Position.ToString(CultureInfo.InvariantCulture)} {editor.GetSelectedText()}";
        }
    }

    // ---- Words beside a fold

    [TestMethod]
    [DataRow(Key.Backspace, 17, "head\n  one\n  twotail")]
    [DataRow(Key.Delete, 4, "head  one\n  two\ntail")]
    public void DeletingAWord_BesideAFold_DeletesOnlyTheLineBreak(Key key, int caret, string expected)
    {
        var (app, editor) = Start("head\n  one\n  two\ntail");
        using var _ = app;
        app.Run(() => editor.FoldFinder = new IndentFoldFinder());
        app.WaitUntil(() => editor.HasFoundFolds);
        app.Run(() =>
        {
            Assert.IsTrue(editor.Fold(1));
            editor.SelectRange(caret, caret);
        });
        app.Turn();
        app.PressKey(key, Ctrl);
        Assert.AreEqual(expected, editor.Document.ToString());
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual("head\n  one\n  two\ntail", editor.Document.ToString());
    }

    // ---- Carets and characters

    [TestMethod]
    public void Backspace_ThatJoinsALineBreak_LeavesTheCaretBeforeIt()
    {
        var (app, editor) = Start("a\rX\nb");
        using var _ = app;
        app.Run(() => editor.SelectRange(3, 3));
        app.PressKey(Key.Backspace);
        Assert.AreEqual((1, 1), Selected(editor));
        app.Type("y");
        Assert.AreEqual("ay\r\nb", editor.Document.ToString());
    }

    [TestMethod]
    public void AChangeFromOutside_ThatJoinsACharacter_MovesTheCaretOutOfIt()
    {
        var (app, editor) = Start("a\nb");
        using var _ = app;
        app.Run(() => editor.SelectRange(1, 1));
        app.Run(() => editor.Document.Insert(1, "\r"));
        app.Type("X");
        Assert.AreEqual("aX\r\nb", editor.Document.ToString());

        app.Run(() =>
        {
            editor.Document = new TextDocument("a" + Emoji[1] + "b");
            editor.SelectRange(1, 1);
        });
        app.Run(() => editor.Document.Insert(1, Emoji.AsSpan(0, 1)));
        Assert.AreEqual((1, 1), Selected(editor));

        // The text stays where it is, and only what is around the caret has changed.
        app.Run(() =>
        {
            editor.Document = new TextDocument("a\rX\nb");
            editor.SelectRange(2, 2);
        });
        app.Run(() => editor.Document.Remove(2, 1));
        Assert.AreEqual((1, 1), Selected(editor));
    }

    [TestMethod]
    public void ALetter_ThatJoinsWithTheNextSign_HasTheCaretBehindBoth()
    {
        var (app, editor) = Start("\u0301b");
        using var _ = app;
        app.Type("e");
        Assert.AreEqual((2, 2), Selected(editor));
        app.Type("c");
        Assert.AreEqual("e\u0301cb", editor.Document.ToString());
    }

    [TestMethod]
    public void Edit_ChecksTheCarets_BeforeItChangesSomething()
    {
        var (app, editor) = Start("abc");
        using var _ = app;
        app.Run(() =>
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Edit([new TextEdit(0, 1, "X")], [new EditorCaret(10)], 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Edit([new TextEdit(0, 1, "X")], [new EditorCaret(0, 4)], 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Edit([new TextEdit(0, 1, "X")], [new EditorCaret(-1, 0)], 0));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Edit([new TextEdit(0, 1, "X")], [new EditorCaret(1)], 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Edit([], [new EditorCaret(4)], 0));
            Assert.AreEqual("abc", editor.Document.ToString());
            Assert.IsFalse(editor.Document.CanUndo);

            // The places are those of the text after it.
            Assert.IsTrue(editor.Edit([new TextEdit(1, 1, "XYZ")], [new EditorCaret(5)], 0));
        });
        Assert.AreEqual((5, 5), Selected(editor));
    }

    [TestMethod]
    public void Undo_GivesTheMainCaretBack()
    {
        var (app, editor) = Start("a\nb");
        using var _ = app;
        app.Run(() => editor.Select([new EditorCaret(0), new EditorCaret(2)], 1));
        app.Type("x");
        app.PressKey(Key.Escape);
        Assert.AreEqual(1, editor.CaretCount);
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual((2, 1), (editor.CaretCount, editor.CaretList.MainIndex));

        app.Run(() => editor.SelectRange(0, 0));
        app.PressKey(Key.Y, Ctrl);
        Assert.AreEqual("xa\nxb", editor.Document.ToString());
        Assert.AreEqual((2, 1), (editor.CaretCount, editor.CaretList.MainIndex));
    }

    // ---- Very many replacements

    [TestMethod]
    public void ReplacingVeryManyMatches_KeepsTheCaret_AtTheEnd()
    {
        // More changes than the document remembers.
        const int Count = 4097;
        var (app, editor) = Start(string.Concat(Enumerable.Repeat("ab", Count)));
        using var _ = app;
        app.Run(() =>
        {
            editor.SelectRange(2 * Count, 2 * Count);
            editor.Search = new TextSearch("a", TextSearchOptions.None);
            editor.ReplaceAllMatches("");
        });
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual(Count, editor.Document.Length);
        Assert.AreEqual((Count, Count), Selected(editor));
    }

    [TestMethod]
    public void ReplacingInLargerParts_KeepsTheCaret_AtItsCharacter()
    {
        // More matches than the parts in which they are replaced.
        const int Count = 10_001;
        var (app, editor) = Start(string.Concat(Enumerable.Repeat("xAB", Count)));
        using var _ = app;
        app.Run(() =>
        {
            editor.Select([new EditorCaret(2), new EditorCaret(3001)], 0);
            editor.Search = new TextSearch("x", TextSearchOptions.None);
            editor.ReplaceAllMatches("yy");
        });
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual(string.Concat(Enumerable.Repeat("yyAB", Count)), editor.Document.ToString());
        Assert.AreEqual((3, 4002), (editor.GetCaret(0).Position, editor.GetCaret(1).Position));
    }

    // ---- Matches without a length, and inside a character

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EmptyMatches_AreFoundOneAfterTheOther(bool isListReady)
    {
        var (app, editor) = Start("a\nb");
        using var _ = app;
        CollectionAssert.AreEqual(new[] { 1, 3, 1, 3 }, Go(app, editor, "$", 0, isListReady, isBackward: false, 4));
        CollectionAssert.AreEqual(new[] { 3, 1, 3 }, Go(app, editor, "$", 0, isListReady, isBackward: true, 3));
        CollectionAssert.AreEqual(new[] { 2, 0, 2 }, Go(app, editor, "^", 0, isListReady, isBackward: false, 3));
        CollectionAssert.AreEqual(new[] { 2, 0, 2 }, Go(app, editor, "^", 0, isListReady, isBackward: true, 3));

        app.Run(() => editor.Document = new TextDocument("abc"));
        CollectionAssert.AreEqual(new[] { 1, 0, 2, 1 }, Go(app, editor, "(?=.)", 2, isListReady, isBackward: true, 4));
        CollectionAssert.AreEqual(new[] { 3, 3 }, Go(app, editor, "$", 0, isListReady, isBackward: false, 2), "The only one is found again.");
    }

    [TestMethod]
    [DataRow("X", "aX\nbX")]
    [DataRow("", "a\nb")]
    public void ReplacingAnEmptyMatch_GoesToTheNextOne(string replacement, string expected)
    {
        var (app, editor) = Start("a\nb");
        using var _ = app;
        app.Run(() =>
        {
            editor.Search = new TextSearch("$", TextSearchOptions.Pattern);
            editor.FindNext();
        });
        app.WaitUntil(() => !editor.HasSearchJob && editor.SearchStatus == TextSearchStatus.Done);
        app.Run(() => editor.ReplaceMatch(replacement));
        app.WaitUntil(() => !editor.HasSearchJob && editor.SearchStatus == TextSearchStatus.Done);
        Assert.AreEqual((3 + replacement.Length, 3 + replacement.Length), Selected(editor));
        app.Run(() => editor.ReplaceMatch(replacement));
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual(expected, editor.Document.ToString());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void MatchesInsideACharacter_DoNotStopTheSearch(bool isListReady)
    {
        var (app, editor) = Start("a" + Emoji + "b");
        using var _ = app;
        CollectionAssert.AreEqual(new[] { 1, 3, 3, 4, 1 }, Go(app, editor, ".", 0, isListReady, isBackward: false, 5));
        app.WaitUntil(() => editor.SearchStatus == TextSearchStatus.Done);
        Assert.AreEqual((1, 4), (editor.MatchNumber, editor.MatchCount));
        app.Run(editor.FindNext);
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual((2, 1, 3), (editor.MatchNumber, Selected(editor).Anchor, Selected(editor).Position));
        app.Run(editor.FindPrevious);
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual((1, 0, 1), (editor.MatchNumber, Selected(editor).Anchor, Selected(editor).Position));
    }

    [TestMethod]
    public void AHalfOfALineBreak_IsSelectedAsAWhole_AndReplaced()
    {
        var (app, editor) = Start("a\r\nb\r\n");
        using var _ = app;
        app.Run(() =>
        {
            editor.Search = new TextSearch("\n", TextSearchOptions.None);
            editor.FindNext();
        });
        Assert.AreEqual((1, 3), Selected(editor));
        app.WaitUntil(() => editor.SearchStatus == TextSearchStatus.Done);
        Assert.AreEqual((1, 2), (editor.MatchNumber, editor.MatchCount));
        app.Run(() => editor.ReplaceMatch(""));
        Assert.AreEqual("a\rb\r\n", editor.Document.ToString());
        Assert.AreEqual((3, 5), Selected(editor));

        app.Run(editor.SelectMatches);
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual((1, 3, 5), (editor.CaretCount, Selected(editor).Anchor, Selected(editor).Position));
    }

    [TestMethod]
    public void AnotherCommand_IsNotLeftOut_WhileTheFirstOneWorks()
    {
        var (app, editor) = Start("foo " + new string('x', 200_000) + " bar foo");
        using var _ = app;
        app.Run(() =>
        {
            editor.SelectRange(5, 5);
            editor.Search = new TextSearch("foo", TextSearchOptions.Pattern);
            editor.FindNext();
            editor.FindPrevious();
        });
        app.WaitUntil(() => !editor.HasSearchJob);
        Assert.AreEqual((0, 3), Selected(editor));
    }

    // ---- A text in work

    [TestMethod]
    public void LateCompletions_LeaveTheTextInWorkAlone()
    {
        var completer = new LateCompleter();
        var editor = new CodeEditor(new TextDocument("")) { Completer = completer };
        using var app = DocumentEditorTests.Start(editor);
        app.Type("c");
        Compose(app, "かな");
        app.Run(completer.Answer);
        app.Turn();
        Assert.AreEqual("かな", editor.ComposedText.Text);
        Assert.IsFalse(editor.Completions is { IsOpen: true });

        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "かな" });
        Assert.AreEqual("cかな", editor.Document.ToString());
    }

    [TestMethod]
    public void ATextInWork_ClosesTheCompletions()
    {
        var completer = new LateCompleter();
        var editor = new CodeEditor(new TextDocument("")) { Completer = completer };
        using var app = DocumentEditorTests.Start(editor);
        app.Type("c");
        app.Run(completer.Answer);
        app.Turn();
        Assert.IsTrue(editor.Completions is { IsOpen: true });
        Compose(app, "かな");
        app.Turn();
        Assert.IsFalse(editor.Completions is { IsOpen: true });
        Assert.AreEqual("かな", editor.ComposedText.Text);
    }

    [TestMethod]
    public void AskingForAPlace_LeavesTheTextInWorkAlone()
    {
        var (app, editor) = Start("one two");
        using var _ = app;
        app.Run(() => editor.SelectRange(3, 3));
        Compose(app, "か");
        app.Run(() =>
        {
            Assert.IsNotNull(editor.GetPlaceOf(5));
            Assert.AreEqual(0, editor.GetPositionAt(default));
        });
        Assert.AreEqual("か", editor.ComposedText.Text);
    }

    [TestMethod]
    public void LateCompletions_DoNotOpen_InATextThatIsOnlyToRead()
    {
        var completer = new LateCompleter();
        var editor = new CodeEditor(new TextDocument("")) { Completer = completer };
        using var app = DocumentEditorTests.Start(editor);
        app.Type("c");
        app.Run(() =>
        {
            editor.IsReadOnly = true;
            completer.Answer();
        });
        app.Turn();
        Assert.IsFalse(editor.Completions is { IsOpen: true });
    }

    [TestMethod]
    public void ACompletion_ReplacesOnlyWholeWords_AtTheOtherCarets()
    {
        var completer = new LateCompleter();
        var editor = new CodeEditor(new TextDocument("dis\nco\n")) { Completer = completer };
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.Select([new EditorCaret(3), new EditorCaret(6), new EditorCaret(7)], 2));
        app.Type("co");
        app.Run(completer.Answer);
        app.Turn();
        Assert.IsTrue(editor.Completions is { IsOpen: true });
        app.PressKey(Key.Enter);
        Assert.AreEqual("disco\ncoco\nCount", editor.Document.ToString());
    }

    // ---- Helpers

    /// <summary>Finds matches one after the other and tells where the caret is.</summary>
    private static int[] Go(TestApplication app, CodeEditor editor, string pattern, int start, bool isListReady, bool isBackward, int count)
    {
        app.Run(() =>
        {
            editor.SelectRange(start, start);
            editor.Search = new TextSearch(pattern, TextSearchOptions.Pattern);
        });
        var places = new int[count];
        for (var i = 0; i < count; i++)
        {
            if (isListReady)
            {
                app.WaitUntil(() => editor.SearchStatus == TextSearchStatus.Done);
            }

            app.Run(() =>
            {
                if (!isListReady)
                {
                    // A new search has no list yet, so each match is found for itself.
                    editor.Search = new TextSearch(pattern, TextSearchOptions.Pattern);
                }

                if (isBackward)
                {
                    editor.FindPrevious();
                }
                else
                {
                    editor.FindNext();
                }
            });
            app.WaitUntil(() => !editor.HasSearchJob);
            places[i] = editor.MainCaret.Position;
        }

        return places;
    }

    private static void Compose(TestApplication app, string text) => app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = text, Caret = text.Length });

    private static (int Anchor, int Position) Selected(CodeEditor editor) => (editor.CaretList.Main.Anchor, editor.CaretList.Main.Caret.Index);

    private static (TestApplication App, CodeEditor Editor) Start(string text)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var editor = new CodeEditor(new TextDocument(text));
        return (DocumentEditorTests.Start(editor), editor);
    }

    private sealed class LateCompleter : ITextCompleter
    {
        private readonly TaskCompletionSource _answer = new();

        public void Answer() => _answer.TrySetResult();

        public bool IsTrigger(char character) => false;

        public async ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken)
        {
            await _answer.Task;
            return [new TextCompletion("Count")];
        }
    }
}
