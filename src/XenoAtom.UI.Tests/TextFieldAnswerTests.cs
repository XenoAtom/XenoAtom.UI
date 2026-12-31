// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The app has the last word on what a field shows, also when its value is the one that it had before.</summary>
[TestClass]
public sealed class TextFieldAnswerTests
{
    [TestMethod]
    public void SourceThatComesAfterTheFirstLetters_BringsItsText()
    {
        var box = new TextBox();
        using var app = Show(box);
        app.Type("abc");
        var text = new State<string>("");
        app.Run(() => box.Text(text));
        Assert.AreEqual("", app.Find(Role.TextBox).Value);
        app.Type("x");
        Assert.AreEqual("x", text.Value);
    }

    [TestMethod]
    public void SourceThatAnswersWithItsOldText_IsShown()
    {
        var text = new State<string>("oak");
        var box = new TextBox().Text(new Binding<string>(text, WithoutHash.Default));
        using var app = Show(box);
        app.PressKey(Key.End);
        app.Type("#");
        Assert.AreEqual("oak", app.Find(Role.TextBox).Value);
        app.PressKey(Key.End);
        app.Type("s");
        Assert.AreEqual("oaks", text.Value);
        Assert.AreEqual("oaks", app.Find(Role.TextBox).Value);
    }

    [TestMethod]
    public void ShowValue_TakesAWrongTextAway()
    {
        var days = new State<int>(30);
        var box = new NumberBox<int>(days) { Minimum = 1, Maximum = 100 };
        using var app = Show(box);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("x");
        Assert.IsNotNull(box.Error);
        app.Run(box.ShowValue);
        Assert.IsNull(box.Error);
        Assert.AreEqual("30", app.Find(Role.NumberBox).Value);
        Assert.AreEqual(30, days.Value);
    }

    [TestMethod]
    public void ShowValue_LeavesNothingToBringBack()
    {
        var days = new State<int>(30);
        var box = new NumberBox<int>(days);
        using var app = Show(box);
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("42");
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("30");
        app.Run(box.ShowValue);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(30, days.Value);
    }

    [TestMethod]
    [DataRow(0, "#", 0)]
    [DataRow(1, "#", 1)]
    [DataRow(1, "a#b", 3)]
    [DataRow(3, "#", 3)]
    public void WhatTheSourceTakesAway_LeavesTheCaretWhereItIs(int place, string typed, int expected)
    {
        var text = new State<string>("oak");
        var box = new TextBox().Text(new Binding<string>(text, WithoutHash.Default));
        using var app = Show(box);
        app.PressKey(Key.Home);
        for (var i = 0; i < place; i++)
        {
            app.PressKey(Key.Right);
        }

        app.Type(typed);
        app.Type("s");
        Assert.AreEqual("oak".Insert(place, typed.Replace("#", "", StringComparison.Ordinal)).Insert(expected, "s"), text.Value);
    }

    [TestMethod]
    public void WhatTheSourceDoesNotTake_LeavesAllSteps()
    {
        var text = new State<string>("oak");
        var box = new TextBox().Text(new Binding<string>(text, WithoutHash.Default));
        using var app = Show(box);
        app.PressKey(Key.End);
        app.Type("s");
        app.PressKey(Key.Z, KeyModifiers.Control);
        app.Type("#");
        Assert.AreEqual("oak", text.Value);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("oaks", text.Value, "What was undone can still come back.");
        app.Type("#");
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(("oak", "oak"), (text.Value, app.Find(Role.TextBox).Value));
    }

    [TestMethod]
    public void WhatTheSourceMakesOfAWord_IsOneStepWithIt()
    {
        var text = new State<string>("OAK ");
        var box = new TextBox().Text(new Binding<string>(text, Capitals.Default));
        using var app = Show(box);
        app.PressKey(Key.End);
        app.Type("elm");
        Assert.AreEqual("OAK ELM", text.Value);
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("OAK ", app.Find(Role.TextBox).Value);
        app.PressKey(Key.Y, KeyModifiers.Control);
        Assert.AreEqual("OAK ELM", text.Value);
        app.Type("s");
        Assert.AreEqual("OAK ELMS", text.Value, "The caret is behind the word again.");
    }

    private static TestApplication Show(TextField field)
    {
        var app = TestApplication.Show(field);
        app.Activate();
        field.Focus();
        return app;
    }

    private sealed class WithoutHash() : BindingAccessor<string>("WithoutHash", isReadOnly: false, isCorrected: false)
    {
        public static readonly WithoutHash Default = new();

        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value) => ((State<string>)owner).Value = value.Replace("#", "", StringComparison.Ordinal);
    }

    private sealed class Capitals() : BindingAccessor<string>("Capitals", isReadOnly: false, isCorrected: false)
    {
        public static readonly Capitals Default = new();

        public override string GetValue(object owner) => ((State<string>)owner).Value;

        public override void SetValue(object owner, string value) => ((State<string>)owner).Value = value.ToUpperInvariant();
    }
}
