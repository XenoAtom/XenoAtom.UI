// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Characters that are long, that have no room, or that stand in a row in which only the start says how they belong together.</summary>
[TestClass]
public sealed class TextEditorEdgeTests
{
    [TestMethod]
    public void CharacterWithoutRoom_DoesNotDeleteTheSelection()
    {
        var editor = new TextEditor(new FieldDocument("a")) { MaxLength = 1 };
        editor.SelectAll();
        editor.Insert("😀", EditKind.Typing, default);
        Assert.AreEqual("a", editor.Text.ToString());
    }

    [TestMethod]
    public void LineBreakOfTwoCharacters_IsOneForTheCaret()
    {
        var box = new TextBox().Text("a\r\nb");
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        Assert.AreEqual(3, box.Editor.Selection.Caret.Index);

        // It is as wide as one space.
        var spaced = new TextBox().Text("a b");
        app.Run(() => app.Window.Content = spaced);
        Assert.AreEqual(spaced.Editor.Layout.Width, box.Editor.Layout.Width, 1e-6);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LongCharacter_IsDeletedAsAWhole(bool isBackspace)
    {
        var text = "😀" + new string('\u0301', 700);
        var editor = new TextEditor(new FieldDocument(text));
        var index = isBackspace ? text.Length : 0;
        editor.Select(index, new TextPosition(index));
        Assert.IsTrue(editor.Delete(isBackspace ? CaretMove.Left : CaretMove.Right, default));
        Assert.AreEqual(0, editor.Text.Length);
    }

    [TestMethod]
    public void StartOfACharacter_IsTheOneOfTheWholeText()
    {
        // The search looks only at a part of the text. Rows of flags are the hard case: which two belong together depends on the start of the row.
        string[] parts = ["a", "é", "e\u0301", "\u0301", "🇫🇷", "🇫", "👩\u200D👩\u200D👧", "\u200D", "漢", "か", "か\u3099", "한", "\u1112\u1161", "क्षि", "\u0600", "\r\n", "\r", "\n", " ", "©\uFE0F", "😀", "\uD83D"];
        var random = new Random(7);
        for (var round = 0; round < 300; round++)
        {
            var text = "";
            while (text.Length < 400)
            {
                // The same one many times in a row, so that it is longer than the first look.
                text += string.Concat(Enumerable.Repeat(parts[random.Next(parts.Length)], random.Next(4) == 0 ? random.Next(100) : 1));
            }

            var boundaries = new TextBoundaries[text.Length + 1];
            TextAnalysis.GetBoundaries(text, TextBoundaries.Character, boundaries);
            var editor = new TextEditor(new FieldDocument(text));
            var expected = 0;
            for (var i = 0; i < text.Length; i++)
            {
                expected = (boundaries[i] & TextBoundaries.Character) != 0 ? i : expected;
                Assert.AreEqual(expected, editor.FindCharacterStart(i), $"Round {round}, place {i}");
            }
        }
    }

    [TestMethod]
    [DataRow("👨\u200D👩\u200D👧", 0, 0, 2, "")]
    [DataRow("🇺🇸x", 0, 0, 1, "x")]
    [DataRow("🇺🇸x", 4, 1, 0, "x")]
    [DataRow("hello", 3, -1, 0, "hello")]
    [DataRow("hello", 3, 0, -1, "hello")]
    [DataRow("hello", 3, int.MaxValue, int.MaxValue, "")]
    public void DeleteAround_TakesWholeCharacters_AndNoWrongNumbers(string text, int caret, int before, int after, string rest)
    {
        var editor = new TextEditor(new FieldDocument(text));
        editor.Select(caret, new TextPosition(caret));
        editor.DeleteAround(before, after, default);
        Assert.AreEqual(rest, editor.Text.ToString());
    }

    [TestMethod]
    [DataRow(32)]
    [DataRow(128)]
    [DataRow(256)]
    [DataRow(512)]
    [DataRow(1024)]
    public void PairAtTheEndOfALook_BelongsToItsCharacter(int look)
    {
        // The last sign of the character is a pair, and only its first half is in the part that is looked at first.
        var character = "a" + new string('\u0301', look - 2) + "\U000E0100";
        var editor = new TextEditor(new FieldDocument(character + "b"));
        editor.Select(0, new TextPosition(0));
        editor.Delete(CaretMove.Right, default);
        Assert.AreEqual("b", editor.Text.ToString());

        editor = new TextEditor(new FieldDocument("x")) { MaxLength = look - 1 };
        editor.SelectAll();
        Assert.IsFalse(editor.Insert(character, EditKind.Other, default));
        Assert.AreEqual("x", editor.Text.ToString());
    }
}
