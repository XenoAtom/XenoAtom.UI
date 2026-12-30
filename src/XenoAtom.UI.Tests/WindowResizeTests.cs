// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class WindowResizeTests
{
    [TestMethod]
    public void Window_GetsAnotherSizeWithinItsLimits()
    {
        var window = new Window("Test") { Width = 300, Height = 200, MinSize = new SizeF64(100, 80), MaxSize = new SizeF64(400, 0) };
        using var app = new TestApplication(() => window);
        window.Resize(new SizeF64(350, 900));
        app.Turn();
        Assert.AreEqual(new SizeF64(350, 900), window.Size);
        window.Resize(new SizeF64(1000, 10));
        app.Turn();
        Assert.AreEqual(new SizeF64(400, 80), window.Size);
        Assert.AreEqual((300, 200), (window.Width, window.Height), "They are for the next time that it opens.");
    }

    [TestMethod]
    public void WindowThatFillsTheScreen_KeepsItsSize()
    {
        var window = new Window("Test") { Width = 300, Height = 200 };
        using var app = new TestApplication(() => window);
        app.FindWindow("Test").ChangeState(WindowState.Maximized);
        var size = window.Size;
        window.Resize(new SizeF64(350, 250));
        app.Turn();
        Assert.AreEqual(size, window.Size);
    }

    [TestMethod]
    public void WrongCalls_AreRefused()
    {
        var window = new Window("Test") { SizeToContent = true };
        using var app = new TestApplication(() => window);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.Resize(new SizeF64(300, 200)));
        var other = new Window("Closed");
        other.Resize(new SizeF64(300, 200));
        foreach (var length in new[] { 0, -1, double.NaN, double.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => other.Resize(new SizeF64(length, 200)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => other.Resize(new SizeF64(300, length)));
        }
    }
}
