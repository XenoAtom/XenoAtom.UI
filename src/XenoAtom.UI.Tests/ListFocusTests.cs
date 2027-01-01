// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Everybody can see whether the list has the keyboard, or a control in one of its rows.</summary>
[TestClass]
public sealed class ListFocusTests
{
    [TestMethod]
    [DataRow(false, SelectionMode.One)]
    [DataRow(true, SelectionMode.One)]
    [DataRow(false, SelectionMode.Several)]
    public void TheKeyboard_ComesFromAButtonInTheSelectedRow_AndCanBeSeen(bool isDraft, SelectionMode mode)
    {
        var list = Create();
        list.SelectionMode = mode;
        using var app = Show(list, isDraft);
        var row = app.Find(Role.ListItem, "Row 2");
        row.Click();
        Assert.IsTrue(row.IsSelected);
        app.Find(Role.Button, "Open 2").Click();
        app.FinishMotion();
        var before = app.Capture();
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.FinishMotion();
        Assert.IsTrue(list.IsFocused);
        Assert.IsFalse(BitmapComparison.Compare(before, app.Capture()).IsEqual);
    }

    [TestMethod]
    public void TheList_KeepsItsColor_WhileItsMenuIsOpen()
    {
        var list = Create().ContextMenu(new Menu(new MenuItem("Remove")));
        using var app = Show(list, isDraft: false);
        var row = app.Find(Role.ListItem, "Row 2");
        row.Click();
        Assert.IsTrue(list.Rows.Find(1)!.IsListFocused);
        row.RightClick();
        Assert.IsFalse(list.IsFocused);
        Assert.IsTrue(list.Rows.Find(1)!.IsListFocused);
    }

    private static ListView<int, int> Create()
        => new(new BindableList<int>([1, 2, 3]), static item => item) { ItemContent = static (item, _) => new HStack(new Button(new TextBlock(() => $"Open {item.Value}")), new TextBlock(() => $"Row {item.Value}")) { Spacing = 8 } };

    private static TestApplication Show(Visual content, bool isDraft)
    {
        var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 240, Content = content });
        app.Run(() => app.Application.Use(isDraft ? new DraftSkin() : Skin.Default));
        return app;
    }
}
