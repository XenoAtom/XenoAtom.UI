// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A row of segments keeps the keyboard, and its choice is what a reader says.</summary>
[TestClass]
public class ReaderSegmentTests
{
    [TestMethod]
    public void TheChoice_HasTheKeyboardForAReader()
    {
        var bridge = new ModelBridge();
        var size = new State<string?>("Small");
        using var app = new TestApplication(() => new Window("Test") { Content = new SegmentedControl<string?>(size, static name => new TextBlock(name ?? ""), "Small", "Large").Name("Size") }, new TestOptions { ScreenReaders = bridge });
        app.Activate();
        app.PressKey(Key.Tab);
        app.Turn();
        Assert.AreEqual(bridge.Window.Model.Find("Size").Id, bridge.Window.Model.Focus);
        AssertActive("Small");
        app.PressKey(Key.Right);
        app.Turn();
        Assert.AreEqual("Large", size.Value);
        AssertActive("Large");
        app.Run(() => size.Value = null);
        app.Turn();
        Assert.IsNull(bridge.Window.Model.Find("Size").ActiveDescendant);

        void AssertActive(string name) => Assert.AreEqual(bridge.Window.Model.Find(name).Id, bridge.Window.Model.Find("Size").ActiveDescendant);
    }
}
