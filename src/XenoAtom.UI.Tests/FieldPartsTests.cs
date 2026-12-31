// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>A field with a very long text has glyphs only near its caret. In each other way it is a field as all others.</summary>
[TestClass]
[DoNotParallelize]
public sealed class FieldPartsTests
{
    private const double Room = 300;

    private static readonly string[] s_words = ["one", "two,", "a", "longer", "word-with-signs", "e\u0301te\u0301", "👩‍👩‍👧", "3.14", " ", "...", "中文字", "\t", "Straße", "\r\n", "i"];
    private static readonly string[] s_hebrew = ["שלום", "עולם", "א", "טוב", "מאוד,", "ספר"];

    /// <summary>What a person does in parts and in one whole layout has to be the same, as long as all words go in one direction.</summary>
    [TestMethod]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, false)]
    [DataRow(4, true)]
    [DataRow(5, true)]
    [DataRow(107, false)]
    [DataRow(124, false)]
    public void AllMoves_GoWhereTheyGoInOneLayout(int seed, bool isHebrew)
    {
        using var app = new TestApplication(() => new Window("Test"));
        var random = new Random(seed);
        var text = CreateText(random, isHebrew ? s_hebrew : s_words, 5000);
        var (whole, parts) = (Create(app, text, int.MaxValue), Create(app, text, 0));
        Assert.IsNull(whole.Parts);
        Assert.IsNotNull(parts.Parts);
        Assert.AreEqual(isHebrew, parts.Parts.IsRightToLeft);
        var (left, wholeLeft) = (0.0, 0.0);
        for (var i = 0; i < 600; i++)
        {
            if (whole.Text.Length < 2500)
            {
                // Most of it was deleted.
                text = CreateText(random, isHebrew ? s_hebrew : s_words, 5000);
                whole.Load(text);
                parts.Load(text);
            }

            var what = Act(random, whole, parts, isHebrew);
            if (whole.ShownLength < 1000)
            {
                continue;
            }

            Assert.AreEqual(whole.Text.ToString(), parts.Text.ToString(), what);
            Assert.AreEqual(whole.Selection.Anchor, parts.Selection.Anchor, what);
            Assert.AreEqual(whole.Selection.Caret.Index, parts.Selection.Caret.Index, what);
            Assert.AreEqual(whole.ShownLength, whole.Layout.Text.Length, what);

            // The caret is seen, and the letters around it stand where they stand in the whole.
            var caret = parts.SeenCaret!.Value;
            left = parts.Parts!.Show(left + parts.TakeShift(), Room, caret, isAtRight: false);
            var place = parts.GetCaret(caret).Left;
            Assert.IsInRange(-1e-6, Room + 1e-6, left + place, what);
            var origin = whole.GetCaret(whole.SeenCaret!.Value).Left - place;
            var last = wholeLeft;
            wholeLeft = left - origin;

            // Nothing empty is seen at the ends. The width of a layout does not count the spaces at its end, and the caret does.
            var end = whole.GetCaret(new TextPosition(whole.ShownLength) { IsAfterPrevious = true }).Left;
            var (least, most) = (Room - Math.Max(whole.Layout.Width, end), -Math.Min(0, end));
            Assert.IsInRange(least - 1e-6, most + 1e-6, wholeLeft, what);

            // A key moves the text only when the caret would not be seen. Undo can change a part that is far away. From right to left one layout holds what is behind the caret, and the parts
            // hold what is before it, as in the other direction.
            if (!isHebrew && what is not ("undo" or "redo"))
            {
                var seen = whole.GetCaret(whole.SeenCaret!.Value).Left;
                Assert.AreEqual(Math.Clamp(Math.Clamp(last, -seen, Room - seen), least, most), wholeLeft, 1e-6, what);
            }
            foreach (var segment in parts.GetSegments(-left, Room - left))
            {
                var letters = segment.Layout.Text;
                Assert.IsTrue(letters.SequenceEqual(whole.Layout.Text.Slice(segment.Start, letters.Length)), what);
            }

            // Not at the caret, where a very small part of a pixel decides.
            for (var x = .37; x <= Room; x += Room / 7)
            {
                var (hit, expected) = (parts.HitTest(new PointF64(x - left, 5)), whole.HitTest(new PointF64(x - wholeLeft, 5)));
                Assert.AreEqual(expected.Position.Index, hit.Position.Index, $"{what} at {x}");
                Assert.AreEqual(expected.Character, hit.Character, $"{what} at {x}");
                Assert.AreEqual(whole.GetCaret(expected.Position).Left - origin, parts.GetCaret(hit.Position).Left, 1e-6, $"{what} at {x}");
                Assert.AreEqual(whole.GetWord(expected.Character.Start), parts.GetWord(hit.Character.Start), $"{what} at {x}");
            }

            // What is selected is seen as it is in the whole.
            var selected = parts.SeenSelection;
            Assert.AreEqual(GetWidth(whole, whole.SeenSelection, -wholeLeft, Room - wholeLeft, 0), GetWidth(parts, selected, -left, Room - left, 0), 1e-6, what);
        }
    }

    /// <summary>In a text with both directions the caret goes over each character once, and to the end.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void AnArrow_GoesOverEachCharacterOfAMixedText(int seed)
    {
        using var app = new TestApplication(() => new Window("Test"));
        var text = "one " + CreateText(new Random(seed), [.. s_hebrew, "one", "two", "12", "three"], 4500);
        var editor = Create(app, text, 0);
        foreach (var move in (CaretMove[])[CaretMove.Right, CaretMove.Left])
        {
            var seen = new HashSet<int>();
            var steps = 0;
            for (var last = new TextPosition(-1); editor.Selection.Caret != last; steps++)
            {
                last = editor.Selection.Caret;
                seen.Add(last.Index);
                editor.Move(move, extends: false, stopsAtWordEnd: false);
            }

            // At the edge between two directions there are two places for one step.
            Assert.IsGreaterThan(text.Length * 9 / 10, seen.Count);
            Assert.IsLessThan(text.Length * 3 / 2, steps);
            Assert.AreEqual(move == CaretMove.Right ? text.Length : 0, editor.Selection.Caret.Index);
        }
    }

    /// <summary>A word in the other direction stands at the start of a part. The caret has two places there, and the arrow goes over each letter.</summary>
    [TestMethod]
    [DataRow("שלום", 'x', true)]
    [DataRow("abcd", 'א', false)]
    public void AWordInTheOtherDirection_AtTheStartOfAPart(string word, char letter, bool toRight)
    {
        using var app = new TestApplication(() => new Window("Test"));
        var text = new string(letter, 1023) + " " + word + " " + new string(letter, 8000);
        var (whole, parts) = (Create(app, text, int.MaxValue), Create(app, text, 0));
        foreach (var editor in (TextEditor[])[whole, parts])
        {
            editor.Select(1023, new TextPosition(1023));
        }

        for (var i = 0; i < 16; i++)
        {
            foreach (var editor in (TextEditor[])[whole, parts])
            {
                editor.Move(i < 8 == toRight ? CaretMove.Right : CaretMove.Left, extends: false, stopsAtWordEnd: false);
            }

            Assert.AreEqual(whole.Selection.Caret.Index, parts.Selection.Caret.Index, $"{i}");
        }

        // A point beside the edge is at the edge, and not on the other side of the word.
        var edge = parts.FirstLayout.GetCaret(new TextPosition(1024) { IsAfterPrevious = true }).Left;
        parts.Parts!.MoveBase(new TextPosition(0));
        var side = parts.Parts.IsRightToLeft ? 1 : -1;
        var origin = parts.GetSegments(0, 0)[0].X;
        Assert.AreEqual(origin + edge, parts.GetCaret(parts.HitTest(new PointF64(origin + edge + (side * .25), 5)).Position).Left, 1e-6);
    }

    /// <summary>What a cut must not split can be long: a row of flags are pairs from its start on, and a letter can have many accents.</summary>
    [TestMethod]
    [DataRow("flags")]
    [DataRow("accents")]
    [DataRow("many accents")]
    public void ALongCharacter_IsNeverCut(string what)
    {
        using var app = new TestApplication(() => new Window("Test"));
        var start = what switch
        {
            "flags" => "xx" + string.Concat(Enumerable.Repeat("🇫🇷", 600)),
            "accents" => new string('a', 959) + new string('\u0301', 64) + "\U000E0100",
            _ => new string('a', 900) + new string('\u0301', 5000),
        };
        var text = start + new string('b', 3000);
        var (whole, parts) = (Create(app, text, int.MaxValue), Create(app, text, 0));
        foreach (var move in (CaretMove[])[CaretMove.Right, CaretMove.Left, CaretMove.WordRight, CaretMove.WordLeft])
        {
            var place = move is CaretMove.Right or CaretMove.WordRight ? 890 : start.Length + 20;
            foreach (var editor in (TextEditor[])[whole, parts])
            {
                editor.Select(place, new TextPosition(place));
            }

            for (var i = 0; i < 100; i++)
            {
                whole.Move(move, extends: false, stopsAtWordEnd: false);
                parts.Move(move, extends: false, stopsAtWordEnd: false);

                // A word is never longer than a part, so only a whole character counts there.
                var caret = parts.Selection.Caret.Index;
                Assert.AreEqual(caret, parts.FindCharacterStart(caret), $"{move} {i}");
                if (move is CaretMove.Right or CaretMove.Left)
                {
                    Assert.AreEqual(whole.Selection.Caret.Index, caret, $"{move} {i}");
                }
            }
        }
    }

    /// <summary>The first letter says the direction, however far it is.</summary>
    [TestMethod]
    [DataRow(" ")]
    [DataRow("1")]
    [DataRow("、")]
    public void TheDirection_IsTheOneOfTheFirstLetter(string sign)
    {
        using var app = new TestApplication(() => new Window("Test"));
        var editor = Create(app, string.Concat(Enumerable.Repeat(sign, 3100)) + string.Concat(Enumerable.Repeat("שלום עולם ", 100)), 0);
        Assert.IsTrue(editor.Parts!.IsRightToLeft);
        editor.Load(string.Concat(Enumerable.Repeat(sign, 5000)));
        Assert.IsFalse(editor.Parts!.IsRightToLeft);
    }

    /// <summary>A letter that somebody writes or deletes does not move those before it, also when a part ends at another place then, or when the text gets its parts.</summary>
    [TestMethod]
    [DataRow("a cut that moves", 1021, " ")]
    [DataRow("a cut that moves", 1021, "\b")]
    [DataRow("letters", 5000, "b\b")]
    [DataRow("letters", 5000, "\bb")]
    [DataRow("letters", 200, "b\b")]
    [DataRow("letters", 8150, "b\b")]
    [DataRow("hebrew", 5000, "b\b")]
    [DataRow("hebrew", 5000, "\bb")]
    [DataRow("words", 4096, "\b\b\b\b\b\b\b\b\b\b\b\b")]
    public void AKey_LeavesTheTextWhereItIs(string what, int place, string keys)
    {
        var box = new TextBox
        {
            Width = 400,
            Text = what switch
            {
                "letters" => new string('a', TextEditor.LongestWhole + (keys[0] == '\b' ? 1 : 0)),
                "hebrew" => new string('א', TextEditor.LongestWhole + (keys[0] == '\b' ? 1 : 0)),
                "words" => CreateText(new Random(8), ["one", "two", "three"], 12_000),
                _ => new string('x', 970) + " " + new string('a', 50) + "rest " + new string('y', 9000),
            },
        };
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Focus());

        // The caret is not at the edge of the field then.
        app.Run(() => box.Select(place + 15, 0));
        app.Run(() => box.Select(place, 0));
        foreach (var key in keys)
        {
            var letter = box.Editor.Selection.Caret.Index - 8;
            var before = box.View.GetCaretPlace(letter).X;
            if (key == '\b')
            {
                app.PressKey(Key.Backspace);
            }
            else
            {
                app.Type(key.ToString());
            }

            Assert.AreEqual(before, box.View.GetCaretPlace(letter).X, .01, $"{(int)key} at {letter}");
        }
    }

    [TestMethod]
    public void ATextWithoutSpaces_IsNeverCutInACharacter()
    {
        using var app = new TestApplication(() => new Window("Test"));
        var text = "a" + string.Concat(Enumerable.Repeat("👩‍👩‍👧", 700)) + new string('ж', 3000) + "e" + new string('\u0301', 2000);
        var editor = Create(app, text, 0);
        editor.Move(CaretMove.TextStart, extends: false, stopsAtWordEnd: false);
        for (var i = 0; i < 700; i++)
        {
            editor.Move(CaretMove.Right, extends: false, stopsAtWordEnd: false);
            Assert.AreEqual(1 + (i * 8), editor.Selection.Caret.Index);
            editor.Parts!.Show(0, Room, editor.SeenCaret, isAtRight: false);
        }
    }

    /// <summary>Somebody pastes a file by mistake. A key costs the same as in a text of some lines, and the glyphs take no memory to speak of.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(500_000)]
    [DataRow(1_000_000)]
    public void AMillionLetters_CostWhatIsSeen(int place)
    {
        var text = CreateText(new Random(1), ["one", "two", "three", "four"], 1_000_000);
        var box = new TextBox { Width = 400 };
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Focus());
        var before = GC.GetTotalMemory(forceFullCollection: true);
        app.Run(() => box.Editor.Insert(text, EditKind.Other, default));
        app.Type("x");
        app.Run(() => box.Editor.Select(place, new TextPosition(place)));
        app.Type("a");

        // The text is there several times: for the steps of undo, and as the string that the app gets.
        var memory = GC.GetTotalMemory(forceFullCollection: true) - before;
        Assert.IsLessThan(30_000_000, memory);

        // One part has changed, and the last one is up to twice as long.
        var made = box.Editor.Parts!.MadeCount;
        app.Type("b");
        app.PressKey(Key.Backspace);
        Assert.IsInRange(1, 4 * 2 * FieldParts.PartLength, box.Editor.Parts!.MadeCount - made);
        made = box.Editor.Parts!.MadeCount;
        app.PressKey(Key.Left);
        app.PressKey(Key.Right);
        Assert.AreEqual(made, box.Editor.Parts!.MadeCount);
    }

    /// <summary>At its ends a very long text looks as one with the same letters there, whatever is in it.</summary>
    [TestMethod]
    [DataRow("nothing", FlowDirection.LeftToRight)]
    [DataRow("nothing", FlowDirection.RightToLeft)]
    [DataRow("start", FlowDirection.LeftToRight)]
    [DataRow("start", FlowDirection.RightToLeft)]
    [DataRow("end", FlowDirection.LeftToRight)]
    [DataRow("end", FlowDirection.RightToLeft)]
    [DataRow("all", FlowDirection.LeftToRight)]
    [DataRow("composition", FlowDirection.LeftToRight)]
    [DataRow("composition", FlowDirection.RightToLeft)]
    public void AtItsEnds_ItLooksAsAShorterText(string what, FlowDirection direction)
    {
        var part = CreateText(new Random(3), ["one", "two,", "three", "a\nb", "a\r\nb"], 2000).TrimEnd();
        var pictures = new List<byte[]>();
        foreach (var middle in new[] { " ", " " + CreateText(new Random(4), ["four", "five"], 30_000) })
        {
            var box = new TextBox { Width = 400, Text = part + middle + part };
            using var app = new TestApplication(() => new Window("Test") { Width = 440, Height = 60, FlowDirection = direction, Content = box });
            app.Activate();
            if (what != "nothing")
            {
                app.Run(() => box.Focus());
                app.PressKey(what == "start" ? Key.Home : Key.End);
            }

            switch (what)
            {
                case "start" or "end":
                    for (var i = 0; i < 9; i++)
                    {
                        app.PressKey(what == "start" ? Key.Right : Key.Left, KeyModifiers.Shift);
                    }

                    break;
                case "all":
                    app.Run(() => box.SelectAll());
                    break;
                case "composition":
                    app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "work", Caret = 2, Parts = [new(0, 2, true), new(2, 2, false)] });
                    break;
            }

            Assert.AreEqual(middle.Length > 1, box.Editor.Parts is not null);
            pictures.Add(app.Capture().Pixels.ToArray());
        }

        // A letter is drawn at the nearest quarter of a pixel, and far from the start that can be the one beside it.
        var isAtStart = what == "start" || (what == "nothing" && direction == FlowDirection.LeftToRight);
        var difference = pictures[0].Zip(pictures[1], static (a, b) => Math.Abs(a - b)).Max();
        Assert.IsLessThanOrEqualTo(isAtStart ? 0 : 80, difference);
    }

    /// <summary>A pointer that is held beyond the edge goes on, and what is selected is what it has gone over.</summary>
    [TestMethod]
    public void APointer_SelectsInAVeryLongText()
    {
        var text = CreateText(new Random(5), ["one", "two", "three"], 100_000);
        var box = new TextBox { Width = 400, Text = text };
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Focus());
        app.Run(() => box.Select(50_000, 0));
        app.Turn();
        TextFieldKeyTests.Press(app, new PointF64(200, 14));
        var anchor = box.Editor.Selection.Caret.Index;
        Assert.IsInRange(49_800, 50_200, anchor);
        for (var i = 0; i < 100; i++)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(600, 14), HeldButtons = PointerButtons.Left });
            app.Advance(TimeSpan.FromMilliseconds(50));
        }

        Assert.AreEqual(anchor, box.Editor.Selection.Anchor);
        Assert.IsInRange(anchor + 40, text.Length, box.Editor.Selection.Caret.Index);
    }

    [TestMethod]
    public void TheGlyphsOfALongText_GoWithIt()
    {
        var box = new TextBox { Width = 400 };
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Focus());
        app.Run(() => box.Text = new string('a', TextEditor.LongestWhole));
        app.Turn();
        Assert.IsNull(box.Editor.Parts);
        app.PressKey(Key.End);
        app.Type("b");
        Assert.IsNotNull(box.Editor.Parts);
        app.PressKey(Key.Backspace);
        Assert.IsNull(box.Editor.Parts);
        Assert.AreEqual(TextEditor.LongestWhole, box.Editor.Layout.Text.Length);
    }

    [TestMethod]
    public void ASecret_IsLongToo()
    {
        var box = new PasswordBox { Width = 400 };
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Focus());
        app.Run(() => box.Editor.Insert(new string('a', 20_000), EditKind.Other, default));
        app.Type("b");
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.PressKey(Key.Backspace);
        Assert.AreEqual(19_999, box.Editor.Text.Length);
        foreach (var segment in box.Editor.GetSegments(-400, 0))
        {
            Assert.IsLessThan(0, segment.Layout.Text.IndexOfAnyExcept('•'));
        }
    }

    /// <summary>A secret shows one bullet for each character that a person sees.</summary>
    [TestMethod]
    public void TheBulletsOfASecret_AreItsCharacters()
    {
        using var app = new TestApplication(() => new Window("Test"));
        var random = new Random(9);
        for (var i = 0; i < 20; i++)
        {
            var text = CreateText(random, [.. s_words.Except(["\r\n", "\t"]), .. s_hebrew, "plain letters"], random.Next(1, 300));
            var secret = new SecretText();
            secret.Load(text);
            var editor = new TextEditor(secret) { IsSecret = true, Look = new EditorLook(app.Application.Texts, Theme.Nocturne.Sizes.GetText(TextKind.Body), double.PositiveInfinity) };
            var starts = StringInfo.ParseCombiningCharacters(text);
            Assert.AreEqual(starts.Length, editor.ShownLength, text);
            for (var seen = 0; seen < starts.Length; seen++)
            {
                Assert.AreEqual(starts[seen], editor.GetIndex(seen), text);
                Assert.AreEqual(seen, editor.GetSeen(starts[seen]), text);
            }
        }
    }

    /// <summary>Does the same thing in both, and says what it was.</summary>
    private static string Act(Random random, TextEditor whole, TextEditor parts, bool isHebrew)
    {
        var what = random.Next(16);
        var extends = random.Next(3) == 0;
        var stopsAtWordEnd = random.Next(2) == 0;
        if (whole.IsComposing && what is not (12 or 13))
        {
            Do(static editor => editor.EndComposition());
        }

        switch (what)
        {
            case 0 or 1 or 2 or 3 or 4 or 5:
                var move = (CaretMove)random.Next((int)CaretMove.TextEnd + 1);
                for (var i = random.Next(1, 40); i > 0; i--)
                {
                    Do(editor => editor.Move(move, extends, stopsAtWordEnd));
                    Assert.AreEqual(whole.Selection.Caret.Index, parts.Selection.Caret.Index, $"{move} {stopsAtWordEnd} {whole.Selection} {parts.Selection}");
                }

                return $"{move} {stopsAtWordEnd}";
            case 6 or 7:
                // Around the places where a part can end.
                var place = random.Next(2) == 0 ? random.Next(whole.Text.Length + 1) : Math.Min(whole.Text.Length, (random.Next(5) * FieldParts.PartLength) + random.Next(-70, 10));
                place = whole.FindCharacterStart(Math.Max(0, place));
                Do(editor => editor.Select(extends ? editor.Selection.Anchor : place, new TextPosition(place)));
                return $"select {place}";
            case 8 or 9:
                var added = CreateText(random, isHebrew ? s_hebrew : s_words, random.Next(1, random.Next(4) == 0 ? 1500 : 12));
                Do(editor => editor.Insert(added, EditKind.Typing, default));
                return $"insert {added}";
            case 10 or 11:
                var key = (CaretMove)random.Next((int)CaretMove.WordRight + 1);
                Do(editor => editor.Delete(key, default));
                return $"delete {key}";
            case 12 or 13:
                var composed = isHebrew ? "של" : "にほん";
                Do(editor => editor.Compose(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = composed, Caret = 1 }));
                return "compose";
            case 14:
                Do(static editor => editor.Undo());
                return "undo";
            default:
                Do(static editor => editor.Redo());
                return "redo";
        }

        void Do(Action<TextEditor> action)
        {
            action(whole);
            action(parts);
        }
    }

    private static double GetWidth(TextEditor editor, TextRange range, double left, double right, double width)
    {
        var areas = new RectF64[64];
        foreach (var segment in editor.GetSegments(left, right))
        {
            foreach (var area in areas.AsSpan(0, segment.Layout.GetSelection(segment.Clip(range), areas)))
            {
                width += Math.Max(0, Math.Min(right, area.Right + segment.X) - Math.Max(left, area.Left + segment.X));
            }
        }

        return width;
    }

    private static string CreateText(Random random, string[] words, int length)
    {
        var text = new StringBuilder(length + 20);
        while (text.Length < length)
        {
            text.Append(words[random.Next(words.Length)]).Append(' ');
        }

        return text.ToString();
    }

    private static TextEditor Create(TestApplication app, string text, int longest) => new(new FieldDocument(text))
    {
        LongestLayout = longest,
        Look = new EditorLook(app.Application.Texts, Theme.Nocturne.Sizes.GetText(TextKind.Body), double.PositiveInfinity),
    };
}
