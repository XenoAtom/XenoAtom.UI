// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;
using static XenoAtom.UI.Tests.DocumentEditorTests;

namespace XenoAtom.UI.Tests;

/// <summary>Which lines an editor shows, and where: it has glyphs only for those that are seen, and nothing moves that the user looks at.</summary>
[TestClass]
public sealed class DocumentEditorViewTests
{
    /// <summary>The caret says that the editor has the keyboard, so somebody who comes with Tab has to see it.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Tab_ShowsTheCaret(bool isReadOnly)
    {
        var editor = new CodeEditor(new TextDocument(MakeLines(200))) { IsReadOnly = isReadOnly, Height = 200 };
        using var app = Start(new VStack(editor, new Button("Next")));
        app.PressKey(Key.Tab);
        app.Run(() => editor.ScrollPart.ScrollTo(new PointF64(0, 1000), Motion.None));
        app.Turn();
        Assert.AreEqual(1000, editor.ScrollPart.Offset.Y, .01);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.Turn();
        Assert.IsTrue(editor.IsFocused);
        Assert.AreEqual(0, editor.ScrollPart.Offset.Y, .01);

        // A press shows by itself where it goes, and does not move the text away.
        app.PressKey(Key.Tab);
        app.Run(() => editor.ScrollPart.ScrollTo(new PointF64(0, 1000), Motion.None));
        app.Turn();
        var place = editor.GetPositionInWindow();
        Press(app, new PointF64(place.X + 100, place.Y + 100));
        Release(app, new PointF64(place.X + 100, place.Y + 100));
        app.Turn();
        Assert.IsTrue(editor.IsFocused);
        Assert.AreEqual(1000, editor.ScrollPart.Offset.Y, .01);
    }

    [TestMethod]
    public void OnlyTheLinesInView_HaveGlyphs()
    {
        var editor = new CodeEditor(new TextDocument(MakeLines(100_000)));
        using var app = Start(editor);
        var rows = (int)(editor.ScrollPart.Viewport.Height / editor.Lines.RowHeight);
        var made = editor.Lines.MadeCount;
        Assert.IsLessThan(200, made);
        app.Run(() => editor.GoTo(50_000));
        Assert.IsLessThan(made + (3 * rows), editor.Lines.MadeCount);
        Assert.IsTrue(IsSeen(editor));
        made = editor.Lines.MadeCount;
        app.Type("x");
        Assert.IsLessThanOrEqualTo(made + 2, editor.Lines.MadeCount, "A letter makes only its line again.");
        app.Run(() => editor.Document.Insert(0, "new\n"));
        Assert.IsLessThanOrEqualTo(made + 3, editor.Lines.MadeCount, "A line far above makes none.");
        AssertView(editor);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EditAboveTheView_MovesNothing(bool wraps)
    {
        var editor = new CodeEditor(new TextDocument(MakeText(2000))) { WrapsLines = wraps };
        using var app = Start(editor);
        app.Run(() => editor.GoTo(1000));
        app.Run(() => editor.ScrollPart.ScrollBy(0, 33, Motion.None));
        var (line, top) = GetFirst(editor);
        app.Run(() => editor.Document.Insert(0, "one\ntwo\nthree\n"));
        Assert.AreEqual((line + 3, top), GetFirst(editor));
        app.Run(() => editor.Document.Remove(0, editor.Document.GetLine(500).Start));
        Assert.AreEqual((line + 3 - 500, top), GetFirst(editor));
        AssertView(editor);
    }

    [TestMethod]
    public void AnotherWidth_KeepsTheTextAtTheTop()
    {
        var editor = new CodeEditor(new TextDocument(MakeText(3000))) { WrapsLines = true };
        using var app = Start(editor);
        app.Run(() => editor.GoTo(1500));
        app.Run(() => editor.ScrollPart.ScrollBy(0, 200, Motion.None));
        var line = GetFirst(editor).Line;
        foreach (var width in new[] { 300, 800, 200, 500 })
        {
            app.Resize(new SizeF64(width, 300));
            Assert.AreEqual(line, GetFirst(editor).Line, 1, $"{width}");
            AssertView(editor);
        }

        app.Run(() => editor.WrapsLines = false);
        Assert.AreEqual(line, GetFirst(editor).Line, 1);
        AssertView(editor);
    }

    [TestMethod]
    public void ALongLine_IsShownInParts()
    {
        const int length = 10_000_000;
        var editor = new CodeEditor(new TextDocument($"first\n{string.Concat(Enumerable.Repeat("0123456789", length / 10))}\nlast"));
        using var app = Start(editor);
        Assert.IsLessThan(10, editor.Lines.MadeCount);
        app.Run(() => editor.GoTo(2, (length / 2) + 1));
        Assert.IsTrue(IsSeen(editor));
        Assert.IsLessThan(20, editor.Lines.MadeCount);
        app.Type("ab");
        Assert.AreEqual("ab", editor.Document.GetText(6 + (length / 2), 2));
        app.PressKey(Key.End);
        Assert.IsTrue(IsSeen(editor));
        app.PressKey(Key.Left);
        app.Type("c");
        Assert.AreEqual("c9\nlast", editor.Document.GetText(editor.Document.Length - 7, 7));
        AssertView(editor);
        app.Run(() => editor.WrapsLines = true);
        app.Run(() => editor.GoTo(2, 7_000_000));
        Assert.IsTrue(IsSeen(editor));
        AssertView(editor);
        app.PressKey(Key.End, KeyModifiers.Control);
        Assert.IsTrue(IsSeen(editor));
        AssertView(editor);
        Assert.IsLessThan(100, editor.Lines.MadeCount);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(false, EditorSpaceMarks.None)]
    [DataRow(true, EditorSpaceMarks.None)]
    [DataRow(false, EditorSpaceMarks.All)]
    public void AScroll_AllocatesNothing(bool wraps, EditorSpaceMarks spaces)
    {
        var editor = new CodeEditor(new TextDocument(MakeText(100_000))) { WrapsLines = wraps, SpaceMarks = spaces };
        using var app = Start(editor, new TestOptions { Threads = TestThreads.Two });
        Action down = () => editor.ScrollPart.ScrollBy(0, 57, Motion.None);
        Action up = () => editor.ScrollPart.ScrollBy(0, -57, Motion.None);
        app.Run(() => editor.GoTo(50_000));
        var allocated = app.AllocationsByThread(Scroll);
        Assert.AreEqual(0, allocated.Total, $"{allocated}");
        AssertView(editor);

        void Scroll()
        {
            // Not much longer: the pool of the pictures gives back what was not needed in the last 128 scenes.
            for (var i = 0; i < 40; i++)
            {
                app.Run(i < 20 ? down : up);
            }
        }
    }

    [TestMethod]
    [DataRow(1, false)]
    [DataRow(2, true)]
    [DataRow(3, false)]
    [DataRow(4, true)]
    public void AnythingSomebodyDoes_LeavesTheRightLines(int seed, bool wraps)
    {
        var random = new Random(seed);
        var editor = new CodeEditor(new TextDocument(MakeText(300))) { WrapsLines = wraps };
        using var app = Start(editor);
        Key[] keys = [Key.Up, Key.Down, Key.Left, Key.Right, Key.PageUp, Key.PageDown, Key.Home, Key.End, Key.Backspace, Key.Delete, Key.Enter];
        for (var i = 0; i < 400; i++)
        {
            var document = editor.Document;
            var place = random.Next(document.Length + 1);
            var modifiers = (random.Next(4) == 0 ? KeyModifiers.Shift : 0) | (random.Next(6) == 0 ? KeyModifiers.Control : 0);
            var follows = false;
            switch (random.Next(9))
            {
                case 0:
                    app.Type("ab c");
                    follows = true;
                    break;
                case 1:
                    app.Run(() => document.Insert(place, random.Next(3) == 0 ? MakeText(random.Next(60)) : "x\ny"));
                    break;
                case 2:
                    app.Run(() => document.Remove(place, Math.Min(document.Length - place, random.Next(4) == 0 ? 3000 : 20)));
                    break;
                case 3:
                    app.Run(() => editor.ScrollPart.ScrollBy(0, random.Next(-2000, 2000), random.Next(2) == 0 ? Motion.None : Motion.Quarter));
                    app.Advance(TimeSpan.FromMilliseconds(random.Next(200)));
                    break;
                case 4:
                    app.PressKey(random.Next(2) == 0 ? Key.Z : Key.Y, KeyModifiers.Control);
                    break;
                case 5 when random.Next(4) == 0:
                    app.Resize(new SizeF64(random.Next(80, 700), random.Next(40, 600)));
                    break;
                case 6 when random.Next(8) == 0:
                    app.Run(() => editor.WrapsLines = !editor.WrapsLines);
                    break;
                case 7:
                    app.Run(() => editor.GoTo(random.Next(1, document.LineCount + 1), random.Next(1, 60)));
                    follows = true;
                    break;
                default:
                    var key = keys[random.Next(keys.Length)];
                    app.PressKey(key, key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Enter ? modifiers & KeyModifiers.Shift : key == Key.Delete ? modifiers & KeyModifiers.Control : modifiers);
                    follows = true;
                    break;
            }

            AssertView(editor);
            Assert.IsTrue(!follows || IsSeen(editor), $"After step {i} nobody sees the caret at {editor.Lines.GetCaret(editor.CaretList.Main.Caret)} in {editor.ScrollPart.Viewport} from {editor.ScrollPart.Offset}.");
        }

        while (editor.Document.CanUndo)
        {
            app.PressKey(Key.Z, KeyModifiers.Control);
        }

        Assert.AreEqual(MakeText(300), editor.Document.ToString());
        AssertView(editor);
    }

    /// <summary>Makes lines of different lengths, some of them longer than a window is wide.</summary>
    internal static string MakeText(int count) => string.Join('\n', Enumerable.Range(0, count).Select(static i => string.Join(' ', Enumerable.Repeat($"word{i}", i * 7 % 31))));

    /// <summary>What was far to the right is gone, so the view goes back to what is left.</summary>
    [TestMethod]
    [DataRow(2000)]
    [DataRow(10_000)]
    public void AWideLineThatGetsShort_IsStillSeen(int length)
    {
        var editor = new CodeEditor(new TextDocument(new string('m', length)));
        using var app = Start(editor);
        app.PressKey(Key.End);
        app.Turn();
        Assert.IsGreaterThan(0, editor.ScrollPart.Offset.X);
        app.Run(() => editor.Document.Remove(1, length - 1));
        app.Turn();
        Assert.AreEqual(0, editor.ScrollPart.Offset.X);
        AssertView(editor);
    }

    /// <summary>A frame makes the glyphs that are seen, and not those of a text in work far above.</summary>
    [TestMethod]
    public void TextInWork_OutOfView_IsNotDrawn()
    {
        var editor = new CodeEditor(new TextDocument(MakeLines(200)));
        using var app = Start(editor);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "か", Caret = 1 });
        app.Run(() => editor.ScrollPart.ScrollTo(new PointF64(0, 2000), Motion.None));
        app.Turn();
        Assert.IsGreaterThan(50, editor.Lines.Shown[0].Index);
        Assert.IsGreaterThan(50, editor.Lines.Kept[0].Index);
        app.Run(() => editor.ScrollPart.ScrollTo(default, Motion.None));
        app.Turn();
        Assert.AreEqual("かLine 0", editor.Lines.Shown[0].Parts[0].Layout.Text.ToString());
    }

    [TestMethod]
    public void TheLineBar_ForgetsThePlace_InAnotherDocument()
    {
        var editor = new CodeEditor(new TextDocument("abcdef"));
        using var app = Start(editor);
        app.Run(() => editor.SelectRange(4, 1));
        app.Run(() => editor.ShowLineBar());
        app.Type("1");
        app.Run(() => editor.Document = new TextDocument("x"));
        app.PressKey(Key.Escape);
        Assert.AreEqual((0, 0), (editor.MainCaret.Start, editor.MainCaret.End));
        Assert.IsNull(editor.CornerPart);
    }

    /// <summary>Gets the first line that is seen, and where it is in the view.</summary>
    private static (int Line, double Top) GetFirst(DocumentEditor editor)
    {
        var top = editor.ScrollPart.Offset.Y - 8;
        var line = editor.Lines.FindLineAt(top);
        return (line, Math.Round(editor.Lines.GetTop(line) - top, 3));
    }

    /// <summary>Gets whether the main caret is in the viewport.</summary>
    private static bool IsSeen(DocumentEditor editor)
    {
        var caret = editor.Lines.GetCaret(editor.CaretList.Main.Caret);
        var (offset, viewport) = (editor.ScrollPart.Offset, editor.ScrollPart.Viewport);
        var left = editor.Surface.Places.MarginWidth + 8;
        return caret.Top + 8 >= offset.Y - .01 && (caret.Bottom + 8 <= offset.Y + viewport.Height + .01 || viewport.Height < caret.Height + 8)
            && caret.Left + left - offset.X >= left - .01 && (caret.Left + left - offset.X <= viewport.Width + .01 || viewport.Width < left + 8);
    }

    /// <summary>Checks that all that is in the viewport has the glyphs of the text, at the right places, and that the parts know it.</summary>
    internal static void AssertView(DocumentEditor editor)
    {
        var (lines, document, places) = (editor.Lines, editor.Document, editor.Surface.Places);
        var (offset, viewport) = (editor.ScrollPart.Scroller!.GetOffsetOnWay(), editor.ScrollPart.Viewport);
        Assert.AreEqual(document.LineCount, lines.Count);
        Assert.AreEqual(lines.Height, places.Height, .01);
        Assert.AreEqual(Math.Max(viewport.Height, lines.Height + 16), editor.ScrollPart.Extent.Height, .6);
        var shown = lines.Shown;
        Assert.IsGreaterThan(0, shown.Length);
        var (first, last) = (lines.GetTop(shown[0].Index), lines.GetTop(shown[^1].Index) + lines.GetHeight(shown[^1].Index));
        Assert.AreEqual(first, places.Top, .01);
        Assert.IsTrue(places.Origin.Y <= places.Top && places.Top - places.Origin.Y <= 16_384);
        Assert.AreEqual(last, places.Bottom, .01);
        Assert.IsTrue(first <= Math.Max(0, offset.Y - 8) + .01, $"The lines begin at {first}, and the view at {offset.Y - 8}.");
        Assert.IsTrue(last >= Math.Min(lines.Height, offset.Y - 8 + viewport.Height) - .01, $"The lines end at {last}, and the view at {offset.Y - 8 + viewport.Height}.");
        var index = shown[0].Index;
        foreach (var line in shown)
        {
            Assert.AreEqual(index++, line.Index);
            foreach (var part in line.Parts)
            {
                var start = document.GetLine(line.Index).Start + part.Start;
                Assert.AreEqual(document.GetText(start, part.Length), part.Layout.Text.ToString());
            }

            Assert.IsFalse(line.IsOld);
            Assert.IsGreaterThan(0, line.Parts.Length);
        }
    }
}
