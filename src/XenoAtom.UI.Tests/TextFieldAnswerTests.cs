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
}
