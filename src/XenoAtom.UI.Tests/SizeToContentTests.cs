// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class SizeToContentTests
{
    private static ScriptedPlatform CreatePlatform() => new() { Updated = static (window, request) => window.Resize(request.Size.Width, request.Size.Height) };

    [TestMethod]
    public void Window_IsAsLargeAsItsContent_FromTheFirstFrameOn()
    {
        var content = new Probe(230, 90);
        var window = new Window("Test") { SizeToContent = true, Content = content };
        using var test = HostingTests.Start(CreatePlatform(), window);
        test.Turn();
        Assert.IsTrue(test.Window.Request.SizeToContent);
        Assert.AreEqual(new SizeF64(230, 90), window.Size);
        Assert.AreEqual(new SizeF64(230, 90), test.Window.Frames[0].Metrics.Size, "Nobody has seen another size.");
        content.Wanted = new SizeF64(100, 200);
        test.Turn();
        Assert.AreEqual(new SizeF64(100, 200), window.Size);
        Assert.AreEqual(new SizeF64(100, 200), test.Window.Frames[^1].Metrics.Size);
    }

    [TestMethod]
    public void PlatformThatSaysNo_ShowsTheWindowNevertheless()
    {
        var window = new Window("Test") { SizeToContent = true, Content = new Probe(230, 90) };
        using var test = HostingTests.Start(new ScriptedPlatform(), window);
        test.Turn();
        Assert.HasCount(1, test.Window.Frames);
        Assert.AreEqual(new SizeF64(960, 640), window.Size);
    }

    [TestMethod]
    public void Limits_Count()
    {
        var window = new Window("Test") { SizeToContent = true, MinSize = new SizeF64(100, 80), MaxSize = new SizeF64(200, 0), Content = new Probe(500, 20) };
        using var app = new TestApplication(() => window);
        Assert.AreEqual(80, window.Size.Height);
        window.Content = new Probe(20, 300);
        app.Turn();
        Assert.AreEqual(new SizeF64(100, 300), window.Size);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.SizeToContent = false);
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void TextInASmallWindow_HasItsLine(double scale)
    {
        var text = new TextBlock("A question that is a little longer?");
        using var app = new TestApplication(() => new Window("Test") { SizeToContent = true, Content = new Plate(text) }, scale);
        var height = text.Size.Height;
        Assert.IsGreaterThan(100, text.Size.Width);
        Assert.IsLessThan(30, height);
        Assert.AreEqual(app.Window.Size.Width, text.Size.Width + 32, 1);
    }

    [TestMethod]
    public void ContentThatGoesOnToGrow_DoesNotKeepTheApplicationBusy()
    {
        // The content wants more than the window, whatever the window has.
        var content = new Greedy();
        var window = new Window("Test") { SizeToContent = true, Content = content };
        using var test = HostingTests.Start(CreatePlatform(), window);
        for (var i = 0; i < 10; i++)
        {
            test.Runner.Turn();
        }

        Assert.IsTrue(test.Runner.IsRunning);
    }

    private sealed class Greedy : Visual
    {
        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Math.Min(5000, Window!.Size.Width + 1), 20));
    }
}
