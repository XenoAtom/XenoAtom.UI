// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>In a narrow list with large texts, the name of a group can be higher than the list. The row to which the keys go is seen all the same.</summary>
[TestClass]
public sealed class ListTallHeaderTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(9)]
    public void TheKeyboard_ComesToAPlaceBelowAHighHeader_AndTheListShowsIt(int value)
    {
        var place = new State<int>(value);
        var list = new NavigationList<int>(place, new BindableList<int>(Enumerable.Range(1, 12)))
        {
            Name = "Places",
            Width = 40,
            Height = 90,
            ItemText = static row => $"Place {row}",
            ItemGroup = static row => row % 2 == 0 ? "Even" : "Odd",
        };
        var before = new Button("Before");
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = new VStack(before, list) });
        app.System.TextScale = 2;
        app.Run(() => before.Focus());
        app.PressKey(Key.Tab);
        app.FinishMotion();
        Assert.IsTrue(list.IsFocused);

        var row = list.Rows.Find(list.CurrentIndex)!;
        var header = list.Rows.Find(list.CurrentIndex - (value == 1 ? 1 : 5))!;
        Assert.IsTrue(header.IsHeader);
        Assert.IsGreaterThan(list.ScrollPart.Viewport.Height, header.Size.Height, "The name of the group is higher than the list.");
        Assert.AreEqual(row.Size.Height, SnapshotBuilder.GetVisibleBounds(row).Height, .5, "The row with the keys is seen whole.");
    }
}
