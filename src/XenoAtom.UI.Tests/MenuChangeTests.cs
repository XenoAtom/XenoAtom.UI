// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Items that come and go while a menu is open.</summary>
[TestClass]
public sealed class MenuChangeTests
{
    [TestMethod]
    public void Items_GoFromAnOpenMenu()
    {
        var (first, second) = (new MenuItem("First", static () => { }), new MenuItem("Second", static () => { }));
        var menu = new Menu(first, second);
        var button = new Button("Open");
        button.Clicked += (_, _) => menu.Open(button);
        using var app = TestApplication.Show(button);
        app.Find(Role.Button, "Open").Click();
        Assert.HasCount(2, app.FindAll(Role.MenuItem));
        Assert.IsTrue(menu.Remove(first));
        Assert.IsFalse(menu.Remove(first));
        app.Turn();
        Assert.AreEqual("Second", app.Find(Role.MenuItem).Name);
        Assert.IsNull(first.ParentMenu);
        Assert.AreSame(menu, second.ParentMenu);
        menu.Clear();
        menu.Add(new MenuItem("Third", static () => { }));
        app.Turn();
        Assert.AreEqual("Third", app.Find(Role.MenuItem).Name);
    }
}
