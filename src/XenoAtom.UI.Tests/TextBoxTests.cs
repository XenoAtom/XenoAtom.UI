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
using static XenoAtom.UI.Tests.TextFieldKeyTests;

namespace XenoAtom.UI.Tests;

/// <summary>What a field has beside its text: a cross, errors, a value, and what stays after hot reload.</summary>
[TestClass]
public sealed class TextBoxTests
{
    // The example at the top of plan 2.
    [TestMethod]
    public void Host_IsChecked()
    {
        var saves = 0;
        using var app = new TestApplication(() => CreateNetworkWindow(() => saves++));
        var host = app.Find(Role.TextBox, "Host name");
        host.Fill("not a host");
        app.Find(Role.Button, "Save").Click();
        Assert.AreEqual("A host name has no spaces.", host.Error);
        Assert.AreEqual(0, saves);

        host.Fill("melody.example.com");
        Assert.IsNull(host.Error);
        app.Find(Role.Button, "Save").Click();
        Assert.AreEqual(1, saves);
    }

    [TestMethod]
    public void Cross_DeletesTheText_AndCanBeUndone()
    {
        var suffix = new TextBlock("km");
        var box = new TextBox().Suffix(suffix).IsClearable(true).Width(200);
        using var app = TextFieldTests.Start(box);
        Assert.IsFalse(app.Exists(Role.Button));
        app.PressKey(Key.Tab);
        app.Type("12");
        var clear = app.Find(Role.Button, "Clear");
        Assert.IsGreaterThan(suffix.GetPositionInWindow().X + suffix.Size.Width, clear.Bounds.Left);
        clear.Click();
        Assert.AreEqual("", box.Text);
        Assert.IsTrue(box.IsFocused);
        Assert.IsFalse(app.Exists(Role.Button));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("12", box.Text);

        // Nobody can delete what cannot be changed.
        app.Run(() => box.IsReadOnly = true);
        Assert.IsFalse(app.Exists(Role.Button));
        app.Run(() => box.IsReadOnly = false);
        app.Find(Role.Button, "Clear").Press();
        Assert.AreEqual("", box.Text);
        app.Run(() => box.Text = "app");
        Assert.IsTrue(app.Exists(Role.Button));
        app.Run(() => box.IsClearable = false);
        Assert.IsFalse(app.Exists(Role.Button));
    }

    [TestMethod]
    public void Parts_ChangeSides_FromRightToLeft()
    {
        var (prefix, suffix) = (new TextBlock("A"), new TextBlock("B"));
        var box = new TextBox().Prefix(prefix).Suffix(suffix).Text("x").IsClearable(true).FlowDirection(FlowDirection.RightToLeft).Width(200);
        using var app = TextFieldTests.Start(box);
        Assert.IsGreaterThan(suffix.GetPositionInWindow().X, prefix.GetPositionInWindow().X);
        Assert.IsGreaterThan(app.Find(Role.Button, "Clear").Bounds.Left, suffix.GetPositionInWindow().X);
        Assert.IsGreaterThan(suffix.GetPositionInWindow().X, box.TextPart.GetPositionInWindow().X);
    }

    [TestMethod]
    [DataRow("en-US", "1.5", "2.25", "2,5", 2.25)]
    [DataRow("de-DE", "1,5", "2,25", "2.x", 2.25)]
    public void Value_IsWrittenInTheCultureOfTheUser(string culture, string start, string text, string invalid, double expected)
    {
        var value = new State<double>(1.5);
        var box = TextBox.For<double>().Name("Speed").Value(value).InvalidText("Use a number.");
        using var app = TextFieldTests.Start(new VStack(box, new Button("Next")), new TestOptions { Culture = new CultureInfo(culture) });
        var field = app.Find(Role.TextBox, "Speed");
        Assert.AreEqual(start, field.Value);
        field.Fill(text);
        Assert.AreEqual(expected, value.Value);
        app.Run(() => value.Value = 1000);
        Assert.AreEqual("1000", field.Value);
        field.Fill(text);

        // What is no number changes nothing, and stays to be corrected.
        field.Fill(invalid.Replace(',', 'x'));
        Assert.AreEqual(expected, value.Value);
        Assert.AreEqual("Use a number.", field.Error);
        Assert.AreEqual(invalid.Replace(',', 'x'), field.Value);
        app.Run(() => value.Value = 3);
        Assert.AreEqual(("3", null), (field.Value, field.Error));
    }

    [TestMethod]
    public void Value_ChangesWithEachKey_AndIsWrittenAgainAtTheEnd()
    {
        var box = TextBox.For<int>().Validate(static value => value is > 0 and < 65536 ? null : "Use a number from 1 to 65535.");
        var committed = 0;
        box.OnCommitted(_ => committed = box.Value);
        using var app = TextFieldTests.Start(new VStack(box, new Button("Next")));
        Assert.AreEqual("Use a number from 1 to 65535.", box.Error);
        app.PressKey(Key.Tab);
        app.Type("0080");
        Assert.AreEqual((80, null, "0080"), (box.Value, box.Error, box.Editor.Text.ToString()));
        app.PressKey(Key.Tab);
        Assert.AreEqual((80, "80"), (committed, box.Editor.Text.ToString()));
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.Type("70000");
        Assert.AreEqual((70000, "Use a number from 1 to 65535."), (box.Value, box.Error));
    }

    // The app corrects the value while somebody types. The text waits until they have finished.
    [TestMethod]
    public void CorrectedValue_DoesNotDisturbTheTyping()
    {
        var level = new State<int>(10);
        var box = TextBox.For<int>().Value(new Binding<int>(level, new AtLeastTen()));
        using var app = TextFieldTests.Start(box);
        app.PressKey(Key.Tab);
        app.Type("5");
        Assert.AreEqual((10, "5"), (level.Value, box.Editor.Text.ToString()));
        app.Type("0");
        Assert.AreEqual((50, "50"), (level.Value, box.Editor.Text.ToString()));
        app.PressKey(Key.Backspace);
        app.PressKey(Key.Enter);
        Assert.AreEqual((10, "10"), (level.Value, box.Editor.Text.ToString()));
    }

    [TestMethod]
    public void Validate_CanBeReadByACommand()
    {
        var box = new PasswordBox().Validate(static characters => characters.Length < 3 ? "Use three characters or more." : null);
        var command = new Command("Go", () => { }) { CanExecute = () => box.Error is null };
        using var app = TextFieldTests.Start(new VStack(box, new Button(command)));
        app.PressKey(Key.Tab);
        app.Type("ab");
        Assert.IsFalse(app.Find(Role.Button).IsEnabled);
        app.Type("c");
        Assert.IsTrue(app.Find(Role.Button).IsEnabled);
    }

    [TestMethod]
    public void HotReload_KeepsWhatIsTyped_TheCaretAndTheSelection()
    {
        State<string> name = null!;
        var start = "start";
        using var app = new HotReloadTests.Reloaded(() => new Window("Test")
        {
            Content = new VStack(new TextBox().Text(name = new State<string>("")), new TextBox().Text(start), new TextBox { Id = $"{start}" }, TextBox.For<int>()),
        });
        var fields = GetFields();
        fields[0].SelectAll();
        foreach (var (field, text) in new[] { (fields[0], "typed"), (fields[2], "other"), (fields[3], "42") })
        {
            Assert.IsTrue(field.OnAction(new SemanticRequest(SemanticActions.SetValue, text, default)));
        }

        app.Turn();
        fields[0].Editor.Select(1, new TextPosition(3));
        Assert.IsTrue(fields[0].Focus());
        start = "new";
        Assert.IsTrue(app.Reload());
        app.Turn();
        fields = GetFields();
        Assert.AreEqual("typed", name.Value);
        Assert.AreEqual("tAyp|ed", Write(fields[0]));
        Assert.IsTrue(fields[0].IsFocused);
        Assert.AreEqual("new", ((TextBox)fields[1]).Text, "Nobody has typed here, so the text of the new code counts.");
        Assert.AreEqual(42, ((TextBox<int>)fields[3]).Value);

        TextField[] GetFields() => [.. app.Window.Content!.Children.ToArray().Cast<TextField>()];
    }

    [TestMethod]
    public void HotReload_KeepsThatATextIsNotFinished()
    {
        var count = 0;
        using var app = new HotReloadTests.Reloaded(() => new Window("Test") { Content = new VStack(new TextBox().OnCommitted(_ => count++), new Button("Next")) }, features: PlatformFeatures.TextInput);
        Assert.IsTrue(GetChild(0).Focus());
        app.Screen.Sink.TextInput(new TextInputEvent { Kind = TextInputEventKind.Commit, Text = "a" });
        app.Turn();
        Assert.IsTrue(app.Reload());
        app.Turn();
        Assert.AreEqual(0, count);
        Assert.IsTrue(GetChild(0).IsFocused);
        Assert.IsTrue(GetChild(1).Focus());
        Assert.AreEqual(1, count);
        Assert.IsTrue(GetChild(0).Focus());
        Assert.IsTrue(GetChild(1).Focus());
        Assert.AreEqual(1, count, "It is told once.");

        Visual GetChild(int index) => ((VStack)app.Window.Content!).Children[index];
    }

    private static Window CreateNetworkWindow(Action save)
    {
        var host = new TextBox().Name("Host name").Validate(static text => text.Contains(' ') ? "A host name has no spaces." : null);
        return new Window("Network")
        {
            Content = new VStack(host, new Button("Save").Click(() =>
            {
                if (host.Error is null)
                {
                    save();
                }
            })),
        };
    }

    /// <summary>A source that takes no value below 10.</summary>
    private sealed class AtLeastTen() : BindingAccessor<int>("AtLeastTen", isReadOnly: false, isCorrected: true)
    {
        public override int GetValue(object owner) => ((State<int>)owner).Value;

        public override void SetValue(object owner, int value) => ((State<int>)owner).Value = Math.Max(10, value);
    }
}
