// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Alt and the arrows move the tab that has the keyboard, as they move the rows of a list.</summary>
[TestClass]
public sealed class TabMoveTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AltAndAnArrow_MoveTheTab(bool isRightToLeft)
    {
        var view = new TabView(new Tab("One", new TextBlock("1")), new Tab("Two", new TextBlock("2")) { IsVisible = false }, new Tab("Three", new TextBlock("3")) { IsEnabled = false }, new Tab("Four", new TextBlock("4")));
        using var app = new TestApplication(() => new Window("Test") { Width = 400, Height = 200, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = view });
        var (forth, back) = isRightToLeft ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        var tab = view.Tabs[0];
        app.Run(() => tab.Focus());
        app.PressKey(forth, KeyModifiers.Alt);

        // It passes one that is hidden and that no user sees, and stops beside the next one.
        Assert.AreEqual("Two Three One Four", GetNames());
        app.PressKey(forth, KeyModifiers.Alt);
        app.PressKey(forth, KeyModifiers.Alt);
        Assert.AreEqual("Two Three Four One", GetNames());
        Assert.IsTrue(tab.IsFocused);
        Assert.AreSame(tab, view.SelectedTab);
        app.PressKey(back, KeyModifiers.Alt);
        Assert.AreEqual("Two Three One Four", GetNames());
        app.Run(() => view.CanMoveTabs = false);
        app.PressKey(back, KeyModifiers.Alt);
        Assert.AreEqual("Two Three One Four", GetNames());

        string GetNames() => string.Join(' ', view.Tabs.Select(static tab => tab.Text));
    }
}
