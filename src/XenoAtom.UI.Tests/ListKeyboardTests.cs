// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list has the keyboard itself, and not the scroll viewer in it.</summary>
[TestClass]
public sealed class ListKeyboardTests
{
    private static ListView<string, string> CreateList() => new(["Ada", "Bach", "Cage", "Dufay", "Elgar", "Franck", "Grieg", "Haydn"], static name => name)
    {
        ItemContent = static (name, _) => new TextBlock(name.Value),
        Name = "Names",
        ItemText = static name => name,
        Height = 100,
        Width = 200,
    };

    [TestMethod]
    public void AClick_GivesTheKeyboardToTheList()
    {
        var list = CreateList();
        using var app = TestApplication.Show(list);
        app.Find(Role.ListItem, "Bach").Click();
        Assert.AreSame(list, app.Window.FocusedVisual);

        // To find an item by its first letters, the list has to get the text.
        app.Type("e");
        Assert.AreEqual(4, list.CurrentIndex);
    }

    [TestMethod]
    public void Tab_StopsOnceInAList()
    {
        var (before, list, after) = (new Button("Before"), CreateList(), new Button("After"));
        using var app = TestApplication.Show(new VStack(before, list, after));
        app.Find(Role.ListItem, "Bach").Click();
        app.PressKey(Key.Tab);
        Assert.AreSame(after, app.Window.FocusedVisual);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreSame(list, app.Window.FocusedVisual);
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreSame(before, app.Window.FocusedVisual);
    }
}
