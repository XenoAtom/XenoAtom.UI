// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Enter in a question presses the safe button, while the main one stands out. A person sees this, also after a click.</summary>
[TestClass]
public sealed class DialogKeyboardTests
{
    [TestMethod]
    public void TheSafeButton_HasTheRing_AfterAClick()
    {
        var button = new Button("Reset");
        var answer = "";
        button.Click(async () => answer = (await new Dialog("Reset all?", null, new DialogButton("Reset") { IsMain = true }, DialogButton.Cancel).ShowAsync(button)).Text);
        using var app = TestApplication.Show(button);
        app.Find(Role.Button, "Reset").Click();
        Assert.IsTrue(app.Window.IsFocusVisible);
        app.PressKey(Key.Enter);
        Assert.AreEqual("Cancel", answer);
    }

    [TestMethod]
    public void OneButton_GetsNoRing_AfterAClick()
    {
        var button = new Button("About");
        button.Click(async () => await new Dialog("Version 1", null).ShowAsync(button));
        using var app = TestApplication.Show(button);
        app.Find(Role.Button, "About").Click();
        Assert.IsFalse(app.Window.IsFocusVisible);
    }
}
