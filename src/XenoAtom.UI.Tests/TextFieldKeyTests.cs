// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The keys and the pointer in a field, as each system has them.</summary>
[TestClass]
public sealed class TextFieldKeyTests
{
    // A stands for the anchor of the selection, and | for the caret. The field begins with "one tw|o three".
    [TestMethod]
    [DataRow("Windows", "Left", "one t|wo three")]
    [DataRow("Windows", "Shift+Right", "one twAo| three")]
    [DataRow("Windows", "Control+Left", "one |two three")]
    [DataRow("Windows", "Control+Right", "one two |three")]
    [DataRow("Windows", "Control+Shift+Right", "one twAo |three")]
    [DataRow("Windows", "Home", "|one two three")]
    [DataRow("Windows", "Shift+End", "one twAo three|")]
    [DataRow("Windows", "Control+Home", "|one two three")]
    [DataRow("Windows", "Backspace", "one t|o three")]
    [DataRow("Windows", "Shift+Backspace", "one t|o three")]
    [DataRow("Windows", "Delete", "one tw| three")]
    [DataRow("Windows", "Control+Backspace", "one |o three")]
    [DataRow("Windows", "Control+Delete", "one tw| three")]
    [DataRow("Windows", "Alt+Backspace", "one tw|o three")]
    [DataRow("Windows", "Up", "one tw|o three")]
    [DataRow("Linux", "Control+Right", "one two| three")]
    [DataRow("Linux", "Control+Left", "one |two three")]
    [DataRow("Mac", "Alt+Right", "one two| three")]
    [DataRow("Mac", "Alt+Left", "one |two three")]
    [DataRow("Mac", "System+Left", "|one two three")]
    [DataRow("Mac", "System+Shift+Right", "one twAo three|")]
    [DataRow("Mac", "Up", "|one two three")]
    [DataRow("Mac", "Shift+Down", "one twAo three|")]
    [DataRow("Mac", "System+Backspace", "|o three")]
    [DataRow("Mac", "Alt+Backspace", "one |o three")]
    [DataRow("Mac", "Alt+Delete", "one tw| three")]
    [DataRow("Mac", "Control+A", "|one two three")]
    [DataRow("Mac", "Control+E", "one two three|")]
    [DataRow("Mac", "Control+B", "one t|wo three")]
    [DataRow("Mac", "Control+F", "one two| three")]
    [DataRow("Mac", "Control+K", "one tw|")]
    [DataRow("Mac", "Control+H", "one t|o three")]
    [DataRow("Mac", "Control+D", "one tw| three")]
    public void Key_DoesWhatTheSystemDoes(string style, string keys, string expected)
    {
        var box = new TextBox().Text("one two three");
        using var app = TextFieldTests.Start(box, new TestOptions { KeyboardStyle = Enum.Parse<KeyboardStyle>(style) });
        app.PressKey(Key.Tab);
        app.Run(() => box.Editor.Select(6, new TextPosition(6)));
        var (modifiers, key) = (KeyModifiers.None, Key.None);
        foreach (var part in keys.Split('+'))
        {
            if (Enum.TryParse<KeyModifiers>(part, out var modifier))
            {
                modifiers |= modifier;
            }
            else
            {
                key = Enum.Parse<Key>(part);
            }
        }

        app.PressKey(key, modifiers);
        Assert.AreEqual(expected, Write(box));
    }

    [TestMethod]
    public void Pointer_SelectsCharactersWordsAndAll()
    {
        var box = new TextBox().Text("one two three").Width(200);
        using var app = TextFieldTests.Start(box);
        var (one, two, five) = (GetPoint(box, 1), GetPoint(box, 5), GetPoint(box, 9));
        Press(app, one);
        Assert.IsTrue(box.IsFocused);
        Assert.AreEqual("o|ne two three", Write(box));
        Move(app, five);
        Assert.AreEqual("oAne two t|hree", Write(box));

        // Far beyond the edge.
        Move(app, new PointF64(-500, 200));
        Assert.AreEqual("|oAne two three", Write(box));
        Release(app, five);
        Move(app, five);
        Assert.AreEqual("|oAne two three", Write(box));
        Press(app, two, KeyModifiers.Shift);
        Release(app, two);
        Assert.AreEqual("oAne t|wo three", Write(box));

        // Twice is a word, and it grows by words on both sides.
        app.Advance(TimeSpan.FromSeconds(2));
        Press(app, two);
        Release(app, two);
        Press(app, two);
        Assert.AreEqual("one Atwo| three", Write(box));
        Move(app, GetPoint(box, 10));
        Assert.AreEqual("one Atwo three|", Write(box));
        Move(app, one);
        Assert.AreEqual("|one twoA three", Write(box));
        Release(app, one);

        // Three times is all.
        app.Advance(TimeSpan.FromSeconds(2));
        for (var i = 0; i < 3; i++)
        {
            Press(app, two);
            Release(app, two);
        }

        Assert.AreEqual("Aone two three|", Write(box));
    }

    [TestMethod]
    public void LongText_FollowsTheCaret_AndShowsItsStartAfterwards()
    {
        var box = new TextBox().Width(100);
        using var app = TextFieldTests.Start(new VStack(box, new Button("Next")));
        app.PressKey(Key.Tab);
        app.Type("0123456789 0123456789 0123456789");
        var end = box.GetCaretInView();
        Assert.IsGreaterThan(60, end);
        Assert.IsLessThanOrEqualTo(box.TextPart.Size.Width, end);

        // The text stands still as long as the caret has room.
        app.PressKey(Key.Left);
        Assert.IsLessThan(end - 4, box.GetCaretInView());
        app.PressKey(Key.Home);
        Assert.IsLessThan(4, box.GetCaretInView());
        app.PressKey(Key.End);
        Assert.AreEqual(end, box.GetCaretInView(), 1e-6);
        app.PressKey(Key.Tab);
        Assert.AreEqual(0, box.View.Bind.Shown.Peek().Left);

        // A text that got shorter leaves no gap at its end.
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.End);
        app.PressKey(Key.Backspace, KeyModifiers.Control);
        app.PressKey(Key.Backspace, KeyModifiers.Control);
        app.PressKey(Key.Backspace, KeyModifiers.Control);
        Assert.AreEqual("", box.Text);
        Assert.AreEqual(0, box.View.Bind.Shown.Peek().Left);
    }

    [TestMethod]
    public void ReadOnly_SelectsAndDoesNotChange()
    {
        var box = new TextBox().Text("abc").IsReadOnly(true);
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        Assert.AreEqual("Aabc|", Write(box));
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Home, KeyModifiers.Shift);
        Assert.AreEqual("abc", box.Text);
        Assert.IsNull(app.TextInput);
    }

    /// <summary>Writes the text of a box with its selection: A is the anchor, and | the caret.</summary>
    internal static string Write(TextField box)
    {
        var (text, selection) = (box.Editor.Text.ToString()!, box.Editor.Selection);
        var caret = selection.Caret.Index;
        return selection.IsEmpty ? text.Insert(caret, "|")
            : selection.Anchor > caret ? text.Insert(selection.Anchor, "A").Insert(caret, "|")
            : text.Insert(caret, "|").Insert(selection.Anchor, "A");
    }

    /// <summary>Gets the place of a caret in the window.</summary>
    internal static PointF64 GetPoint(TextField box, int index)
    {
        var place = box.View.GetPositionInWindow();
        return new PointF64(place.X + 2 + box.Editor.Layout.GetCaret(new TextPosition(index)).Left + .2, place.Y + 14);
    }

    internal static void Press(TestApplication app, PointF64 at, KeyModifiers modifiers = KeyModifiers.None)
    {
        app.MovePointer(at);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = at, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Modifiers = modifiers });
    }

    private static void Move(TestApplication app, PointF64 at)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = at, HeldButtons = PointerButtons.Left });

    internal static void Release(TestApplication app, PointF64 at)
        => app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = at, Button = PointerButton.Left });
}
