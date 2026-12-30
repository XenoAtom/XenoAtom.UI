// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The keys of a menu choose an item, also while its scroll area could scroll with them.</summary>
[TestClass]
public sealed class MenuKeyTests
{
    [TestMethod]
    public void Keys_ChooseInALongMenu()
    {
        var (menu, items, button) = Create(40);
        using var app = new TestApplication(() => new Window("Keys") { Width = 300, Height = 200, Content = new VStack(button) });
        app.Run(() => menu.Open(button));
        foreach (var (key, chosen) in new[] { (Key.Down, 0), (Key.Down, 1), (Key.End, 39), (Key.Up, 38), (Key.Home, 0), (Key.Up, 39) })
        {
            app.PressKey(key);
            Assert.AreSame(items[chosen], app.Window.FocusedVisual, $"{key}");
        }
    }

    [TestMethod]
    public void PageDown_StillScrollsALongMenu()
    {
        var (menu, items, button) = Create(40);
        using var app = new TestApplication(() => new Window("Keys") { Width = 300, Height = 200, Content = new VStack(button) });
        app.Run(() => menu.Open(button));
        app.PressKey(Key.Down);
        Assert.AreSame(items[0], app.Window.FocusedVisual);
        app.PressKey(Key.PageDown);
        app.FinishMotion();
        Assert.IsGreaterThan(0, app.FindAll<ScrollViewer>().Max(static viewer => viewer.Visual.Offset.Y));
    }

    private static (Menu Menu, MenuItem[] Items, Button Button) Create(int count)
    {
        var items = Enumerable.Range(1, count).Select(static i => new MenuItem($"Item {i}", static () => { })).ToArray();
        return (new Menu(items), items, new Button("More"));
    }
}
