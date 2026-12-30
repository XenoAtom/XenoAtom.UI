// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What is in a control goes through the visuals of a renderer and back, also in the middle of something.</summary>
[TestClass]
public sealed class ComposedContentTests
{
    [TestMethod]
    public void AnEdit_IsCommitted_BeforeTheFieldGoesIntoOtherVisuals()
    {
        var committed = new List<int>();
        var field = TextBox.For<int>();
        field.OnCommitted(_ => committed.Add(field.Value));
        var plate = new Plate(field);
        using var app = Show(plate);
        app.Run(() => field.Focus());
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Type("007");
        plate.Use(new Around());
        app.Turn();
        Assert.AreEqual("7", string.Join(", ", committed));
        Assert.IsTrue(field.IsFocused, "The keyboard comes back.");
        app.Type("1");
        app.Find(Role.Button, "After").Focus();
        Assert.HasCount(2, committed);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AField_WhoseTextIsNotShown_CanBeUsed(bool isFocused)
    {
        var field = new TextBox { Name = "Host", Text = "melody", Width = 100 };
        using var app = Show(field);
        app.Run(() => field.Focus());
        if (!isFocused)
        {
            app.Run(() => field.IsEnabled = false);
            app.Run(() => field.IsEnabled = true);
        }

        field.Use(new Empty<TextField>());
        app.Turn();
        app.Find(Role.TextBox).Click();
        app.Find(Role.TextBox).DoubleClick();
        app.PressKey(Key.End);
        app.PressKey(Key.Home, KeyModifiers.Shift);
        app.PressKey(Key.Backspace);
        Assert.AreEqual("", field.Text);
        app.Find(Role.TextBox).Fill("x");
        Assert.AreEqual("x", field.Text);
        Assert.IsNull(app.TextInput, "Nobody writes where no caret is.");
    }

    [TestMethod]
    public void AField_ThatBeginsWithoutItsText_CanBeUsed()
    {
        var field = new TextBox { Name = "Host", Text = "melody", Width = 100 }.Use(new Empty<TextField>());
        using var app = Show(field);
        app.Find(Role.TextBox).Click();
        app.PressKey(Key.Backspace);
        Assert.AreEqual(5, field.Text!.Length);
    }

    [TestMethod]
    public void ARadioButtonOfARenderer_IsNoChoice()
    {
        var chosen = new State<int>(1);
        var second = new RadioButton<int>(2, new TextBlock("Two"));
        using var app = Show(new RadioGroup<int>(new VStack(new RadioButton<int>(1, new TextBlock("One")), new Plate(second).Use(new WithRadioButton()))).Value(chosen));
        app.Run(() => app.Find<RadioButton<int>>(static button => button.Value == 1).Focus());
        app.PressKey(Key.Down);
        Assert.AreEqual(2, chosen.Value);
        app.PressKey(Key.Down);
        Assert.AreEqual(1, chosen.Value);
    }

    [TestMethod]
    public void ContentThatIsReplacedWhileItLeaves_GoesWithTheControl()
    {
        var (next, button) = (new TextBlock("Next"), new Button());
        button.Content = new Leaver(() => button.Content = next);
        var stack = new VStack(button);
        using var app = Show(stack);
        button.Use(new Empty<Button>());
        app.Turn();
        Assert.IsNull(next.Window, "No part shows it.");
        app.Run(() => stack.Remove(button));
        Assert.IsNull(next.Window);
        button.Use(TimbreButton.Default);
        app.Run(() => stack.Add(button));
        Assert.AreSame(app.Window, next.Window);
    }

    [TestMethod]
    public void WhatARendererKeeps_CanFailAtTheEnd()
    {
        var button = new Button("Save").Use(new Keeper());
        var stack = new VStack(button);
        using var app = Show(stack);
        Assert.ThrowsExactly<NotSupportedException>(() => stack.Remove(button));
        Assert.IsNull(button.Parent);
        Assert.IsNull(button.Window);
        app.Run(() => stack.Add(button));
        Assert.AreSame(app.Window, button.Window);
        button.Use(TimbreButton.Default);
        Assert.ThrowsExactly<NotSupportedException>(app.Turn);
    }

    private static TestApplication Show(Visual visual)
        => new(() => new Window("Test") { Width = 300, Height = 200, Content = new VStack(visual, new Button("After")) }, new TestOptions { RecordFolder = null });

    private sealed class Around : ComposedRenderer<Plate>
    {
        protected override Visual Build(Plate control) => new VStack(new TextBlock("Above"), Part(control, () => control.Content));
    }

    private sealed class WithRadioButton : ComposedRenderer<Plate>
    {
        protected override Visual Build(Plate control) => new VStack(new RadioButton<int>(99, new TextBlock("Picture")), Part(control, () => control.Content));
    }

    private sealed class Empty<T> : ComposedRenderer<T> where T : Control
    {
        protected override Visual Build(T control) => new Probe(60, 20);
    }

    private sealed class Leaver(Action left) : Visual
    {
        private bool _hasLeft;

        protected override void OnDetached()
        {
            if (!_hasLeft)
            {
                _hasLeft = true;
                left();
            }
        }
    }

    private sealed class Keeper : TimbreButton
    {
        public override void Render(Button control, DrawContext context)
        {
            Keep(control, static () => new Failing());
            base.Render(control, context);
        }

        private sealed class Failing : IDisposable
        {
            public void Dispose() => throw new NotSupportedException();
        }
    }
}
