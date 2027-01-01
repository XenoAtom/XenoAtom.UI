// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Lines that are folded in an editor.</summary>
[TestClass]
public sealed class EditorFoldingTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;
    private const KeyModifiers Shift = KeyModifiers.Shift;

    // The numbers of the lines are from 1.
    // The edit offsets and random seeds must describe the same document with either checkout convention.
    private static string Code { get; } = """
        class A
        {
            void One()
            {
                first();
                second();
            }

            void Two()
            {
                third();
            }
        }

        // The end
        """.ReplaceLineEndings("\n");

    [TestMethod]
    [DataRow("a\n  b\n  c\nd", "0-2")]
    [DataRow("a\n  b\n    c\n  d\ne", "0-3 1-2")]
    [DataRow("a\n\n  b\n\n\nc", "0-2", DisplayName = "Empty lines at the end stay outside")]
    [DataRow("a {\n  b\n}\nc", "0-2")]
    [DataRow("a\n{\n  b\n}\nc", "0-3")]
    [DataRow("a\n{\n  b\n}", "0-3")]
    [DataRow("a\n\n{\n  b\n}", "0-4")]
    [DataRow("a(\n    int x,\n    int y)\n{\n  b\n}\nc", "0-5", DisplayName = "The parameters belong to the body")]
    [DataRow("if {\n  a\n} else {\n  b\n}\nc", "0-1 2-4", DisplayName = "What closes and opens stays")]
    [DataRow("{\n  a\n}\n{\n  b\n}", "0-2 3-5", DisplayName = "A bracket does not belong to one before it")]
    [DataRow("\ta\n\t\tb\n        c\n", "0-2", DisplayName = "Tabs and spaces")]
    [DataRow("a\nb\n\n", "")]
    [DataRow("", "")]
    [DataRow("  a\nb\n  c", "1-2")]
    [DataRow("a: [\n  1,\n],\nb: [\n  2\n]", "0-2 3-5")]
    public void Indents_SayWhatCanBeFolded(string text, string expected)
    {
        var folds = new List<TextFold>();
        IndentFoldFinder.Default.FindFolds(new TextSnapshot(text), folds, TestContext.CancellationToken);
        Assert.AreEqual(expected, string.Join(' ', folds.OrderBy(static fold => fold.FirstLineIndex).ThenBy(static fold => fold.LastLineIndex).Select(static fold => $"{fold.FirstLineIndex}-{fold.LastLineIndex}")));
    }

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Keys_FoldAndUnfold()
    {
        var editor = Create();
        using var app = Start(editor);
        app.Run(() => editor.GoTo(5, 9));
        app.PressKey(Key.BracketLeft, Ctrl | Shift);
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor));
        Assert.AreEqual((3, 15), (editor.Line, editor.Column), "The caret is at the end of the line that stays.");

        // Once more takes the next one around it.
        app.PressKey(Key.BracketLeft, Ctrl | Shift);
        Assert.AreEqual("1 14 15", GetShown(app, editor));
        app.PressKey(Key.BracketRight, Ctrl | Shift);
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor), "The one inside is still folded.");
        app.Run(() => Assert.IsTrue(editor.Unfold(3)));
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor));
        app.Run(() => Assert.IsFalse(editor.Unfold(3)));

        app.PressKey(Key.K, Ctrl);
        app.PressKey(Key.D0, Ctrl);
        Assert.AreEqual("1 14 15", GetShown(app, editor));
        app.PressKey(Key.K, Ctrl);
        app.PressKey(Key.J, Ctrl);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor));
        app.Run(() => Assert.IsFalse(editor.Fold(15)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Fold(16));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.Unfold(0));
    }

    /// <summary>An editor waits after a letter before it looks again. Nobody has written what comes from a file.</summary>
    [TestMethod]
    public void ATextThatWasRead_HasItsFoldsWithItsFirstFrame()
    {
        var path = Path.Combine(Path.GetTempPath(), $"xenoatom-ui-{Guid.NewGuid():N}.cs");
        File.WriteAllText(path, Code);
        try
        {
            var editor = new CodeEditor(new TextDocument("")) { FoldFinder = IndentFoldFinder.Default };
            using var app = Start(editor);
            TextDocument document = null!;
            app.Run(() => editor.Document = document = TextDocument.Open(new FileGrant(path)));
            app.WaitUntil(() => !document.IsLoading);
            app.Run(static () => { });
            Assert.IsTrue(editor.HasFoundFolds);
            app.Run(() => Assert.IsTrue(editor.Fold(5)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void TheMargin_FoldsWithAPress_AndTheMarkShowsTheLinesAgain()
    {
        var editor = Create();
        using var app = Start(editor);
        var margin = editor.Margins.ToArray().OfType<EditorFolding>().Single();
        CollectionAssert.AreEqual(new bool?[] { false, null, false, null, null, null, null, null, false, null, null, null, null, null, null }, Enumerable.Range(0, margin.ShownLineCount).Select(margin.IsFolded).ToArray());
        Press(new PointF64(margin.GetPositionInWindow().X + 4, DocumentEditorTests.GetPoint(editor, 2, 0).Y));
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor));
        Assert.IsTrue(margin.IsFolded(2)!.Value);
        Assert.AreEqual("", editor.GetSelectedText());

        // The mark is behind the end of the line.
        var end = DocumentEditorTests.GetPoint(editor, 2, 14);
        Press(new PointF64(end.X + (2 * editor.Lines.CharacterWidth), end.Y));
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor));

        app.Run(() => editor.FoldFinder = null);
        app.Turn();
        Assert.AreEqual(0, margin.Size.Width);

        void Press(PointF64 point)
        {
            app.Advance(TimeSpan.FromSeconds(1));
            DocumentEditorTests.Press(app, point);
            DocumentEditorTests.Release(app, point);
        }
    }

    [TestMethod]
    public void ACaret_InWhatIsFolded_ShowsIt()
    {
        var editor = Create();
        using var app = Start(editor);
        app.Run(() => editor.Fold(3));
        app.Run(() => editor.GoTo(5));
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor));

        // The arrows go over it, and a selection can too.
        app.Run(() => editor.Fold(3));
        app.Run(() => editor.GoTo(3, 15));
        app.PressKey(Key.Down);
        Assert.AreEqual((8, 1), (editor.Line, editor.Column));
        app.PressKey(Key.Up);
        app.PressKey(Key.End);
        app.PressKey(Key.Right);
        Assert.AreEqual((8, 1), (editor.Line, editor.Column));
        app.PressKey(Key.Left);
        Assert.AreEqual((3, 15), (editor.Line, editor.Column));
        app.PressKey(Key.Down, Shift);
        StringAssert.Contains(editor.GetSelectedText(), "second();");
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor));

        // A search finds what is in it.
        app.PressKey(Key.F, Ctrl);
        app.Type("second");
        app.WaitUntil(() => editor.MatchCount == 1);
        app.PressKey(Key.Enter);
        app.WaitUntil(() => editor.Line == 6);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor));
    }

    [TestMethod]
    public void ALine_IsSelectedWithWhatIsFoldedBelowIt()
    {
        var editor = Create();
        using var app = Start(editor);
        app.Run(() => editor.Fold(3));
        app.Turn();
        var point = DocumentEditorTests.GetPoint(editor, 2, 6);
        app.Advance(TimeSpan.FromSeconds(1));
        for (var i = 0; i < 3; i++)
        {
            DocumentEditorTests.Press(app, point);
            DocumentEditorTests.Release(app, point);
        }

        Assert.AreEqual((3, 8), (editor.Document.GetLineIndex(editor.MainCaret.Start) + 1, editor.Document.GetLineIndex(editor.MainCaret.End) + 1));
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor));
        app.PressKey(Key.Delete);
        Assert.AreEqual("class A\n{\n\n    void Two()", editor.Document.ToString()[..25]);
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual(Code, editor.Document.ToString());
    }

    [TestMethod]
    public void Folds_GoWithTheText()
    {
        var editor = Create();
        using var app = Start(editor);
        app.Run(() => editor.Fold(9));
        app.Run(() => editor.GoTo(1));
        app.Type("// one");
        app.PressKey(Key.Enter);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 14 15 16", GetShown(app, editor));

        // At the end of the line that stays, letters are no reason to open it. A new line is.
        app.Run(() => editor.GoTo(10, 15));
        app.Type(" // 2");
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 14 15 16", GetShown(app, editor));
        app.Advance(TimeSpan.FromSeconds(1));
        app.Turn();
        WaitForFolds(app, editor);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 14 15 16", GetShown(app, editor));
        app.PressKey(Key.Enter);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17", GetShown(app, editor));
    }

    [TestMethod]
    public void Delete_AtTheEndOfAFoldedLine_ShowsWhatIsThere()
    {
        var editor = Create();
        using var app = Start(editor);
        app.Run(() => editor.Fold(9));
        app.Run(() => editor.GoTo(9, 15));
        app.PressKey(Key.Delete);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14", GetShown(app, editor));
        Assert.AreEqual("    void Two()    {", editor.Document.GetText(editor.Document.GetLine(8)));
        app.PressKey(Key.Z, Ctrl);
        Assert.AreEqual(Code, editor.Document.ToString());
    }

    [TestMethod]
    public void AnotherLook_KeepsWhatIsFolded()
    {
        var editor = Create();
        using var app = Start(editor);
        app.Run(() => editor.Fold(3));
        app.Run(() => editor.WrapsLines = true);
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor));
        app.Resize(new SizeF64(300, 400));
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor));
        app.Run(() => editor.Document = new TextDocument(Code));
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor), "It is another text.");
    }

    [TestMethod]
    public void HotReload_KeepsWhatIsFolded()
    {
        CodeEditor? editor = null;
        var document = new TextDocument(Code);
        using var app = new TestApplication(() => new Window("Test") { Content = editor = new CodeEditor(document) { FoldFinder = IndentFoldFinder.Default } });
        app.Activate();
        app.Resize(new SizeF64(600, 400));
        WaitForFolds(app, editor!);
        app.Run(() => editor!.Fold(3));
        var old = editor;
        app.Run(() => HotReload.Reload(app.Application));
        Assert.AreNotSame(old, editor);
        Assert.AreEqual("1 2 3 8 9 10 11 12 13 14 15", GetShown(app, editor!));
    }

    [TestMethod]
    public void AQuickFinder_HasItsMarksInTheFirstFrame_AndDrawsNothingWithoutNews()
    {
        var editor = Create();
        using var app = DocumentEditorTests.Start(editor);
        Assert.IsTrue(editor.HasFoundFolds);
        Assert.IsFalse(editor.Folds.Found.IsEmpty);

        // A letter leaves the parts as they are.
        app.Run(() => editor.Document.Insert(0, "x"));
        app.Turn();
        Assert.IsFalse(editor.HasFoundFolds);
        var version = editor.FoldsVersion;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsTrue(editor.HasFoundFolds);
        Assert.AreEqual(version, editor.FoldsVersion);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFinderWithAnError_IsNotAskedAgain(bool isQuick)
    {
        var editor = new CodeEditor(new TextDocument(Code));
        using var app = DocumentEditorTests.Start(editor);
        Assert.ThrowsExactly<NotSupportedException>(() =>
        {
            app.Run(() => editor.FoldFinder = new FailingFinder(isQuick));
            app.WaitUntil(() => editor.FoldFinder is null);
        });
        app.Turn();
        Assert.IsNull(editor.FoldFinder);
        Assert.AreEqual("1 2 3 4 5 6 7 8 9 10 11 12 13 14 15", GetShown(app, editor));
    }

    [TestMethod]
    public void AScreenReader_HearsIt()
    {
        var editor = Create();
        using var app = Start(editor);
        app.PressKey(Key.BracketLeft, Ctrl | Shift);
        Assert.AreEqual(Code, app.Find(Role.TextBox).Node.Value, "The text is whole.");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    public void RandomEditsAndFolds_HideWhatTheyShould(int seed)
    {
        var random = new Random(seed);
        var editor = new CodeEditor(new TextDocument(Code + "\n" + Code)) { FoldFinder = IndentFoldFinder.Default, WrapsLines = seed % 2 == 0 };
        using var app = Start(editor);
        for (var step = 0; step < 300; step++)
        {
            app.Run(() =>
            {
                var document = editor.Document;
                switch (random.Next(8))
                {
                    case 0 or 1 or 2:
                        editor.Fold(random.Next(document.LineCount) + 1);
                        break;
                    case 3:
                        editor.Unfold(random.Next(document.LineCount) + 1);
                        break;
                    case 4:
                        document.Undo();
                        break;
                    case 5:
                        editor.GoTo(random.Next(document.LineCount) + 1);
                        break;
                    default:
                        var start = random.Next(document.Length + 1);
                        var length = Math.Min(random.Next(random.Next(40) + 1), document.Length - start);
                        document.Replace(start, length, random.Next(4) switch { 0 => "", 1 => "x", 2 => "\n", _ => "a\r\n  b\r  c" });
                        break;
                }
            });

            if (step % 7 == 0)
            {
                app.Advance(TimeSpan.FromSeconds(1));
                WaitForFolds(app, editor);
            }

            Verify(step);
        }

        void Verify(int step)
        {
            var (document, lines) = (editor.Document, editor.Lines);
            var folds = editor.Folds.Closed;
            Assert.AreEqual(document.LineCount, lines.Count);
            for (var line = 0; line < document.LineCount; line++)
            {
                var start = document.GetLine(line).Start;
                var isHidden = false;
                foreach (var fold in folds)
                {
                    isHidden |= start > fold.Start && start <= fold.End;
                }

                Assert.AreEqual(isHidden, lines.IsHidden(line), $"Line {line + 1} after step {step} of the seed {seed}");
            }

            foreach (var line in lines.Shown)
            {
                Assert.IsFalse(lines.IsHidden(line.Index));
            }

            Assert.IsFalse(lines.IsHidden(editor.Line - 1), $"The caret after step {step}");
        }
    }

    /// <summary>The line of what is folded ends before the new character.</summary>
    [TestMethod]
    public void AFold_StaysAtItsLine_WhenTheLineBreakGetsAnotherCharacter()
    {
        var editor = new CodeEditor(new TextDocument("a {\n  b\n  c\n}\nd")) { FoldFinder = IndentFoldFinder.Default };
        using var app = Start(editor);
        app.Run(() => Assert.IsTrue(editor.Fold(1)));
        app.Run(() => editor.Document.Insert(3, "\r"));
        Assert.AreEqual("1 5", GetShown(app, editor));
        app.Run(() => Assert.IsTrue(editor.Unfold(1)));
        Assert.AreEqual("1 2 3 4 5", GetShown(app, editor));
    }

    /// <summary>What was found is for the text of before, and says nothing about the new lines.</summary>
    [TestMethod]
    public void AnEditWhileItLooks_IsLookedAtToo()
    {
        using var gate = new SemaphoreSlim(0);
        var finder = new WaitingFinder(gate);
        var editor = new CodeEditor(new TextDocument("a")) { FoldFinder = finder };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => finder.Count == 1);
        app.Run(() => editor.Document.Insert(1, "\n  b\n  c"));
        gate.Release(10);
        app.WaitUntil(() => !editor.IsFindingFolds);
        app.Advance(TimeSpan.FromMilliseconds(300));
        app.WaitUntil(() => editor.HasFoundFolds);
        app.Run(() => Assert.IsTrue(editor.Fold(1)));
    }

    [TestMethod]
    public void AnotherDocument_DoesNotWaitForTheWorkOfTheOneBefore()
    {
        using var gate = new SemaphoreSlim(0);
        var finder = new WaitingFinder(gate);
        var editor = new CodeEditor(new TextDocument("!")) { FoldFinder = finder };
        using var app = DocumentEditorTests.Start(editor);
        app.WaitUntil(() => finder.Count == 1);
        app.Run(() => editor.Document = new TextDocument("a\n  b\n  c"));
        app.WaitUntil(() => finder.Count == 2);

        // The first one has an error, which has nothing to do with this text.
        gate.Release(10);
        app.WaitUntil(() => editor.HasFoundFolds);
        Assert.AreSame(finder, editor.FoldFinder);
        app.Run(() => Assert.IsTrue(editor.Fold(1)));
    }

    private static CodeEditor Create() => new(new TextDocument(Code)) { FoldFinder = IndentFoldFinder.Default };

    private static TestApplication Start(CodeEditor editor)
    {
        var app = DocumentEditorTests.Start(editor);
        app.Resize(new SizeF64(600, 500));
        WaitForFolds(app, editor);
        return app;
    }

    private static void WaitForFolds(TestApplication app, CodeEditor editor) => app.WaitUntil(() => editor.HasFoundFolds);

    private static string GetShown(TestApplication app, CodeEditor editor)
    {
        app.Turn();
        return string.Join(' ', editor.Lines.Shown.ToArray().Select(static line => line.Index + 1));
    }

    private sealed class FailingFinder(bool isQuick) : ITextFoldFinder
    {
        public bool IsQuick => isQuick;

        public void FindFolds(TextSnapshot text, List<TextFold> folds, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>Waits before it looks, and fails for a text with a sign that it does not know.</summary>
    private sealed class WaitingFinder(SemaphoreSlim gate) : ITextFoldFinder
    {
        private int _count;

        public bool IsQuick => false;

        public int Count => Volatile.Read(ref _count);

        public void FindFolds(TextSnapshot text, List<TextFold> folds, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _count);
            gate.Wait(CancellationToken.None);
            if (text.ToString().Contains('!'))
            {
                throw new NotSupportedException();
            }

            IndentFoldFinder.Default.FindFolds(text, folds, cancellationToken);
        }
    }
}
