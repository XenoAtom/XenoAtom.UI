// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What is selected of a text to read that is not shown as a whole, or that changes.</summary>
[TestClass]
public sealed class SelectableTextEdgeTests
{
    [TestMethod]
    public void DragOverTheEllipsisAtTheEnd_SelectsWhatIsHidden()
    {
        var text = new TextBlock("one two three four five six seven eight") { IsSelectable = true, MaxLines = 1, Trimming = TextTrimming.End };
        using var app = TextFieldTests.Start(new VStack(text) { Width = 100 });
        var place = text.GetPositionInWindow();
        var point = new PointF64(place.X + 500, place.Y + 9);
        TextFieldKeyTests.Press(app, new PointF64(place.X + 1, place.Y + 9));
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = point, HeldButtons = PointerButtons.Left });
        TextFieldKeyTests.Release(app, point);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual(text.Text, app.System.Clipboard.Text);
    }

    [TestMethod]
    public void SelectionOfAChangedText_HasNoHalfOfACharacter()
    {
        var value = new State<string>("a");
        var block = new TextBlock(() => $"{value.Value}") { IsSelectable = true };
        using var app = TextFieldTests.Start(new VStack(block));
        app.Find<TextBlock>().Click();
        app.PressKey(Key.A, KeyModifiers.Control);
        value.Value = "😀";
        app.Turn();
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.IsFalse(app.System.Clipboard.Text is [var c] && char.IsSurrogate(c));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void CopiedCapitals_AreTheOnesThatAreSeen(bool isTrimmed)
    {
        var text = isTrimmed ? string.Concat(Enumerable.Repeat("aBc", 40)) : "aBc";
        var block = new TextBlock(text) { Kind = TextKind.Overline, IsSelectable = true, MaxLines = 1, Trimming = TextTrimming.Middle };
        using var app = TextFieldTests.Start(new VStack(block) { Width = 100 });
        app.Find<TextBlock>().Click();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual(isTrimmed, block.IsTrimmed);
        Assert.AreEqual(text.ToUpperInvariant(), app.System.Clipboard.Text);
    }

    [TestMethod]
    public void DragToTheLastLetter_LeavesOutWhatIsHidden()
    {
        var text = new TextBlock("one two three four five six seven eight") { IsSelectable = true, MaxLines = 1, Trimming = TextTrimming.End };
        using var app = TextFieldTests.Start(new VStack(text) { Width = 100 });
        var place = text.GetPositionInWindow();
        var lines = text.Shown!;
        var end = lines.Lines[0].ShownEnd;
        TextFieldKeyTests.Press(app, new PointF64(place.X + 1, place.Y + 9));

        // The last letter that is seen ends where the ellipsis begins, and the pointer is just before it.
        var areas = new RectF64[4];
        Assert.AreEqual(1, lines.GetAreas(new TextRange(end - 1, end), areas));
        var point = new PointF64(place.X + areas[0].Right - 1, place.Y + 9);
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = point, HeldButtons = PointerButtons.Left });
        TextFieldKeyTests.Release(app, point);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual(text.Text![..end], app.System.Clipboard.Text);
    }

    [TestMethod]
    public void DoubleClickBesideTheEllipsis_SelectsTheWholeWord()
    {
        var text = new TextBlock("abcdefghijklmnopqrstuvwxyz engineering") { IsSelectable = true, MaxLines = 1, Trimming = TextTrimming.Middle };
        using var app = TextFieldTests.Start(new VStack(text) { Width = 100 });
        Assert.IsTrue(text.IsTrimmed);
        var place = text.GetPositionInWindow();
        var point = new PointF64(place.X + 8, place.Y + 9);
        for (var i = 0; i < 2; i++)
        {
            TextFieldKeyTests.Press(app, point);
            TextFieldKeyTests.Release(app, point);
        }

        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("abcdefghijklmnopqrstuvwxyz", app.System.Clipboard.Text);
    }

    [TestMethod]
    [DataRow("abc אבגדהוזחטיךכלמנסעפצקרשת")]
    [DataRow("אבג abcdefghijklmnopqrstuvwxyz")]
    [DataRow("אבגדהוזחטיךכלמנסעפצקרשתאבגדהוזחט")]
    public void DragOverTheEllipsis_KnowsItsSide_InMixedDirections(string content)
    {
        var text = new TextBlock(content) { IsSelectable = true, MaxLines = 1, Trimming = TextTrimming.End };
        using var app = TextFieldTests.Start(new VStack(text) { Width = 100 });
        var lines = text.Shown!;
        var line = lines.Lines[0];
        Assert.IsTrue(line.HasEllipsis);
        var beyond = new PointF64(line.IsRightToLeft ? line.Left - 50 : line.Left + line.Width + 50, 9);
        Assert.AreEqual(content.Length, lines.GetWholeIndex(lines.HitTest(beyond), beyond));

        // In the last character that is seen nothing hidden is meant, wherever it stands.
        var areas = new RectF64[8];
        Assert.AreEqual(1, lines.GetAreas(new TextRange(line.ShownEnd - 1, line.ShownEnd), areas));
        foreach (var x in (ReadOnlySpan<double>)[areas[0].Left + 1, areas[0].Right - 1])
        {
            var point = new PointF64(x, 9);
            Assert.IsLessThanOrEqualTo(line.ShownEnd, lines.GetWholeIndex(lines.HitTest(point), point));
        }
    }

    [TestMethod]
    public void SelectionOfAChangedText_HasNoLetterWithoutItsAccent()
    {
        var value = new State<string>("a");
        var block = new TextBlock(() => $"{value.Value}") { IsSelectable = true };
        using var app = TextFieldTests.Start(new VStack(block));
        app.Find<TextBlock>().Click();
        app.PressKey(Key.A, KeyModifiers.Control);
        value.Value = "xe\u0301";
        app.Turn();
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("x", app.System.Clipboard.Text);
        value.Value = "e\u0301";
        app.Turn();
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("x", app.System.Clipboard.Text);
    }
}
