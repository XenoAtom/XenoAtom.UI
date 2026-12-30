// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class TextFieldMenuTests
{
    [TestMethod]
    public void MenuOfAFieldThatCanOnlyBeRead_ChangesNothing()
    {
        var box = new TextBox { Name = "Path", Text = "melody", IsReadOnly = true };
        using var app = new TestApplication(() => new Window("Test") { Content = box });
        app.System.Clipboard.Text = "other";
        box.Focus();
        box.SelectAll();
        app.PressKey(Input.Key.F10, Input.KeyModifiers.Shift);
        app.Turn();
        CollectionAssert.AreEqual((string[])["Copy", "Select all"], app.FindAll(Role.MenuItem).Where(static item => (item.States & SemanticStates.Disabled) == 0).Select(static item => item.Name).ToArray());
        app.Find(Role.MenuItem, "Copy").Click();
        Assert.AreEqual("melody", app.System.Clipboard.Text);
        Assert.AreEqual("melody", box.Text);
    }
}
