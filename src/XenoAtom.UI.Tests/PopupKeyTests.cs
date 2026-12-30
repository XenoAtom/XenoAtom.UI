// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The key that closes a popup belongs to the popup, and not to what has the keyboard afterwards.</summary>
[TestClass]
public sealed class PopupKeyTests
{
    [TestMethod]
    public void EnterThatClosesAPopup_DoesNotPressItsButton()
    {
        var opened = 0;
        Popup popup = null!;
        popup = new Popup(new TextBox { Name = "Find" }.OnCommitted(_ => popup.Close()));
        var button = new Button("Open");
        button.Click(() =>
        {
            opened++;
            popup.Open(button);
        });
        using var app = TestApplication.Show(button);
        app.Activate();
        button.Focus();
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.IsTrue(app.Find(Role.TextBox, "Find").IsFocused);
        app.Type("x");
        app.PressKey(Key.Enter);
        app.FinishMotion();
        Assert.IsFalse(popup.IsOpen);
        Assert.AreEqual(1, opened);
        Assert.IsTrue(button.IsFocused);
        app.PressKey(Key.Enter);
        Assert.AreEqual(2, opened);
    }
}
