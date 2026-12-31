// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What an app says about the text of an editor.</summary>
[TestClass]
public sealed class EditorNotesTests
{
    private const string Text = "one two\nthree four\nfive\nsix seven\neight";

    [TestMethod]
    public void Notes_GoWithTheText()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.SetNotes("test", [Error("four"), Error("two"), new EditorNote(19, 0, EditorNoteKind.Bookmark)]));
        Assert.AreEqual("two|four|", Show(editor));

        // Before it, inside it, at its start and at its end.
        app.Run(() => editor.Document.Replace(0, 0, "zero\n"));
        Assert.AreEqual("two|four|", Show(editor));
        Assert.AreEqual(3, editor.Document.GetLineIndex(editor.Notes[2].Start), "The bookmark is at the same line.");
        app.Run(() => editor.Document.Replace(Find(editor, "four") + 2, 0, "--"));
        Assert.AreEqual("two|fo--ur|", Show(editor));
        app.Run(() => editor.Document.Replace(Find(editor, "two"), 0, "<"));
        app.Run(() => editor.Document.Replace(Find(editor, "two") + 3, 0, ">"));
        Assert.AreEqual("two|fo--ur|", Show(editor));

        // What is about a word goes with the word, and what is about a line stays there.
        app.Run(() => editor.Document.Replace(Find(editor, "two"), 3, ""));
        Assert.AreEqual("fo--ur|", Show(editor));
        app.Run(() => editor.Document.Replace(editor.Document.GetLine(3).Start, 0, "// "));
        Assert.AreEqual(editor.Document.GetLine(3).Start, editor.Notes[1].Start);

        // Another text has none of them.
        app.Run(() => editor.Document = new TextDocument(Text));
        app.Turn();
        Assert.IsTrue(editor.Notes.IsEmpty);
    }

    [TestMethod]
    public void ASource_TakesThePlaceOfItsOwnNotesOnly()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.SetNotes("compiler", [Error("five"), Error("one")]));
        app.Run(() => editor.SetNotes("git", [new EditorNote(8, 10, EditorNoteKind.Added)]));
        Assert.AreEqual("one|three four|five", Show(editor));
        app.Run(() => editor.SetNotes("compiler", [Error("six")]));
        Assert.AreEqual("three four|six", Show(editor));
        app.Run(() => editor.SetNotes("compiler", []));
        app.Run(() => editor.SetNotes("nobody", []));
        Assert.AreEqual("three four", Show(editor));

        Assert.ThrowsExactly<ArgumentException>(() => editor.SetNotes("", []));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.SetNotes("git", [new EditorNote(0, Text.Length + 1, EditorNoteKind.Error)]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => editor.SetNotes("git", [new EditorNote(-1, 1, EditorNoteKind.Error)]));
        Assert.AreEqual("three four", Show(editor));
    }

    [TestMethod]
    public void NotesOfAnOldText_GoToTheirPlacesOfNow()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        using var app = DocumentEditorTests.Start(editor);
        var snapshot = editor.Document.CurrentSnapshot;
        var note = Error("five");
        app.Run(() => editor.Document.Replace(0, 3, "first line\nsecond"));
        app.Run(() => Assert.IsTrue(editor.SetNotes("compiler", [note], snapshot)));
        Assert.AreEqual("five", Show(editor));

        // Nobody knows the places in another document.
        app.Run(() =>
        {
            editor.Document = new TextDocument("short");
            editor.Document.Insert(0, "very ");
            editor.Document.Insert(0, "a ");
        });
        app.Turn();
        app.Run(() => Assert.IsFalse(editor.SetNotes("compiler", [note], snapshot)));
    }

    [TestMethod]
    public void TheMarginOfSigns_ComesWithTheFirstNote_AndStays()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        using var app = DocumentEditorTests.Start(editor);
        app.Turn();
        var width = editor.Surface.Places.MarginWidth;
        app.Run(() => editor.SetNotes("compiler", [Error("three"), new EditorNote(9, 1, EditorNoteKind.Warning), new EditorNote(0, 18, EditorNoteKind.Changed), new EditorNote(24, 0, EditorNoteKind.Removed)]));
        app.Turn();
        var wide = editor.Surface.Places.MarginWidth;
        Assert.IsGreaterThan(width + 10, wide);

        var signs = new EditorLineSigns[5];
        ((EditorSigns)editor.Margins[0]).GetSigns(signs);
        Assert.AreEqual((null, EditorNoteKind.Changed, false), (signs[0].Sign, signs[0].Change!.Value, signs[0].IsAfterRemoved));
        Assert.AreEqual((EditorNoteKind.Error, EditorNoteKind.Changed, false), (signs[1].Sign!.Value, signs[1].Change!.Value, signs[1].IsAfterRemoved));
        Assert.AreEqual((null, null, false), (signs[2].Sign, signs[2].Change, signs[2].IsAfterRemoved));
        Assert.AreEqual((null, null, true), (signs[3].Sign, signs[3].Change, signs[3].IsAfterRemoved));
        Assert.ThrowsExactly<ArgumentException>(() => ((EditorSigns)editor.Margins[0]).GetSigns(new EditorLineSigns[4]));

        // The text does not jump to the side when the last error is repaired.
        app.Run(() => editor.SetNotes("compiler", []));
        app.Turn();
        Assert.AreEqual(wide, editor.Surface.Places.MarginWidth);
    }

    /// <summary>A sign stays at the start of its line, and an error goes with its word.</summary>
    [TestMethod]
    public void TwoNotesAtOnePlace_StayInOrder()
    {
        var editor = new CodeEditor(new TextDocument("alpha\nbeta\ngamma"));
        editor.SetNotes("app", [new EditorNote(6, 4, EditorNoteKind.Error), new EditorNote(6, 0, EditorNoteKind.Bookmark)]);
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.Document.Insert(6, "new\n"));
        app.Turn();
        var signs = new EditorLineSigns[4];
        ((EditorSigns)editor.Margins[0]).GetSigns(signs);
        Assert.AreEqual((null, EditorNoteKind.Bookmark, EditorNoteKind.Error), (signs[0].Sign, signs[1].Sign!.Value, signs[2].Sign!.Value));
    }

    [TestMethod]
    public void F8_GoesToTheNextProblem_AndSaysIt()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        using var app = DocumentEditorTests.Start(editor);
        app.PressKey(Key.F8);
        Assert.AreEqual((1, 1), (editor.Line, editor.Column), "There is none.");
        app.Run(() => editor.SetNotes("compiler", [Error("four"), Error("six"), new EditorNote(19, 0, EditorNoteKind.Bookmark)]));
        app.PressKey(Key.F8);
        Assert.AreEqual((2, 7), (editor.Line, editor.Column));
        app.PressKey(Key.F8);
        Assert.AreEqual((4, 1), (editor.Line, editor.Column), "The bookmark is no problem.");
        app.PressKey(Key.F8);
        Assert.AreEqual((2, 7), (editor.Line, editor.Column), "After the last one comes the first one.");
        app.PressKey(Key.F8, KeyModifiers.Shift);
        Assert.AreEqual((4, 1), (editor.Line, editor.Column));

        // Without a problem it goes to the bookmarks.
        app.Run(() => editor.SetNotes("compiler", [new EditorNote(19, 0, EditorNoteKind.Bookmark)]));
        app.PressKey(Key.F8);
        Assert.AreEqual((3, 1), (editor.Line, editor.Column));
    }

    [TestMethod]
    public void AScreenReader_HearsWhatIsWrongInTheLine()
    {
        var editor = new CodeEditor(new TextDocument(Text)) { Name = "Code" };
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.SetNotes("compiler", [Error("three"), Error("four"), new EditorNote(8, 1, EditorNoteKind.Information) { Text = "Not used" }]));
        app.Turn();
        Assert.IsNull(app.Find(Role.TextBox).Node.Error);
        app.PressKey(Key.Down);
        app.Turn();
        Assert.AreEqual(("Wrong: three. Wrong: four", "Not used. Press Esc and then Tab to leave the editor"), (app.Find(Role.TextBox).Node.Error, app.Find(Role.TextBox).Node.Help));
    }

    [TestMethod]
    public void APress_OnThePlaceOfASign_IsForTheApp()
    {
        var editor = new CodeEditor(new TextDocument(Text));
        using var app = DocumentEditorTests.Start(editor);
        app.Run(() => editor.SetNotes("marks", []));
        app.Turn();
        var origin = editor.Margins[0].GetPositionInWindow();
        var point = new PointF64(origin.X + 8, DocumentEditorTests.GetPoint(editor, 2, 0).Y);
        Press();
        Assert.AreEqual("five\n", editor.GetSelectedText(), "It selects the line as beside other margins.");

        var pressed = new List<int>();
        app.Run(() =>
        {
            editor.SelectRange(0, 0);
            editor.SignPressed += (_, e) =>
            {
                pressed.Add(e.Value);
                e.IsHandled = true;
            };
        });
        Press();
        CollectionAssert.AreEqual(new[] { 3 }, pressed);
        Assert.AreEqual("", editor.GetSelectedText());

        void Press()
        {
            app.Advance(TimeSpan.FromSeconds(1));
            DocumentEditorTests.Press(app, point);
            DocumentEditorTests.Release(app, point);
        }
    }

    /// <summary>What an app says behind a line can be read, and the code is louder.</summary>
    [TestMethod]
    public void TheTextBehindALine_IsQuieterThanTheCode()
    {
        foreach (var theme in new[] { Theme.Aubade, Theme.Nocturne, Theme.Marcato })
        {
            var plate = theme[ThemeColor.Plate];
            var code = ThemeColors.GetContrast(theme[ThemeColor.Ink], plate);
            foreach (var kind in Enum.GetValues<EditorNoteKind>())
            {
                var ink = theme[TimbreEditorPart.Default.GetLineTextColor(kind)];
                Assert.IsLessThan(code * .8, ThemeColors.GetContrast(ink, plate), $"{kind} in {theme.Name}");
                Assert.IsGreaterThanOrEqualTo(4.5, ThemeColors.GetContrast(ink, ContrastTests.Over(TimbreEditorPart.GetActiveLineColor(theme), plate)), $"{kind} in {theme.Name}");
            }
        }
    }

    [TestMethod]
    public void HotReload_KeepsTheNotes()
    {
        CodeEditor? editor = null;
        var document = new TextDocument(Text);
        using var app = new TestApplication(() => new Window("Test") { Content = editor = new CodeEditor(document) });
        app.Activate();
        app.Resize(new SizeF64(600, 300));
        app.Run(() => editor!.SetNotes("compiler", [Error("three")]));
        var old = editor;
        app.Run(() => HotReload.Reload(app.Application));
        app.Turn();
        Assert.AreNotSame(old, editor);
        Assert.AreEqual("three", Show(editor!));
        Assert.AreEqual(1, editor!.Margins.ToArray().Count(static margin => margin is EditorSigns));
    }

    [TestMethod]
    [DoNotParallelize]
    public void Notes_NeedNoMemoryWhileTheTextIsScrolled()
    {
        var options = new TestOptions();
        var text = string.Concat(Enumerable.Repeat("some {text} with a word\n", 500));
        var editor = new CodeEditor(new TextDocument(text));
        using var app = DocumentEditorTests.Start(editor, options with { Features = options.Features & ~PlatformFeatures.TextAroundCaret });
        var notes = Enumerable.Range(0, 500).Select(static i => new EditorNote(i * 24, 4 + (i % 9), (EditorNoteKind)(i % 8)) { Text = "Wrong", LineText = i % 3 == 0 ? "something" : null }).ToArray();
        app.Run(() => editor.SetNotes("compiler", notes));
        app.FinishMotion();
        var (line, isDown) = (0, true);
        Move();
        Move();
        Assert.AreEqual(0, app.Allocations(Move));

        void Move()
        {
            for (var i = 0; i < 60; i++)
            {
                (line, isDown) = (isDown ? line + 1 : line - 1, isDown ? line < 59 : line <= 1);
                app.PressKey(isDown ? Key.Down : Key.Up);
            }
        }
    }

    private static EditorNote Error(string word) => new(Text.IndexOf(word, StringComparison.Ordinal), word.Length, EditorNoteKind.Error) { Text = $"Wrong: {word}" };

    private static int Find(CodeEditor editor, string word) => editor.Document.ToString().IndexOf(word, StringComparison.Ordinal);

    private static string Show(CodeEditor editor)
    {
        var (text, shown) = (editor.Document.ToString(), new List<string>());
        foreach (var note in editor.Notes)
        {
            shown.Add(text[note.Start..note.End]);
        }

        return string.Join('|', shown);
    }
}
