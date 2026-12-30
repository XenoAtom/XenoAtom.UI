// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Faults that <see cref="TestApplication.Explore(Func{Window}, int, int)"/> has found in the framework, each as short as it gets.</summary>
[TestClass]
public sealed class ExploredFaultTests
{
    [TestMethod]
    public void AScrollViewerWithoutAnyRoom_IsNoStopForTab()
    {
        var viewer = new ScrollViewer(new Probe(50, 100));
        var button = new Button("OK");
        using var app = TestApplication.Show(new VStack(viewer, button));
        viewer.Height = 40;
        app.Turn();
        app.PressKey(Key.Tab);
        Assert.IsTrue(viewer.IsFocused);
        viewer.Height = 0;
        app.Turn();
        app.PressKey(Key.Tab);
        Assert.IsTrue(button.IsFocused);
        app.PressKey(Key.Tab);
        Assert.IsTrue(button.IsFocused, "Nobody would see where the keyboard is.");
    }
}
