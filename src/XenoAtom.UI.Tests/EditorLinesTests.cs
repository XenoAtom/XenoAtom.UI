// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>Where the lines of a document are, against lines that are made anew.</summary>
[TestClass]
public sealed class EditorLinesTests
{
    private static readonly ThemeText s_style = new(12.5, 18, 400, true);

    [TestMethod]
    [DataRow(double.PositiveInfinity, true)]
    [DataRow(120, true)]
    [DataRow(200, false)]
    public void RandomEdits_GiveTheSameAsNewLines(double width, bool isCode)
    {
        using var texts = new TextService();
        var look = new EditorLinesLook(texts, s_style, width, 1.5, 4, isCode);
        string[] words = ["a", "public ", "\n", "\r\n", "\r", "\t", "  ", "été", "👩‍👩‍👧", "שלום ", "{ }", "foo.Bar(1)", "", "一二三", "a very long word that goes on "];
        for (var seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            var document = new TextDocument("one\n\ttwo three\r\nfour");
            var lines = new EditorLines();
            lines.SetLook(look);
            lines.Load(document.Root);
            var version = document.Version;
            for (var step = 0; step < 60; step++)
            {
                for (var i = random.Next(3); i >= 0; i--)
                {
                    var start = TextCharacters.FindStart(new TextOfNode(document.Root), random.Next(document.Length + 1));
                    var end = TextCharacters.FindStart(new TextOfNode(document.Root), Math.Min(document.Length, start + random.Next(12)));
                    var added = new StringBuilder();
                    for (var n = random.Next(4); n > 0; n--)
                    {
                        added.Append(words[random.Next(words.Length)]);
                    }

                    document.Replace(start, Math.Max(0, end - start), added.ToString());
                }

                Assert.IsTrue(document.TryGetChanges(version, out var changes));
                lines.Apply(document.Root, changes);
                version = document.Version;
                ShowAll(lines);

                var fresh = new EditorLines();
                fresh.SetLook(look);
                fresh.Load(document.Root);
                ShowAll(fresh);
                Assert.AreEqual(document.LineCount, lines.Count);
                Assert.AreEqual(fresh.Height, lines.Height, $"seed {seed}, step {step}");
                var position = new TextPosition(TextCharacters.FindStart(new TextOfNode(document.Root), random.Next(document.Length + 1)));
                Assert.AreEqual(fresh.GetCaret(position), lines.GetCaret(position), $"seed {seed}, step {step}");
                Assert.AreEqual(fresh.GetRow(position), lines.GetRow(position));
                var point = new PointF64(random.NextDouble() * 200, random.NextDouble() * lines.Height);
                Assert.AreEqual(fresh.HitTest(point), lines.HitTest(point));
            }
        }
    }

    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(100)]
    public void Arrows_GoThroughTheWholeText(double width)
    {
        using var texts = new TextService();
        const string text = "first line of the text\n\n\tsecond\r\nand a third one that is long\n";
        var lines = Create(texts, text, width);
        var position = new TextPosition(0);
        var places = new List<int> { 0 };
        for (var i = 0; i < 200; i++)
        {
            var next = lines.GetPositionBeside(position, toRight: true);
            if (next == position)
            {
                break;
            }

            Assert.IsGreaterThanOrEqualTo(position.Index, next.Index);
            position = next;
            places.Add(next.Index);
        }

        // Each place once, and never one between \r and \n.
        CollectionAssert.AreEqual(Enumerable.Range(0, text.Length + 1).Except([text.IndexOf("\r\n", StringComparison.Ordinal) + 1]).ToArray(), places.Distinct().ToArray());
        for (var i = 0; i < 200 && position.Index > 0; i++)
        {
            position = lines.GetPositionBeside(position, toRight: false);
        }

        Assert.AreEqual(0, position.Index);
    }

    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(300)]
    public void AMillionLines_MakeOnlyThoseInView(double width)
    {
        using var texts = new TextService();
        var text = new StringBuilder();
        for (var i = 0; i < 1_000_000; i++)
        {
            text.Append(i % 3 == 0 ? "short\n" : "a line that needs two rows when it is wrapped at three hundred\n");
        }

        var document = new TextDocument(text.ToString());
        var lines = Create(texts, document, width);
        var anchor = lines.GetAnchor(lines.Height / 2);
        lines.Show(anchor, 300, 900, 0, 800);
        Assert.IsLessThan(100, lines.MadeCount);
        Assert.IsGreaterThan(400_000, anchor.Line);

        // The line before the change keeps its glyphs, and so do those after it.
        var made = lines.MadeCount;
        document.Insert(document.GetLine(anchor.Line).Start, "x");
        Assert.IsTrue(document.TryGetChanges(document.Version - 1, out var changes));
        lines.Apply(document.Root, changes);
        lines.Show(anchor, 300, 900, 0, 800);
        Assert.AreEqual(made + 1, lines.MadeCount);

        // An anchor keeps its place while the lines above it get their heights.
        lines.Improve();
        lines.Show(anchor, 3000, 900, 0, 800);
        Assert.IsLessThanOrEqualTo(lines.GetPlace(anchor) - 3000, lines.GetTop(lines.Shown[0].Index));
        Assert.IsGreaterThanOrEqualTo(lines.GetPlace(anchor) + 900, lines.GetTop(lines.Shown[^1].Index + 1));
    }

    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(800)]
    public void ALineOf10MB_IsShapedInParts(double width)
    {
        using var texts = new TextService();
        var document = new TextDocument("before\n" + string.Concat(Enumerable.Repeat("{\"id\":1,\"name\":\"x\"},", 500_000)) + "\nafter");
        var lines = Create(texts, document, width);
        lines.Show(new EditorAnchor(0, 0, 0), 0, 900, 0, 1000);
        Assert.IsLessThan(8, lines.MadeCount);
        Assert.AreEqual(2, width == 800 ? lines.Shown.Length : lines.Shown.Length - 1);

        // The end of the line, and a place in its middle.
        foreach (var index in new[] { document.GetLine(1).End, document.Length / 2 })
        {
            var caret = lines.GetCaret(new TextPosition(index));
            var (position, _, _) = lines.HitTest(new PointF64(caret.Left + .1, caret.Top + (caret.Height / 2)));
            Assert.AreEqual(index, position.Index);
            Assert.AreEqual(index - 1, lines.GetPositionBeside(new TextPosition(index), toRight: false).Index);
        }

        // Over the edge between two parts.
        var edge = document.GetLine(1).Start + EditorLines.PartLength;
        Assert.AreEqual(edge + 1, lines.GetPositionBeside(new TextPosition(edge), toRight: true).Index);
        Assert.AreEqual(edge - 1, lines.GetPositionBeside(new TextPosition(edge), toRight: false).Index);
        Assert.AreEqual(edge + 1, lines.GetPositionBeside(new TextPosition(edge) { IsAfterPrevious = true }, toRight: true).Index);

        // An edit in it makes a few parts again.
        lines.Show(new EditorAnchor(0, 0, 0), 0, 900, 0, 1000);
        var made = lines.MadeCount;
        document.Insert(document.GetLine(1).Start + 5, "x");
        Assert.IsTrue(document.TryGetChanges(document.Version - 1, out var changes));
        lines.Apply(document.Root, changes);
        lines.Show(new EditorAnchor(0, 0, 0), 0, 900, 0, 1000);
        Assert.IsLessThan(8, lines.MadeCount - made);
    }

    /// <summary>Who goes along a line of 10 MB does not collect the glyphs of all of it.</summary>
    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(800)]
    public void ALongLine_ForgetsThePartsThatAreFarAway(double width)
    {
        using var texts = new TextService();
        var document = new TextDocument(string.Concat(Enumerable.Repeat("abcd ", 60_000)));
        var lines = Create(texts, document, width);
        for (var place = 0; place < document.Length; place += 3000)
        {
            var caret = lines.GetCaret(new TextPosition(place));
            if (double.IsInfinity(width))
            {
                lines.Show(new EditorAnchor(0, 0, 0), 0, 900, caret.Left, caret.Left + 1000);
            }
            else
            {
                lines.Show(lines.GetAnchor(caret.Top), 0, 900, 0, 800);
            }

            Assert.IsLessThan(16, lines.Shown[0].Parts.Length);

            // The caret can be far away from what is seen. It is there again without an end.
            var version = lines.Version;
            _ = lines.GetCaret(new TextPosition(place));
            Assert.AreEqual(version, lines.Version);
        }
    }

    /// <summary>The next part stands behind the spaces at the end of a part, on whichever side they are.</summary>
    [TestMethod]
    [DataRow('x', " ")]
    [DataRow('x', "     ")]
    [DataRow('x', "\t\t")]
    [DataRow('x', "  \u3000")]
    [DataRow('x', "  \u2003")]
    [DataRow('x', "  \u200B")]
    [DataRow('א', "     ")]
    [DataRow('א', "\t\t")]
    public void APartThatEndsWithSpaces_IsAsWideAsItIs(char letter, string spaces)
    {
        using var texts = new TextService();
        var lines = new EditorLines();
        lines.SetLook(new EditorLinesLook(texts, s_style, double.PositiveInfinity, 1, 4, IsCode: false));
        lines.Load(new TextDocument(new string(letter, EditorLines.PartLength - spaces.Length) + spaces + new string(letter, 5000)).Root);
        var line = lines.GetLine(0);
        var (first, second) = (lines.GetPart(line, 0), lines.GetPart(line, 1));
        var end = first.Layout.GetCaret(new TextPosition(first.Length) { IsAfterPrevious = true }).Left;
        var (left, right) = (Math.Min(0, end), Math.Max(first.Layout.Width, end));
        Assert.IsTrue(left < 0 || right > first.Layout.Width);
        Assert.AreEqual(0, lines.GetOffset(line, first).Width + left, 1e-6);
        Assert.AreEqual(right - left, lines.GetOffset(line, second).Width, 1e-6);
        Assert.AreEqual(right - left + second.Layout.Width, lines.Width, 1e-6);
    }

    /// <summary>A part begins one character sooner when it would cut one.</summary>
    [TestMethod]
    [DataRow(double.PositiveInfinity)]
    [DataRow(300)]
    public void TheEdgeOfAPart_IsBeforeACharacter(double width)
    {
        using var texts = new TextService();
        var edge = EditorLines.PartLength - 1;
        var text = new string('x', edge) + "😀" + new string('y', 5000);
        var lines = Create(texts, text, width);
        var caret = lines.GetCaret(new TextPosition(edge));
        Assert.AreEqual(edge + 2, lines.GetPositionBeside(new TextPosition(edge), toRight: true).Index);
        lines.Compose(edge, "か");
        Assert.AreEqual(caret, lines.GetComposedCaret(0));
        Assert.AreNotEqual(caret, lines.GetComposedCaret(1));
        Assert.AreEqual(lines.GetComposedCaret(1).Height, caret.Height);
    }

    [TestMethod]
    public void TheWidth_IsTheOneOfTheWidestLine_AlsoWhenThatGetsShort()
    {
        using var texts = new TextService();
        var document = new TextDocument("one\n" + new string('m', 200) + "\nand three\n" + new string('m', 5000));
        var lines = Create(texts, document, double.PositiveInfinity);
        ShowAll(lines);
        Assert.AreEqual(5000 * lines.CharacterWidth, lines.Width, 50);
        Change(0, 0, "a new line\n");
        Assert.AreEqual(5000 * lines.CharacterWidth, lines.Width, 50);
        Change(document.GetLine(4).Start + 1, 4999, "");
        Assert.AreEqual(200 * lines.CharacterWidth, lines.Width, 5);
        Change(document.GetLine(2).Start, 201, "");
        Assert.AreEqual(10 * lines.CharacterWidth, lines.Width, 5);

        void Change(int start, int length, string text)
        {
            document.Replace(start, length, text);
            Assert.IsTrue(document.TryGetChanges(document.Version - 1, out var changes));
            lines.Apply(document.Root, changes);
            ShowAll(lines);
        }
    }

    [TestMethod]
    public void HiddenLines_AreAtNoPlace()
    {
        using var texts = new TextService();
        var lines = Create(texts, string.Join('\n', Enumerable.Range(0, 1000)), double.PositiveInfinity);
        var height = lines.Height;
        lines.SetHidden(10, 900, isHidden: true);
        Assert.AreEqual(height - (900 * lines.RowHeight), lines.Height, .01);
        Assert.IsTrue(lines.TryGetNext(9, out var next));
        Assert.AreEqual(910, next);
        Assert.IsTrue(lines.TryGetPrevious(910, out var previous));
        Assert.AreEqual(9, previous);
        Assert.AreEqual(910, lines.FindLineAt(10 * lines.RowHeight));
        lines.Show(new EditorAnchor(5, 0, 0), 0, 10 * lines.RowHeight, 0, 100);
        CollectionAssert.AreEqual(new[] { 5, 6, 7, 8, 9, 910, 911, 912, 913, 914 }, lines.Shown.ToArray().Select(static line => line.Index).ToArray());

        lines.SetHidden(10, 900, isHidden: false);
        Assert.AreEqual(height, lines.Height, .01);
        lines.SetHidden(990, 10, isHidden: true);
        Assert.AreEqual(989, lines.FindLineAt(1e9));
        Assert.IsFalse(lines.TryGetNext(989, out _));
    }

    [TestMethod]
    public void TextInWork_IsInTheLine_AndInNoPlaceOfTheDocument()
    {
        using var texts = new TextService();
        var lines = Create(texts, "one\nabcd\ntwo", double.PositiveInfinity);
        var (before, after) = (lines.GetCaret(new TextPosition(6)), lines.GetCaret(new TextPosition(7)));
        lines.Compose(6, "かな");
        Assert.AreEqual("abかなcd", lines.GetPart(lines.GetLine(1), 0).Layout.Text.ToString());
        Assert.AreEqual(before, lines.GetCaret(new TextPosition(6)));
        Assert.AreEqual(before, lines.GetComposedCaret(0));
        Assert.IsGreaterThan(after.Left, lines.GetCaret(new TextPosition(7)).Left);
        Assert.IsGreaterThan(lines.GetComposedCaret(1).Left, lines.GetComposedCaret(2).Left);
        var areas = new PooledBuffer<RectF64>(1);
        Assert.AreEqual(1, lines.GetComposedAreas(new TextRange(0, 2), ref areas));
        Assert.AreEqual(before.Left, areas.Span[0].Left, .01);
        areas.Dispose();
        lines.Compose(6, "");
        Assert.AreEqual(after, lines.GetCaret(new TextPosition(7)));
    }

    [TestMethod]
    public void Signs_StandForWhatHasNone()
    {
        using var texts = new TextService();
        var lines = Create(texts, "a\0b\u2028c\f\u202Ed", double.PositiveInfinity);
        Assert.AreEqual("a\u2400b\uFFFDc\u240C\uFFFDd", lines.GetPart(lines.GetLine(0), 0).Layout.Text.ToString());
        Assert.AreEqual(1, lines.GetPart(lines.GetLine(0), 0).Layout.Lines.Length);
    }

    [TestMethod]
    public void Words_AreNamesInCode()
    {
        using var texts = new TextService();
        const string text = "  foo.bar_2 = été;\n   next";
        var lines = Create(texts, text, double.PositiveInfinity);
        Assert.AreEqual(new TextRange(2, 5), lines.GetWord(3));
        Assert.AreEqual(new TextRange(6, 11), lines.GetWord(7));
        Assert.AreEqual(new TextRange(14, 17), lines.GetWord(15));
        CollectionAssert.AreEqual(new[] { 2, 5, 6, 12, 14, 17, 18, 22, text.Length }, Walk(isForward: true, stopsAtWordEnd: false));
        CollectionAssert.AreEqual(new[] { 5, 11, 17, 18, text.Length }, Walk(isForward: true, stopsAtWordEnd: true));
        CollectionAssert.AreEqual(new[] { 22, 19, 18, 17, 14, 12, 6, 5, 2, 0 }, Walk(isForward: false, stopsAtWordEnd: false));

        int[] Walk(bool isForward, bool stopsAtWordEnd)
        {
            var places = new List<int>();
            for (var at = isForward ? 0 : text.Length; at != (isForward ? text.Length : 0);)
            {
                at = lines.FindWord(at, isForward, stopsAtWordEnd);
                places.Add(at);
            }

            return [.. places];
        }
    }

    private static EditorLines Create(TextService texts, string text, double width) => Create(texts, new TextDocument(text), width);

    private static EditorLines Create(TextService texts, TextDocument document, double width)
    {
        var lines = new EditorLines();
        lines.SetLook(new EditorLinesLook(texts, s_style, width, 1, 4, IsCode: true));
        lines.Load(document.Root);
        return lines;
    }

    private static void ShowAll(EditorLines lines) => lines.Show(new EditorAnchor(0, 0, 0), 0, 1e9, 0, 1e9);
}
