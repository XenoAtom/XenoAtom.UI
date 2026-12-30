// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a text field does at the edges of its text, and when the app changes something meanwhile.</summary>
[TestClass]
public sealed class TextFieldEdgeTests
{
    [TestMethod]
    public void ClearedPassword_IsNotShownAnyMore_WithTheCaretAtTheStart()
    {
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Set("abc"));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Home);
        app.Run(box.Clear);
        Assert.IsFalse(box.View.Shown.HasText);
    }

    [TestMethod]
    public void NewPasswordOfTheSameLength_ShowsItsOwnBullets()
    {
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Set("ab"));
        var shown = app.Capture(new CaptureOptions { ShowSecrets = true }).Pixels.ToArray();
        app.Run(() => box.Set("😀"));
        Assert.IsFalse(app.Capture(new CaptureOptions { ShowSecrets = true }).Pixels.SequenceEqual(shown));
    }

    [TestMethod]
    public void Snapshot_HasTheBulletsOfTheScreen()
    {
        var box = new PasswordBox();
        using var app = TextFieldTests.Start(box);
        app.Run(() => box.Set("ab"));
        app.Run(() => box.Set("😀"));
        Assert.AreEqual(1, box.Editor.Layout.Text.Length);
        Assert.AreEqual("•", app.Find(Role.PasswordBox).Value);
    }

    [TestMethod]
    public void Drag_GoesOn_WhenTheAppMakesTheTextShorter()
    {
        var box = new TextBox().Text("abcdef");
        using var app = TextFieldTests.Start(box);
        var target = TextFieldKeyTests.GetPoint(box, 0);
        TextFieldKeyTests.Press(app, TextFieldKeyTests.GetPoint(box, 5));
        app.Run(() => box.Text = "x");
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = target, HeldButtons = PointerButtons.Left });
        Assert.AreEqual((0, 1), (box.Editor.Selection.Start, box.Editor.Selection.End));
    }

    [TestMethod]
    public void ShortResultOfAnInputMethod_IsAStepOfUndo()
    {
        var box = new TextBox();
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Type("a");
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "とう" });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "" });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "東" });
        Assert.AreEqual("a東", box.Text);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("a", box.Text);
    }

    [TestMethod]
    public void TextAroundTheCaret_HasOnlyWholeCharacters()
    {
        var box = new TextBox().Text("😀" + new string('b', 63));
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        Assert.IsFalse(char.IsLowSurrogate(app.TextInput!.Value.TextAround![0]));
    }

    [TestMethod]
    public void CaretAfterHotReload_IsNotInTheMiddleOfACharacter()
    {
        var text = "a";
        using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = new TextBox().Text(text) }, features: PlatformFeatures.TextInput);
        var original = (TextBox)app.Window.Content!;
        original.Focus();
        original.Editor.Select(1, new TextPosition(1));
        text = "😀";
        Assert.IsTrue(app.Reload());
        app.Turn();
        app.Turn();
        app.Screen.Sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "x" });
        app.Turn();
        Assert.AreEqual("x😀", ((TextBox)app.Window.Content!).Text);
    }

    [TestMethod]
    public void CorrectedValue_IsShown_WhenTheFieldBecomesReadOnly()
    {
        var value = new State<int>(10);
        var box = TextBox.For<int>().Value(new Binding<int>(value, new Limit()));
        using var app = TextFieldTests.Start(new VStack(box, new Button("Next")));
        app.PressKey(Key.Tab);
        app.Type("5");
        app.Run(() => box.IsReadOnly = true);
        app.PressKey(Key.Tab);
        Assert.AreEqual(10, box.Value);
        Assert.AreEqual("10", box.Editor.Text.ToString());
    }

    [TestMethod]
    public void HotReload_KeepsWhatTheTextOfAValueDoesNotSay()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = TextBox.For<TimeOnly>() });
            var box = (TextBox<TimeOnly>)app.Window.Content!;
            Assert.IsTrue(box.OnAction(new SemanticRequest(SemanticActions.SetValue, "13:45:36", default)));
            app.Turn();
            Assert.AreEqual(36, box.Value.Second);
            Assert.IsTrue(app.Reload());
            app.Turn();
            Assert.AreEqual(36, ((TextBox<TimeOnly>)app.Window.Content!).Value.Second);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void DateThatTheCalendarOfTheUserDoesNotHave_IsShownInAnotherOne()
    {
        // It begins in 1868. Which calendar a culture has by default differs from computer to computer.
        var box = TextBox.For<DateTime>().Value(new DateTime(1800, 1, 1));
        using var app = TextFieldTests.Start(box, new TestOptions { Culture = new CultureInfo("ja-JP") { DateTimeFormat = { Calendar = new JapaneseCalendar() } } });
        Assert.AreEqual("01/01/1800 00:00:00", box.Editor.Text.ToString());
    }

    private sealed class Limit() : BindingAccessor<int>("Limit", isReadOnly: false, isCorrected: true)
    {
        public override int GetValue(object owner) => ((State<int>)owner).Value;

        public override void SetValue(object owner, int value) => ((State<int>)owner).Value = Math.Max(10, value);
    }

    [TestMethod]
    [DataRow("ar-SA")]
    [DataRow("sv-SE")]
    [DataRow("en-US")]
    public void MinusOfTheKeyboard_IsOneInEachCulture(string culture)
    {
        var box = TextBox.For<int>();
        using var app = TextFieldTests.Start(box, new TestOptions { Culture = CultureInfo.GetCultureInfo(culture) });
        app.PressKey(Key.Tab);
        app.Type("-5");
        Assert.AreEqual((-5, null), (box.Value, box.Error));
    }

    [TestMethod]
    [DataRow("ar-SA")]
    [DataRow("sv-SE")]
    [DataRow("en-US")]
    public void MinusOfAnExponent_IsReadInEachCulture(string culture)
    {
        var box = TextBox.For<double>();
        using var app = TextFieldTests.Start(box, new TestOptions { Culture = CultureInfo.GetCultureInfo(culture) });
        app.PressKey(Key.Tab);
        app.Type("-1e-5");
        Assert.AreEqual((-1e-5, null), (box.Value, box.Error));
    }

    [TestMethod]
    [DataRow("ar-SA")]
    [DataRow("sv-SE")]
    [DataRow("en-US")]
    public void MinusOfTheKeyboard_StandsBesideTheOneOfTheCulture(string culture)
    {
        // The exponent has the minus of the culture already.
        var box = TextBox.For<double>();
        box.Value = 1e-5;
        using var app = TextFieldTests.Start(box, new TestOptions { Culture = CultureInfo.GetCultureInfo(culture) });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Home);
        app.Type("-");
        Assert.AreEqual((-1e-5, null), (box.Value, box.Error));
    }

    [TestMethod]
    public void TextAroundTheCaret_HasTheCaret_InTheMiddleOfALongCharacter()
    {
        var box = new TextBox().Text(new string('\u0301', 80));
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Home);
        app.Type("a");
        var request = app.TextInput!.Value;
        Assert.AreEqual((1, 0), (request.SelectionStart, request.SelectionLength));
        Assert.IsGreaterThanOrEqualTo(1, request.TextAround!.Length);
    }

    [TestMethod]
    public void TypingAfterATextInWorkWithoutAResult_IsOneStepOfUndo()
    {
        var box = new TextBox();
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "か", Caret = 1 });
        app.Send(new TextInputEvent { Kind = TextInputEventKind.Composition, Text = "" });
        app.Send(new InputEvent { Kind = InputEventKind.KeyUp, Key = Key.Escape });
        app.Type("abc");
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("", box.Text);
    }
}
