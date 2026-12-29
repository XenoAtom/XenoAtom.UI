// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The first application of the readme: a button and a text that follows a value.</summary>
[TestClass]
public sealed class CounterTests
{
    [TestMethod]
    public void Button_WorksWithPointerKeysAndActions()
    {
        using var app = new TestApplication(CreateCounter);
        var (button, text) = (app.Find(Role.Button, "Click"), app.Find(Role.Text));
        Assert.AreEqual("Clicked 0 times", text.Name);

        button.Click();
        Assert.AreEqual("Clicked 1 times", text.Name);

        button.Focus();
        app.PressKey(Key.Enter);
        Assert.AreEqual("Clicked 2 times", text.Name);
        app.PressKey(Key.Space);
        Assert.AreEqual("Clicked 3 times", text.Name);

        button.Press();
        Assert.AreEqual("Clicked 4 times", text.Name);
    }

    internal static Window CreateCounter()
    {
        var count = new State<int>(0);
        return new Window("Counter")
        {
            Width = 260,
            Height = 180,
            Content = new VStack(
                new TextBlock(() => $"Clicked {count.Value} times"),
                new Button("Click").Primary().Click(() => count.Value++),
                new HStack(new Button("Normal"), new Button("Quiet") { Kind = ButtonKind.Quiet }, new Button("Off") { IsEnabled = false }) { Spacing = 8 })
            {
                Spacing = 12,
            }.Padding(16),
        };
    }
}
