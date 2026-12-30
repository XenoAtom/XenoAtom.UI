// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A tree whose rows are beside each other, so each one tells its level itself.</summary>
[TestClass]
public class ReaderTreeTests
{
    [TestMethod]
    public void AnItem_HasItsLevelAndItsPlaceBesideOthers()
    {
        var items = new BindableList<int>([1, 2]);
        var children = new BindableList<int>([11, 12, 13]);
        var bridge = new ModelBridge();
        using var app = new TestApplication(
            () => new Window("Test") { Content = new TreeView<int, int>(items, static item => item, item => item == 1 ? children : null) { Name = "Numbers", ItemText = static item => $"{item}", Width = 200, Height = 200 } },
            new TestOptions { ScreenReaders = bridge });
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.Turn();
        var model = bridge.Window.Model;
        var tree = model.Find("Numbers");
        Assert.AreEqual("12", model[tree.ActiveDescendant!.Value].Label);
        Assert.AreEqual((1, 1), (model.Find("12").Level!.Value, model.Find("12").PositionInSet!.Value));
        Assert.AreEqual((0, 1), (model.Find("2").Level!.Value, model.Find("2").PositionInSet!.Value));
        Assert.AreEqual((true, null), (model.Find("1").IsExpanded, model.Find("2").IsExpanded));

        // A reader would say it of each item, and it is the number of all rows.
        Assert.IsNull(tree.SizeOfSet);
    }
}
