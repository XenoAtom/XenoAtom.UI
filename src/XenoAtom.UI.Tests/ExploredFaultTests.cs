// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Faults that <see cref="TestApplication.Explore(Func{Window}, int, int)"/> has found in the framework, each as short as it gets.</summary>
[TestClass]
public sealed class ExploredFaultTests
{
    [TestMethod]
    public void ALongTextThatGetsTheKeyboardFromCode_ShowsItsCaret()
    {
        var field = new TextBox { Name = "Host", Width = 100 };
        using var app = TestApplication.Show(new VStack(new Button("Go"), field));
        app.Find(Role.TextBox).Fill(new string('w', 200));
        field.Focus();
        app.Turn();
        var left = field.View.Bind.Shown.Peek().Left;
        Assert.IsLessThan(-100, left);

        app.Run(field.View.InvalidateArrange);
        Assert.AreEqual(left, field.View.Bind.Shown.Peek().Left);
    }

    [TestMethod]
    public void ALongTextWhoseMenuOpensFromCode_ShowsItsCaret()
    {
        var field = new TextBox { Name = "Host", Width = 100 };
        using var app = TestApplication.Show(new VStack(new Button("Go"), field));
        app.Find(Role.TextBox).Fill(new string('w', 200));
        app.Find(Role.Button, "Go").Focus();
        ((ITestDriver)app).Perform(app.Find(Role.TextBox).Target, SemanticActions.ShowMenu, value: null);
        app.Turn();
        var left = field.View.Bind.Shown.Peek().Left;
        Assert.IsLessThan(-100, left);

        app.Run(field.View.InvalidateArrange);
        Assert.AreEqual(left, field.View.Bind.Shown.Peek().Left);
    }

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
