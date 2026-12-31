// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class TextSelectionTests
{
    private const string Words = "one two three";

    [TestMethod]
    public void Pointer_SelectsAndTheKeysCopy()
    {
        var text = new TextBlock(Words) { IsSelectable = true };
        using var app = Show(text);
        app.MovePointer(At(text, 1));
        Assert.AreEqual(CursorShape.Text, app.Cursor);
        Press(app, At(text, 1));
        Assert.IsTrue(text.IsFocused);
        Assert.AreEqual("", Selected(text));
        Move(app, At(text, text.Size.Width + 50));
        Assert.AreEqual(Words, Selected(text));
        Move(app, At(text, 1));
        Assert.AreEqual("", Selected(text));
        Move(app, At(text, text.Size.Width + 50));
        Release(app, At(text, text.Size.Width + 50));
        Move(app, At(text, 5), isHeld: false);
        Assert.AreEqual(Words, Selected(text), "The button is up.");
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual(Words, app.System.Clipboard.Text);
    }

    [TestMethod]
    public void Clicks_SelectAWordAndAParagraph()
    {
        var text = new TextBlock("one two three\nfour five") { IsSelectable = true };
        using var app = Show(text);
        var place = At(text, 30);
        Click(app, place, 2);
        Assert.AreEqual("two", Selected(text));
        Click(app, place, 3);
        Assert.AreEqual("one two three", Selected(text));
        Click(app, new PointF64(place.X, place.Y + 18), 3);
        Assert.AreEqual("four five", Selected(text));

        // By words, and the first one stays.
        Click(app, place, 2, isUp: false);
        Move(app, At(text, 1));
        Assert.AreEqual("one two", Selected(text));
        Move(app, At(text, text.Size.Width - 2));
        Assert.AreEqual("two three", Selected(text));
        Release(app, place);

        Click(app, At(text, 0), 1);
        TextFieldKeyTests.Press(app, At(text, text.Size.Width - 1), KeyModifiers.Shift);
        Assert.AreEqual("one two three", Selected(text));
    }

    /// <summary>Escape takes the selection away, and only the next one is for a dialog around.</summary>
    [TestMethod]
    public void Keys_Select_AndEscapeEnds()
    {
        var text = new Paragraph("one ", new ParagraphRun("two") { IsStrong = true }, " three") { IsSelectable = true };
        using var app = Show(text);
        app.PressKey(Key.Tab);
        Assert.IsTrue(text.IsFocused);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("on", app.System.Clipboard.Text);
        app.PressKey(Key.End, KeyModifiers.Shift);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual(Words, app.System.Clipboard.Text);
        var escapes = 0;
        app.Window.Commands.Add(new Command("Stop", () => escapes++) { Gesture = new KeyGesture(Key.Escape) });
        app.PressKey(Key.Escape);
        Assert.AreEqual(0, text.Selection!.Range.Length);
        Assert.AreEqual(0, escapes);
        app.PressKey(Key.Escape);
        Assert.AreEqual(1, escapes);
    }

    [TestMethod]
    public void Menu_CopiesAndSelectsAll()
    {
        var text = new TextBlock(Words) { IsSelectable = true };
        using var app = Show(text);
        app.Find<TextBlock>(item => item == text).RightClick();
        app.Find(Role.MenuItem, "Select all").Click();
        Assert.AreEqual(Words, Selected(text));
        app.Find<TextBlock>(item => item == text).RightClick();
        Assert.AreEqual(Words, Selected(text), "The menu has the keyboard, and it is about the selection.");
        app.Find(Role.MenuItem, "Copy").Click();
        Assert.AreEqual(Words, app.System.Clipboard.Text);
        Assert.AreEqual(Words, Selected(text));
    }

    [TestMethod]
    public void OneSelection_IsInAWindow()
    {
        var (first, second) = (new TextBlock(Words) { IsSelectable = true }, new TextBlock(Words) { IsSelectable = true });
        using var app = Show(new VStack(first, second));
        Click(app, At(first, 5), 2);
        Click(app, At(second, 5), 2);
        Assert.AreEqual("", Selected(first));
        Assert.AreEqual("one", Selected(second));
    }

    /// <summary>A dialog begins at its first control, and not at its text.</summary>
    [TestMethod]
    public void Tab_DoesNotStopAtAText()
    {
        var (text, button, other) = (new TextBlock(Words) { IsSelectable = true }, new Button("Go"), new Button("Stop"));
        using var app = Show(new VStack(text, button, other));
        app.PressKey(Key.Tab);
        Assert.IsTrue(button.IsFocused);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        Assert.IsTrue(button.IsFocused);
        Click(app, At(text, 5), 2);
        app.PressKey(Key.Tab);
        Assert.IsTrue(button.IsFocused, "It goes on after the text.");
        Assert.AreEqual("", Selected(text));
    }

    [TestMethod]
    public void TextThatIsTrimmed_IsCopiedWhole()
    {
        const string Path = "/Users/ada/projects/looms/engine.txt";
        var text = new TextBlock(Path) { IsSelectable = true, MaxLines = 1, Trimming = TextTrimming.Middle };
        using var app = Show(new VStack(text) { Width = 120 });
        Assert.IsTrue(text.IsTrimmed);
        Press(app, At(text, 1));
        Move(app, At(text, 500));
        Assert.AreEqual(Path, Selected(text));
        Release(app, At(text, 500));
        Click(app, At(text, text.Size.Width - 3), 2);
        Assert.EndsWith("txt", Selected(text));
        _ = app.Capture();
    }

    [TestMethod]
    public void TextThatChanges_KeepsThePlace()
    {
        var name = new State<string>("a long name");
        var text = new TextBlock(() => $"{name.Value}") { IsSelectable = true };
        using var app = Show(text);
        Click(app, At(text, 5), 1);
        app.PressKey(Key.A, KeyModifiers.Control);
        name.Value = "none";
        app.Turn();
        Assert.AreEqual("none", Selected(text));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("none", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void OtherText_IsNoTarget()
    {
        var text = new TextBlock(Words);
        using var app = Show(text);
        Click(app, At(text, 5), 2);
        Assert.IsFalse(text.IsFocused);
        text.IsSelectable = true;
        app.Turn();
        Click(app, At(text, 5), 2);
        Assert.AreEqual("one", Selected(text));
        text.IsSelectable = false;
        app.Turn();
        Assert.IsFalse(text.IsFocused);
        Assert.IsNull(text.Selection);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.IsNull(app.System.Clipboard.Text);
    }

    [TestMethod]
    public void Selection_IsBehindTheLetters()
    {
        var text = new TextBlock(Words) { IsSelectable = true, TextAlign = TextAlign.End, HorizontalAlignment = HorizontalAlignment.Stretch };
        using var app = Show(text);
        var before = app.Capture().Pixels.ToArray();
        Click(app, At(text, text.Size.Width - 5), 2);
        Assert.AreEqual("three", Selected(text));
        app.MovePointer(new PointF64(5, 70));
        Assert.IsFalse(before.AsSpan().SequenceEqual(app.Capture().Pixels));
    }

    [TestMethod]
    public void MenuOfAnApp_Wins()
    {
        var text = new TextBlock(Words) { IsSelectable = true }.ContextMenu(() => new Menu(new MenuItem("Mine", () => { })));
        using var app = Show(text);
        app.Find<TextBlock>().RightClick();
        CollectionAssert.AreEqual((string[])["Mine"], app.FindAll(Role.MenuItem).Select(static item => item.Name).ToArray());
    }

    /// <summary>The keys of a scroll viewer without a control in it are its own.</summary>
    [TestMethod]
    public void ScrollViewer_WithOnlyAText_HasTheKeyboard()
    {
        var viewer = new ScrollViewer(new TextBlock(string.Join('\n', Enumerable.Repeat(Words, 30))) { IsSelectable = true }) { Height = 60 };
        using var app = Show(viewer);
        app.PressKey(Key.Tab);
        Assert.IsTrue(viewer.IsFocused);
    }

    /// <summary>The words stay in their order when the text goes from the right to the left.</summary>
    [TestMethod]
    public void TextFromTheRight_IsSelected()
    {
        const string Hebrew = "שלום עולם";
        var text = new TextBlock(Hebrew) { IsSelectable = true };
        using var app = Show(text);
        Click(app, At(text, text.Size.Width - 5), 2);
        Assert.AreEqual("שלום", Selected(text));
        Click(app, At(text, 5), 2);
        Assert.AreEqual("עולם", Selected(text));
    }

    [TestMethod]
    [DoNotParallelize]
    public void SelectionThatGrows_AllocatesNothing()
    {
        var text = new TextBlock(string.Join(' ', Enumerable.Repeat(Words, 20))) { IsSelectable = true };
        using var app = Show(text);
        Press(app, At(text, 20));
        var x = 30;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            x += x < 90 ? 1 : -60;
            Move(app, new PointF64(At(text, x).X, At(text, x).Y + 18));
        }));
        Assert.AreNotEqual("", Selected(text));
    }

    private static string Selected(TextBlock text) => text.Selection!.Range is var range ? text.Shown!.Text[range.Start..range.End].ToString() : "";

    private static PointF64 At(TextBlock text, double x) => text.GetPositionInWindow() is var place ? new PointF64(place.X + x, place.Y + 9) : default;

    private static void Click(TestApplication app, PointF64 place, int count, bool isUp = true)
    {
        // A click soon after another one would belong to it.
        app.Advance(TimeSpan.FromSeconds(2));
        for (var i = 1; i <= count; i++)
        {
            TextFieldKeyTests.Press(app, place);
            if (isUp || i < count)
            {
                TextFieldKeyTests.Release(app, place);
            }
        }
    }

    private static void Press(TestApplication app, PointF64 place) => Click(app, place, 1, isUp: false);

    private static void Release(TestApplication app, PointF64 place) => TextFieldKeyTests.Release(app, place);

    private static void Move(TestApplication app, PointF64 place, bool isHeld = true)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = isHeld ? PointerButtons.Left : PointerButtons.None });

    private static TestApplication Show(Visual content)
    {
        var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 80, Content = new VStack(content) });
        app.Activate();
        return app;
    }
}
