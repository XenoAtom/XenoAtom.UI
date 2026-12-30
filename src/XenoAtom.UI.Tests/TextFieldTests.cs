// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What somebody writes into a field, and what the app gets.</summary>
[TestClass]
public sealed class TextFieldTests
{
    [TestMethod]
    public void Letters_GoIntoTheFieldWithTheKeyboard()
    {
        var (first, second) = (new TextBox(), new TextBox());
        using var app = Start(new VStack(first, second));
        Assert.IsNull(app.TextInput);
        app.PressKey(Key.Tab);
        app.Type("Hello wörld 😀");
        Assert.AreEqual("Hello wörld 😀", first.Text);
        app.PressKey(Key.Tab);
        app.Type("b");
        Assert.AreEqual("b", second.Text);
        Assert.AreEqual("Hello wörld 😀", first.Text);
        app.PressKey(Key.Escape);
        Assert.IsNull(app.TextInput);
    }

    [TestMethod]
    public void State_HasEachLetter_AndChangesTheField()
    {
        var name = new State<string>("ab");
        var box = new TextBox().Text(name);
        using var app = Start(box);
        app.PressKey(Key.Tab);
        app.PressKey(Key.End);
        app.Type("cd");
        Assert.AreEqual("abcd", name.Value);
        app.Run(() => name.Value = "x");
        app.Type("y");
        Assert.AreEqual("xy", name.Value);
        Assert.AreEqual("xy", box.Text);
    }

    [TestMethod]
    public void OwnText_CanBeReplacedByTheApp_BeforeAndAfterAKey()
    {
        var box = new TextBox();
        using var app = Start(box);
        app.PressKey(Key.Tab);
        app.Run(() => box.Text = "one");
        app.PressKey(Key.End);
        app.Type("1");
        Assert.AreEqual("one1", box.Text);
        app.Run(() => box.Text = "two");
        app.PressKey(Key.End);
        app.Type("2");
        Assert.AreEqual("two2", box.Text);
    }

    [TestMethod]
    public void TextOfAFunction_CannotBeWritten()
    {
        var count = new State<int>(1);
        var box = new TextBox().Text(() => $"{count.Value}");
        using var app = Start(box);
        app.PressKey(Key.Tab);
        Assert.IsNull(app.TextInput);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("1", box.Text);
        app.Run(() => count.Value = 2);
        Assert.AreEqual("2", box.Text);
        Assert.IsTrue(app.Find(Role.TextBox).States.HasFlag(SemanticStates.ReadOnly));
    }

    [TestMethod]
    public void Committed_ComesWithEnter_AndWithTheFocusAfterAChange()
    {
        var count = 0;
        var box = new TextBox().OnCommitted(_ => count++);
        using var app = Start(new VStack(box, new Button("Next")));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        Assert.AreEqual(0, count);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.Type("a");
        Assert.AreEqual(0, count);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, count);
        app.PressKey(Key.Tab);
        Assert.AreEqual(1, count);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.Type("b");
        app.ChangeState(WindowState.None);
        Assert.AreEqual(1, count);
        app.Activate();
        app.PressKey(Key.Tab);
        Assert.AreEqual(2, count);
    }

    internal static TestApplication Start(Visual content) => Start(content, new TestOptions());

    internal static TestApplication Start(Visual content, TestOptions options)
    {
        var app = new TestApplication(() => new Window("Test") { Content = content }, options);
        app.Activate();
        return app;
    }
}
