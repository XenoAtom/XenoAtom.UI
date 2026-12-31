// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Packing;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Docs.Tests;

/// <summary>The app that the page "A small app, step by step" of the guide builds does what the page says.</summary>
[TestClass]
public sealed class PackingTests
{
    [TestMethod]
    public void AnItem_IsAdded_WithEnter()
    {
        var list = new PackingList("Passport");
        using var app = new TestApplication(() => MainWindow.Create(list));

        app.Find(Role.TextBox, "New item").Click();
        app.Type("Camera");
        app.PressKey(Key.Enter);
        app.Find(Role.CheckBox, "Camera").Click();

        Assert.IsTrue(app.Exists(Role.Text, "1 of 2 packed"));
    }

    [TestMethod]
    public void Add_NeedsAName()
    {
        using var app = Open();
        Assert.IsFalse(app.Find(Role.Button, "Add").IsEnabled);
        app.Find(Role.TextBox, "New item").Fill("Camera");
        app.Find(Role.Button, "Add").Click();
        Assert.IsTrue(app.Exists(Role.CheckBox, "Camera"));
        Assert.IsFalse(app.Find(Role.Button, "Add").IsEnabled);
    }

    [TestMethod]
    public void ToPack_ShowsOnlyWhatIsLeft()
    {
        using var app = Open();
        app.Find(Role.RadioButton, "To pack").Click();
        app.Find(Role.CheckBox, "Passport").Click();
        Assert.IsFalse(app.Exists(Role.CheckBox, "Passport"));
        app.Find(Role.RadioButton, "All").Click();
        Assert.IsTrue(app.Exists(Role.CheckBox, "Passport"));
    }

    [TestMethod]
    public void Remove_CanBeUndone()
    {
        using var app = Open();
        app.Find(Role.Button, "Remove Passport").Click();
        Assert.IsTrue(app.Exists(Role.Text, "0 of 1 packed"));
        app.Find(Role.Button, "Undo").Click();
        Assert.IsTrue(app.Exists(Role.CheckBox, "Passport"));
    }

    private static TestApplication Open()
    {
        var list = new PackingList("Passport", "Train tickets");
        return new TestApplication(() => MainWindow.Create(list));
    }
}
