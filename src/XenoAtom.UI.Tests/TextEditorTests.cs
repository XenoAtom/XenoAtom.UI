// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.IO.Compression;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The caret, the selection and what a key deletes, in all scripts.</summary>
[TestClass]
public sealed class TextEditorTests
{
    // Unicode has a file with texts and the places where a person would say that a character ends.
    [TestMethod]
    public void Characters_EndWhereUnicodeSays()
    {
        using var app = new EditorApp();
        var count = 0;
        foreach (var (text, ends, line) in ReadUnicodeFile("GraphemeBreakTest.txt.br"))
        {
            var editor = app.Create(text, isMultiline: true);
            editor.Select(0, new TextPosition(0));
            var places = new List<int> { 0 };
            while (editor.Selection.Caret.Index < text.Length)
            {
                var from = editor.Selection.Caret.Index;
                Assert.IsLessThan(200, places.Count, line);

                // Delete goes through the text and not over the screen: some of the texts go from right to left.
                editor.Delete(CaretMove.Right, default);
                places.Add(from + text.Length - editor.Text.Length);
                editor = app.Create(text, isMultiline: true);
                editor.Select(places[^1], new TextPosition(places[^1]));
            }

            CollectionAssert.AreEqual(ends, places, line);
            count++;
        }

        Assert.AreEqual(853, count);
    }

    // The caret of the layout, on the screen from left to right.
    [TestMethod]
    public void Caret_StopsOnlyWhereACharacterEnds()
    {
        using var app = new EditorApp();
        foreach (var (text, ends, line) in ReadUnicodeFile("GraphemeBreakTest.txt.br"))
        {
            var editor = app.Create(text, isMultiline: true);
            for (var i = 0; i < 2 * text.Length; i++)
            {
                editor.Move(CaretMove.Right, extends: false, stopsAtWordEnd: false);
                Assert.Contains(editor.Selection.Caret.Index, ends, line);
            }
        }
    }

    [TestMethod]
    public void Words_EndWhereUnicodeSays()
    {
        using var app = new EditorApp();
        var count = 0;
        foreach (var (text, ends, line) in ReadUnicodeFile("WordBreakTest.txt.br"))
        {
            var editor = app.Create(text, isMultiline: true);
            var places = new List<int> { 0 };
            while (places[^1] < text.Length)
            {
                var word = editor.GetWord(places[^1]);
                Assert.AreEqual(places[^1], word.Start, line);
                places.Add(word.End);
            }

            CollectionAssert.AreEqual(ends, places, line);
            count++;
        }

        Assert.AreEqual(1944, count);
    }

    // A stop is marked by a line.
    [TestMethod]
    [DataRow("|one|, |two  |three|", false)]
    [DataRow("|one| two| three|", true, DisplayName = "one two three, Mac")]
    [DataRow("|a|, b|", true)]
    [DataRow("|a|, |b|", false)]
    [DataRow("|don't |3.14 |😀|", false)]
    [DataRow("|日|本|語|", false, DisplayName = "Without a dictionary each sign is a word")]
    public void MoveByWord_StopsWhereTheSystemDoes(string stops, bool isMac)
    {
        using var app = new EditorApp();
        var text = stops.Replace("|", "");
        var expected = new List<int>();
        foreach (var part in stops.Split('|')[1..^1].Prepend(""))
        {
            expected.Add((expected.Count == 0 ? 0 : expected[^1]) + part.Length);
        }

        var editor = app.Create(text);
        editor.Select(0, new TextPosition(0));
        var places = new List<int> { 0 };
        while (editor.Selection.Caret.Index < text.Length)
        {
            editor.Move(CaretMove.WordRight, extends: false, isMac);
            places.Add(editor.Selection.Caret.Index);
        }

        CollectionAssert.AreEqual(expected, places);

        // Back it stops at the start of each word, on each system.
        for (var last = text.Length; last > 0; last = editor.Selection.Caret.Index)
        {
            editor.Move(CaretMove.WordLeft, extends: false, isMac);
            Assert.IsLessThan(last, editor.Selection.Caret.Index);
            Assert.IsFalse(char.IsWhiteSpace(text[editor.Selection.Caret.Index]));
        }
    }

    [TestMethod]
    [DataRow("a", "", DisplayName = "Letter")]
    [DataRow("e\u0301", "", DisplayName = "Latin with an accent")]
    [DataRow("🇩🇪", "", DisplayName = "Flag")]
    [DataRow("👨‍👩‍👧", "", DisplayName = "Family")]
    [DataRow("👍🏽", "", DisplayName = "Skin")]
    [DataRow("❤️", "", DisplayName = "Heart with a color")]
    [DataRow("कि", "क", DisplayName = "Hindi: only the vowel")]
    [DataRow("กำ", "ก", DisplayName = "Thai: only the vowel")]
    [DataRow("بَ", "ب", DisplayName = "Arabic: only the vowel")]
    [DataRow("한", "", DisplayName = "Korean")]
    [DataRow("\r\n", "", DisplayName = "Line break")]
    public void Backspace_DeletesWhatAPersonSees(string character, string rest)
    {
        using var app = new EditorApp();
        var editor = app.Create("x" + character, isMultiline: true);
        editor.Select(1 + character.Length, new TextPosition(1 + character.Length));
        Assert.IsTrue(editor.Delete(CaretMove.Left, default));
        Assert.AreEqual("x" + rest, editor.Text.ToString());

        // Delete always takes all of it.
        editor = app.Create("x" + character + "y", isMultiline: true);
        editor.Select(1, new TextPosition(1));
        editor.Delete(CaretMove.Right, default);
        Assert.AreEqual("xy", editor.Text.ToString());
    }

    // Left and right are those of the screen.
    [TestMethod]
    public void Arrows_GoOverTheScreen_AlsoFromRightToLeft()
    {
        using var app = new EditorApp();
        var editor = app.Create("ab אבג cd");
        editor.Select(0, new TextPosition(0));
        var last = double.NegativeInfinity;
        for (var i = 0; i < 9; i++)
        {
            editor.Move(CaretMove.Right, extends: false, stopsAtWordEnd: false);
            var place = editor.Layout.GetCaret(editor.SeenCaret!.Value).Left;
            Assert.IsGreaterThan(last, place);
            last = place;
        }

        Assert.AreEqual(9, editor.Selection.Caret.Index);

        // In a line from right to left, the right arrow goes back in the text, and the start is at the right.
        editor = app.Create("אבג דהו");
        editor.Select(0, new TextPosition(0));
        editor.Move(CaretMove.Right, extends: false, stopsAtWordEnd: false);
        Assert.AreEqual(0, editor.Selection.Caret.Index);
        editor.Move(CaretMove.Left, extends: false, stopsAtWordEnd: false);
        Assert.AreEqual(1, editor.Selection.Caret.Index);
        editor.Move(CaretMove.WordLeft, extends: false, stopsAtWordEnd: false);
        Assert.AreEqual(4, editor.Selection.Caret.Index);
        editor.Move(CaretMove.WordRight, extends: true, stopsAtWordEnd: false);
        Assert.AreEqual((4, 0), (editor.Selection.Anchor, editor.Selection.Caret.Index));

        // An arrow without Shift ends at the side of the selection to which it points: the right one is the start.
        editor.Move(CaretMove.Right, extends: false, stopsAtWordEnd: false);
        Assert.AreEqual(new EditorSelection(0), editor.Selection with { Caret = new TextPosition(editor.Selection.Caret.Index) });
    }

    [TestMethod]
    public void Lines_KeepTheColumn()
    {
        using var app = new EditorApp();
        var editor = app.Create("a long line\nb\nanother line", isMultiline: true);
        editor.Select(8, new TextPosition(8));
        editor.Move(CaretMove.Down, extends: false, stopsAtWordEnd: false);
        Assert.AreEqual(13, editor.Selection.Caret.Index);
        editor.Move(CaretMove.Down, extends: false, stopsAtWordEnd: false);
        var third = editor.Layout.GetCaret(editor.SeenCaret!.Value).Left;
        Assert.IsLessThan(8, Math.Abs(third - editor.Layout.GetCaret(new TextPosition(8)).Left));
        editor.Move(CaretMove.Down, extends: true, stopsAtWordEnd: false);
        Assert.AreEqual(editor.Text.Length, editor.Selection.Caret.Index);
        editor.Move(CaretMove.PageUp, extends: false, stopsAtWordEnd: false);
        editor.Move(CaretMove.PageUp, extends: false, stopsAtWordEnd: false);
        editor.Move(CaretMove.PageUp, extends: false, stopsAtWordEnd: false);
        Assert.AreEqual(0, editor.Selection.Caret.Index);
        Assert.AreEqual(new TextRange(0, 12), editor.GetLine(new TextPosition(3)));
    }

    [TestMethod]
    public void Insert_CleansTheText_AndKeepsTheLimit()
    {
        using var app = new EditorApp();
        var editor = app.Create("");
        editor.Insert("a\r\nb\tc\u0007\u0000d\u2028e", EditKind.Other, default);
        Assert.AreEqual("a b cd e", editor.Text.ToString());
        editor = app.Create("", isMultiline: true);
        editor.Insert("a\r\nb\rc\td", EditKind.Other, default);
        Assert.AreEqual("a\nb\nc\td", editor.Text.ToString());

        // A character that does not fit completely stays out.
        editor = app.Create("abc");
        editor.MaxLength = 5;
        editor.SelectAll();
        Assert.IsTrue(editor.Insert("1234👍🏽", EditKind.Other, default));
        Assert.AreEqual("1234", editor.Text.ToString());
        Assert.IsTrue(editor.Insert("56", EditKind.Other, default));
        Assert.IsFalse(editor.Insert("7", EditKind.Other, default));
        Assert.AreEqual("12345", editor.Text.ToString());

        // The app can set a longer one. Then only deleting works.
        editor.Load("a longer text");
        editor.SelectAll();
        editor.Move(CaretMove.TextEnd, extends: false, stopsAtWordEnd: false);
        Assert.IsFalse(editor.Insert("7", EditKind.Other, default));
        Assert.IsTrue(editor.Delete(CaretMove.WordLeft, default));
        Assert.AreEqual("a longer ", editor.Text.ToString());
    }

    [TestMethod]
    public void Secret_TellsNoWords_AndCountsWhatAPersonSees()
    {
        using var app = new EditorApp();
        var secret = new SecretText();
        secret.Load("ab 👍🏽c");
        var editor = app.Create(secret);
        Assert.AreEqual("•••••", editor.Layout.Text.ToString());
        editor.Select(0, new TextPosition(0));
        editor.Move(CaretMove.WordRight, extends: false, stopsAtWordEnd: true);
        Assert.AreEqual(secret.Length, editor.Selection.Caret.Index);
        Assert.AreEqual(new TextRange(0, secret.Length), editor.GetWord(1));
        editor.Move(CaretMove.Left, extends: false, stopsAtWordEnd: true);
        editor.Move(CaretMove.Left, extends: false, stopsAtWordEnd: true);
        Assert.AreEqual(3, editor.Selection.Caret.Index);
        editor.Delete(CaretMove.WordRight, default);
        Assert.AreEqual("ab ", secret.Characters.ToString());
        Assert.IsFalse(editor.Undo());
    }

    private static IEnumerable<(string Text, List<int> Ends, string Line)> ReadUnicodeFile(string name)
    {
        using var file = new StreamReader(new BrotliStream(typeof(TextEditorTests).Assembly.GetManifestResourceStream(name)!, CompressionMode.Decompress));
        while (file.ReadLine() is { } line)
        {
            var content = line.Split('#')[0].Trim();
            if (content.Length == 0)
            {
                continue;
            }

            var (text, ends) = ("", new List<int>());
            foreach (var part in content.Split(' '))
            {
                if (part == "÷")
                {
                    ends.Add(text.Length);
                }
                else if (part != "×")
                {
                    text += char.ConvertFromUtf32(int.Parse(part, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                }
            }

            yield return (text, ends, line);
        }
    }

    /// <summary>An application for its fonts.</summary>
    private sealed class EditorApp : IDisposable
    {
        private readonly TestApplication _app = new(() => new Window("Test"));

        public TextEditor Create(string text, bool isMultiline = false) => Create(new TextDocument(text), isMultiline);

        public TextEditor Create(EditorText text, bool isMultiline = false) => new(text)
        {
            IsMultiline = isMultiline,
            IsSecret = text is SecretText,
            Look = new EditorLook(_app.Application.Texts, Theme.Nocturne.Sizes.GetText(TextKind.Body), double.PositiveInfinity, IsAtRight: false),
        };

        public void Dispose() => _app.Dispose();
    }
}
