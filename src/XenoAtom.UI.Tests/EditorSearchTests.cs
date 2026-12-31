// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text.RegularExpressions;
using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The search of an editor, and the bar for it.</summary>
[TestClass]
public sealed class EditorSearchTests
{
    private const KeyModifiers Ctrl = KeyModifiers.Control;
    private const KeyModifiers Shift = KeyModifiers.Shift;
    private const string Text = "one two\nTwo three\ntwotwo\n";

    [TestMethod]
    public void TheBar_FindsWhileSomebodyWrites()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.PressKey(Key.F, Ctrl);
        app.Type("t");
        Assert.AreEqual((4, 5), Selected(editor));
        app.Type("wo");
        Assert.AreEqual((4, 7), Selected(editor));
        Wait(app, editor);
        Assert.AreEqual("1 of 4", Count(app));

        app.PressKey(Key.Enter);
        Assert.AreEqual((8, 11), Selected(editor));
        app.PressKey(Key.F3);
        app.PressKey(Key.F3);
        Assert.AreEqual("4 of 4", Count(app));
        app.PressKey(Key.F3);
        Assert.AreEqual("1 of 4", Count(app));
        app.PressKey(Key.Enter, Shift);
        Assert.AreEqual((21, 24), Selected(editor));
        app.PressKey(Key.F3, Shift);
        Assert.AreEqual((18, 21), Selected(editor));

        app.PressKey(Key.Escape);
        Assert.IsNull(editor.Search);
        Assert.IsNull(editor.CornerPart);
        Assert.IsTrue(editor.IsFocused);
        Assert.AreEqual((TextSearchStatus.None, 0, 0), (editor.SearchStatus, editor.MatchCount, editor.MatchNumber));
        Assert.AreEqual((18, 21), Selected(editor));
        Assert.AreEqual(Text, editor.Document.ToString());
    }

    [TestMethod]
    public void TheBar_BeginsWithTheSelection_AndKeepsItsTextOtherwise()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.Run(() => editor.SelectRange(12, 17));
        app.PressKey(Key.F, Ctrl);
        Assert.AreEqual("three", Bar(editor).SearchPart.Text);
        Assert.AreEqual((12, 17), Selected(editor));
        app.PressKey(Key.Escape);
        app.Run(() => editor.SelectRange(0, 12));
        app.PressKey(Key.F3);
        Assert.AreEqual("three", Bar(editor).SearchPart.Text, "Two lines are nothing that somebody looks for.");
        Assert.IsTrue(Bar(editor).SearchPart.IsFocused);
        app.Type("one");
        Assert.AreEqual("one", Bar(editor).SearchPart.Text, "The old text is selected.");
    }

    [TestMethod]
    public void Options_AreSwitches()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.PressKey(Key.F, Ctrl);
        app.Type("two");
        app.Find(Role.ToggleButton, "Match case").Click();
        Wait(app, editor);
        Assert.AreEqual(3, editor.MatchCount);
        app.Find(Role.ToggleButton, "Whole words").Click();
        Wait(app, editor);
        Assert.AreEqual(1, editor.MatchCount);
        Assert.IsTrue(Bar(editor).SearchPart.IsFocused, "A press on a switch leaves the keyboard in the field.");
        app.Find(Role.ToggleButton, "Regular expression").Click();
        app.PressKey(Key.A, Ctrl);
        app.Type("t(w|h)");
        Wait(app, editor);
        Assert.AreEqual(0, editor.MatchCount);
        app.Find(Role.ToggleButton, "Whole words").Click();
        Wait(app, editor);
        Assert.AreEqual(4, editor.MatchCount);
    }

    [TestMethod]
    public void Replace_ChangesOne_AndAllAreOneStep()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.PressKey(Key.H, Ctrl);
        app.Type("two");
        app.PressKey(Key.Tab);
        Assert.IsTrue(Bar(editor).ReplacePart.IsFocused);
        app.Type("twofold");
        app.PressKey(Key.Enter);
        Assert.AreEqual("one twofold\nTwo three\ntwotwo\n", editor.Document.ToString());
        Assert.AreEqual((12, 15), Selected(editor), "What was written is not found again.");
        app.Find(Role.Button, "Replace all").Click();
        app.WaitUntil(() => editor.Document.ToString() == "one twofoldfold\ntwofold three\ntwofoldtwofold\n");
        app.Run(() => editor.Document.Undo());
        Assert.AreEqual("one twofold\nTwo three\ntwotwo\n", editor.Document.ToString());
        app.Run(() => editor.Document.Undo());
        Assert.AreEqual(Text, editor.Document.ToString());
    }

    [TestMethod]
    public void APattern_ReplacesWithItsGroups()
    {
        var (app, editor) = Start("a=1\nbb=22\n");
        using var _ = app;
        app.Run(() => editor.Search = new TextSearch(@"^(\w+)=(\d+)", TextSearchOptions.Pattern));
        Wait(app, editor);
        app.Run(editor.FindNext);
        Assert.AreEqual((0, 3), Selected(editor));
        app.Run(() => editor.ReplaceMatch("$2: $1"));
        app.WaitUntil(() => editor.Document.ToString() == "1: a\nbb=22\n");
        app.WaitUntil(() => Selected(editor) == (5, 10));
        app.Run(() => editor.ReplaceAllMatches("$1"));
        app.WaitUntil(() => editor.Document.ToString() == "1: a\nbb\n");
    }

    /// <summary>The work for the text before ends with it. Both documents have the same version, and the same words.</summary>
    [TestMethod]
    public void AnotherDocument_IsNotReplacedByACommandForTheOneBefore()
    {
        var (app, editor) = Start("one two one");
        using var _ = app;
        app.Run(() => editor.Search = new TextSearch("one", TextSearchOptions.None));
        Wait(app, editor);
        var (first, second) = (editor.Document, new TextDocument("one, and one more"));
        app.Run(() =>
        {
            editor.ReplaceAllMatches("1");
            editor.Document = second;
        });
        app.WaitUntil(() => !editor.HasSearchJob);
        app.Turn();
        Assert.AreEqual("one, and one more", second.ToString());
        Assert.AreEqual("one two one", first.ToString());
    }

    [TestMethod]
    public void AReplacement_IsNotForAnotherDocument()
    {
        var (app, editor) = Start("before");
        using var _ = app;
        app.Run(() => editor.Search = new TextSearch("before", TextSearchOptions.None));
        Wait(app, editor);
        app.Run(() =>
        {
            editor.ReplaceAllMatches("x");
            editor.Document = new TextDocument("second");
        });
        Wait(app, editor);
        for (var i = 0; i < 20; i++)
        {
            Thread.Sleep(5);
            app.Turn();
        }

        Assert.AreEqual("second", editor.Document.ToString());
    }

    /// <summary>The start of a line is a match without a character.</summary>
    [TestMethod]
    public void EmptyMatches_AreAllVisited()
    {
        var (app, editor) = Start("a\nb\nc");
        using var _ = app;
        app.Run(() => editor.Search = new TextSearch("^", TextSearchOptions.Pattern));
        Wait(app, editor);
        var places = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            app.Run(editor.FindNext);
            places.Add(editor.MainCaret.Position);
        }

        CollectionAssert.AreEqual(new[] { 2, 4, 0, 2 }, places);
        app.Run(editor.FindPrevious);
        app.Run(editor.FindPrevious);
        Assert.AreEqual(4, editor.MainCaret.Position);
    }

    [TestMethod]
    public void AWrongPattern_SaysWhere()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.PressKey(Key.F, Ctrl);
        app.Find(Role.ToggleButton, "Regular expression").Click();
        app.Type("(tw");
        Assert.AreEqual("The pattern is not right at character 3.", Bar(editor).SearchPart.Error);
        Assert.IsNull(editor.Search);
        app.Type("o)");
        Assert.IsNull(Bar(editor).SearchPart.Error);
        Wait(app, editor);
        Assert.AreEqual(4, editor.MatchCount);
    }

    /// <summary>Such a pattern needs years for a line. The user goes on writing, and hears of it.</summary>
    [TestMethod]
    public void ASlowPattern_IsEnded()
    {
        var (app, editor) = Start("x\n" + new string('a', 60) + "!");
        using var _ = app;
        app.Run(() => editor.Search = new TextSearch("^(a+)+$", TextSearchOptions.Pattern));
        app.Run(editor.FindNext);
        app.Type("b");
        Assert.AreEqual("b", editor.Document.GetText(0, 1));
        app.WaitUntil(() => editor.SearchStatus == TextSearchStatus.TooSlow);
        Assert.AreEqual(0, editor.MatchCount);
        app.Run(() => editor.Search = new TextSearch("a!", TextSearchOptions.None));
        Wait(app, editor);
        Assert.AreEqual(1, editor.MatchCount);
    }

    [TestMethod]
    public void KeysOfTheEditor_DoNothingInTheBar()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.Run(() => editor.LineComment = "//");
        app.PressKey(Key.F, Ctrl);
        app.PressKey(Key.Slash, Ctrl);
        app.PressKey(Key.Down, KeyModifiers.Alt);
        app.PressKey(Key.K, Ctrl | Shift);
        app.PressKey(Key.Enter, Ctrl);
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Z, Ctrl);
        app.PressKey(Key.Left);
        Assert.AreEqual(Text, editor.Document.ToString());
        Assert.IsTrue(Bar(editor).SearchPart.IsFocused);
        app.PressKey(Key.Escape);
        app.PressKey(Key.Slash, Ctrl);
        Assert.StartsWith("// one", editor.Document.ToString());
    }

    [TestMethod]
    public void AReadOnlyText_IsSearched_AndNotReplaced()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.Run(() => editor.IsReadOnly = true);
        app.PressKey(Key.H, Ctrl);
        app.Type("two");
        Wait(app, editor);
        Assert.IsTrue(app.Find(Role.Button, "Replace all").Node.States.HasFlag(SemanticStates.Disabled));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Enter);
        app.Run(() => editor.ReplaceAllMatches("x"));
        app.Turn();
        Assert.AreEqual(Text, editor.Document.ToString());
        app.PressKey(Key.Enter, KeyModifiers.Alt);
        Assert.AreEqual(4, editor.CaretCount);
        Assert.IsTrue(editor.IsFocused);
    }

    /// <summary>The list goes on with the text, and is right again soon.</summary>
    [TestMethod]
    [DataRow(TextSearchOptions.None)]
    [DataRow(TextSearchOptions.Pattern)]
    public void AfterRandomChanges_AllMatchesAreRight(TextSearchOptions options)
    {
        var random = new Random(5);
        var (app, editor) = Start(string.Concat(Enumerable.Range(0, 400).Select(_ => "ab \n"[random.Next(4)])));
        using var _ = app;
        app.Run(() => editor.Search = new TextSearch("ab", options));
        for (var i = 0; i < 150; i++)
        {
            app.Run(() =>
            {
                var start = random.Next(editor.Document.Length + 1);
                var length = Math.Min(random.Next(6), editor.Document.Length - start);
                editor.Document.Replace(start, length, string.Concat(Enumerable.Range(0, random.Next(6)).Select(_ => "ab \n"[random.Next(4)])));
            });
            if (i % 3 == 0)
            {
                Wait(app, editor);
                var expected = Regex.Matches(editor.Document.ToString(), "ab").Select(static match => match.Index).ToArray();
                CollectionAssert.AreEqual(expected, editor.Matches!.All.ToArray().Select(static match => match.Start).ToArray());
                Assert.AreEqual(expected.Length, editor.MatchCount);
            }
        }
    }

    [TestMethod]
    public void VeryManyMatches_AreCountedToALimit_MarkedAndReplaced()
    {
        var (app, editor) = Start(string.Concat(Enumerable.Repeat("x=1;\n", 150_000)));
        using var _ = app;
        app.PressKey(Key.H, Ctrl);
        app.Type("x=");
        Wait(app, editor);
        Assert.IsTrue(editor.HasMoreMatches);
        Assert.AreEqual("1 of 100,000+", Count(app));

        // The list ends before the last line, and the marks do not.
        app.Run(() => editor.GoTo(150_000, 3));
        app.Turn();
        Assert.AreEqual(1, editor.Matches!.Get(new TextRange(editor.Document.GetLine(149_999).Start, editor.Document.Length)).Length);
        app.Run(editor.FindNext);
        Assert.AreEqual(0, editor.MainCaret.Start);
        app.Run(editor.FindPrevious);
        Assert.AreEqual(150_000, editor.Line);

        app.Run(() => editor.ReplaceAllMatches("yy="));
        app.WaitUntil(() => editor.Document.Length == 6 * 150_000);
        Assert.AreEqual(string.Concat(Enumerable.Repeat("yy=1;\n", 150_000)), editor.Document.ToString());
        app.Run(() => editor.Document.Undo());
        Assert.AreEqual(5 * 150_000, editor.Document.Length);
        Assert.IsFalse(editor.Document.CanUndo);
    }

    /// <summary>What the bar covers is not in view.</summary>
    [TestMethod]
    public void AMatch_IsNotBelowTheBar()
    {
        var (app, editor) = Start(string.Concat(Enumerable.Range(0, 200).Select(static i => i == 60 ? "                                                  wanted\n" : "line\n")));
        using var _ = app;
        app.PressKey(Key.F, Ctrl);
        app.Type("wanted");
        app.Turn();

        // From below: the line above the view comes to its top, and that is where the bar is.
        app.Run(() => editor.GoTo(75));
        app.Turn();
        app.Run(() => editor.GoTo(65));
        app.Turn();
        app.Run(editor.FindPrevious);
        app.Turn();
        Assert.AreEqual(61, editor.Line);
        AssertIsSeen(editor);
    }

    /// <summary>A match in the first lines cannot go further down by itself, so there is room above the text while the bar is there.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AMatchInTheFirstLine_IsNotBelowTheBar(bool isSelectedBefore)
    {
        var (app, editor) = Start(new string('-', 50) + " wanted\n" + string.Concat(Enumerable.Repeat("line\n", 200)));
        using var _ = app;
        if (isSelectedBefore)
        {
            app.Run(() => editor.SelectRange(51, 57));
            app.Turn();
        }

        app.PressKey(Key.F, Ctrl);
        if (!isSelectedBefore)
        {
            app.Type("wanted");
        }

        app.Turn();
        Assert.AreEqual((51, 57), Selected(editor));
        AssertIsSeen(editor);

        // Without the bar, all is as it was.
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.AreEqual(0, editor.ScrollPart.Offset.Y);
    }

    /// <summary>Who opens the bar does not lose the place, and beside the bar nothing has to move.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(100)]
    public void TheBar_LeavesTheTextWhereItIs(int line)
    {
        var (app, editor) = Start(string.Concat(Enumerable.Repeat("line\n", 200)));
        using var _ = app;
        app.Resize(new SizeF64(1000, 300));
        app.Run(() => editor.GoTo(line));
        app.Turn();
        var before = GetTop(editor, editor.Line);
        app.PressKey(Key.F, Ctrl);
        app.Turn();
        Assert.AreEqual(before, GetTop(editor, editor.Line), .01);
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.AreEqual(before, GetTop(editor, editor.Line), .01);
    }

    private static double GetTop(CodeEditor editor, int line)
    {
        var surface = editor.Surface;
        return surface.GetPositionInWindow().Y + surface.Padding.Top + editor.Lines.GetTop(line - 1);
    }

    private static void AssertIsSeen(CodeEditor editor)
    {
        var (bar, view) = (editor.CornerPart!, editor.ScrollPart);
        var top = GetTop(editor, editor.Line);
        Assert.IsGreaterThanOrEqualTo(bar.GetPositionInWindow().Y + bar.Size.Height, top);
        Assert.IsLessThanOrEqualTo(view.GetPositionInWindow().Y + view.Size.Height, top + editor.Lines.RowHeight);
    }

    [TestMethod]
    public void TheLineBar_ShowsTheLineAtOnce()
    {
        var (app, editor) = Start(string.Concat(Enumerable.Repeat("a line\n", 200)));
        using var _ = app;
        app.Run(() => editor.SelectRange(3, 5));
        app.PressKey(Key.G, Ctrl);
        app.Type("15");
        Assert.AreEqual((15, 1), (editor.Line, editor.Column));
        app.Type("0:4");
        app.Turn();
        Assert.AreEqual((150, 4), (editor.Line, editor.Column));
        AssertIsSeen(editor);

        // Escape goes back, with the selection and the view.
        app.PressKey(Key.Escape);
        app.Turn();
        Assert.AreEqual((3, 5), Selected(editor));
        Assert.AreEqual(0, editor.ScrollPart.Offset.Y);
        Assert.IsTrue(editor.IsFocused);
        Assert.IsNull(editor.CornerPart);

        app.PressKey(Key.G, Ctrl);
        app.Type("150");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.AreEqual((150, 1), (editor.Line, editor.Column));
        Assert.IsTrue(editor.IsFocused);
        Assert.IsNull(editor.CornerPart);
    }

    [TestMethod]
    [DataRow("0", 1, 1, true)]
    [DataRow("2x", 2, 1, true)]
    [DataRow("-3", 1, 1, true)]
    [DataRow("2:", 2, 1, false)]
    [DataRow("2, 3", 2, 3, false)]
    [DataRow("99999999999999", 4, 1, false)]
    public void TheLineBar_ReadsNumbers(string text, int line, int column, bool isWrong)
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.PressKey(Key.G, Ctrl);
        app.Type(text);
        Assert.AreEqual((line, column), (editor.Line, editor.Column));
        Assert.AreEqual(isWrong, ((LineBar)editor.CornerPart!).LinePart.Error is not null);
    }

    /// <summary>Who presses into the text has found the place. After a change nobody goes back to a place of another text.</summary>
    [TestMethod]
    public void TheLineBar_GoesWithTheUser()
    {
        var (app, editor) = Start(Text);
        using var _ = app;
        app.PressKey(Key.G, Ctrl);
        app.Type("3");
        app.Run(() => editor.Document.Insert(0, "x"));
        app.PressKey(Key.Escape);
        Assert.AreEqual(3, editor.Line);

        app.PressKey(Key.G, Ctrl);
        app.Type("2");
        app.Run(() => editor.Focus());
        app.Turn();
        Assert.IsNull(editor.CornerPart);
        Assert.AreEqual(2, editor.Line);

        // One bar takes the place of the other one, and the search ends.
        app.PressKey(Key.F, Ctrl);
        app.Type("two");
        app.PressKey(Key.G, Ctrl);
        Assert.IsInstanceOfType<LineBar>(editor.CornerPart);
        Assert.IsNull(editor.Search);
        app.PressKey(Key.F, Ctrl);
        Assert.IsInstanceOfType<FindBar>(editor.CornerPart);
        Assert.AreEqual("Two", Bar(editor).SearchPart.Text, "It begins with what is selected.");
    }

    [TestMethod]
    public void HotReload_KeepsTheBar()
    {
        CodeEditor? editor = null;
        var document = new TextDocument(Text);
        using var app = new TestApplication(() => new Window("Test") { Content = editor = new CodeEditor(document) });
        app.Activate();
        app.Resize(new SizeF64(600, 300));
        app.PressKey(Key.Tab);
        app.PressKey(Key.H, Ctrl);
        app.Type("TWO");
        app.Find(Role.ToggleButton, "Match case").Click();
        app.PressKey(Key.Tab);
        app.Type("2");
        var old = editor;
        app.Run(() => HotReload.Reload(app.Application));
        Assert.AreNotSame(old, editor);
        var bar = Bar(editor!);
        Assert.AreEqual(("TWO", "2", true, true), (bar.SearchPart.Text, bar.ReplacePart.Text, bar.MatchesCase, bar.Replaces));
        Assert.AreEqual(TextSearchOptions.MatchesCase, editor!.Search!.Options);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ADoneSearch_NeedsNothing()
    {
        // A platform that reads the text around the caret gets a new string for each move of it.
        var options = new TestOptions();
        var editor = new CodeEditor(new TextDocument(string.Concat(Enumerable.Repeat("some {text} with a word\n", 500))));
        using var app = DocumentEditorTests.Start(editor, options with { Features = options.Features & ~PlatformFeatures.TextAroundCaret });
        app.Run(() => editor.Search = new TextSearch("word", TextSearchOptions.None));
        Wait(app, editor);
        app.FinishMotion();
        var (line, isDown) = (0, true);
        Move();
        Move();
        Assert.AreEqual(0, app.Allocations(Move));

        void Move()
        {
            for (var i = 0; i < 20; i++)
            {
                (line, isDown) = (isDown ? line + 1 : line - 1, isDown ? line < 19 : line <= 1);
                app.PressKey(isDown ? Key.Down : Key.Up);
            }
        }
    }

    private static FindBar Bar(CodeEditor editor) => (FindBar)editor.CornerPart!;

    private static (int, int) Selected(CodeEditor editor) => (editor.MainCaret.Start, editor.MainCaret.End);

    private static string Count(TestApplication app) => app.Find(Role.Status).Node.Name ?? "";

    private static void Wait(TestApplication app, CodeEditor editor) => app.WaitUntil(() => editor.Matches!.IsRight && editor.SearchStatus == TextSearchStatus.Done);

    private static (TestApplication App, CodeEditor Editor) Start(string text)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var editor = new CodeEditor(new TextDocument(text));
        return (DocumentEditorTests.Start(editor), editor);
    }
}
