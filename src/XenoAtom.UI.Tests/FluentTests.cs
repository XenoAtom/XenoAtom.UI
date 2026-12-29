// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class FluentTests
{
    [TestMethod]
    public void Properties_FollowStatesInARunningApplication()
    {
        var (width, isOn) = (new State<double>(100), new State<bool>(true));
        using var app = new TestApplication(() => new Window("Test")
        {
            Content = new Button("Go").Width(width).Height(() => width.Value / 2).IsEnabled(isOn),
        });
        var button = app.Find(Role.Button);
        Assert.AreEqual(new SizeF64(100, 50), button.Bounds.Size);
        Assert.IsFalse(button.States.HasFlag(SemanticStates.Disabled));

        width.Value = 200;
        isOn.Value = false;
        app.Turn();
        Assert.AreEqual(new SizeF64(200, 100), button.Bounds.Size);
        Assert.IsTrue(button.States.HasFlag(SemanticStates.Disabled));
    }

    [TestMethod]
    public void Null_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentNullException>(static () => new Button("Go").Width((Func<double>)null!));
    }
}
