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
        Assert.AreEqual(new SizeF64(200, 80), window.Size, "Also for content that does not care about its limits.");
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
        Assert.AreEqual(app.Window.Size.Width, text.Size.Width + 24, 1);
    }

    [TestMethod]
    public void ContentThatIsNeverContent_IsShown_AndDoesNotKeepTheApplicationBusy()
    {
        // One wants more than the window, whatever the window has. The other one changes its mind with each size.
        foreach (var content in new Changing[] { new(static width => width + 1), new(static width => width > 200 ? 100 : 300) })
        {
            var updates = 0;
            var platform = new ScriptedPlatform
            {
                Updated = (window, request) =>
                {
                    updates++;
                    window.Resize(request.Size.Width, request.Size.Height);
                },
            };
            var time = new ManualTime();
            using var test = new ScriptedRun(platform, new Window("Test") { SizeToContent = true, Content = content }, time);
            for (var i = 0; i < 30; i++)
            {
                time.Advance(TimeSpan.FromSeconds(i / 10));
                test.Runner.Turn();
            }

            Assert.IsNotEmpty(test.Window.Frames);
            Assert.IsLessThan(12, updates);

            // When the content has settled, its size counts again.
            content.Want(static _ => 150);
            test.Turn();
            Assert.AreEqual(new SizeF64(150, 20), test.Window.Frames[^1].Metrics.Size);
        }
    }

    [TestMethod]
    public void WindowThatOpensAgain_WaitsForItsSizeAgain()
    {
        using var test = HostingTests.Start(CreatePlatform(), new Window("Main"));
        var window = new Window("Dialog") { SizeToContent = true, Content = new Probe(100, 50) };
        for (var i = 0; i < 2; i++)
        {
            Application.Current.Show(window);
            test.Turn();
            Assert.AreEqual(new SizeF64(100, 50), test.Platform.Windows[1].Frames[0].Metrics.Size);
            window.Close();
            test.Turn();
        }
    }

    [TestMethod]
    public void AnswerToAnOlderQuestion_DoesNotShowTheWindow()
    {
        // The content goes from one size to another and back, and the window thread is behind.
        var content = new Probe(200, 100);
        var updates = 0;
        var platform = new ScriptedPlatform
        {
            Updated = (window, request) =>
            {
                window.Resize(request.Size.Width, request.Size.Height);
                if (++updates < 3)
                {
                    // Before anybody hears of the answer.
                    content.Wanted = updates == 1 ? new SizeF64(300, 150) : new SizeF64(200, 100);
                }
            },
        };
        using var test = HostingTests.Start(platform, new Window("Test") { SizeToContent = true, Content = content });
        test.Turn();
        Assert.AreEqual(new SizeF64(200, 100), test.Window.Frames[0].Metrics.Size);
    }

    [TestMethod]
    public void ContentThatChangesOften_GetsEachSize()
    {
        var content = new Probe(100, 50);
        var window = new Window("Test") { SizeToContent = true, Content = content };
        using var app = new TestApplication(() => window);
        for (var i = 1; i < 15; i++)
        {
            content.Wanted = new SizeF64(100 + i, 50);
            app.Turn();
            Assert.AreEqual(content.Wanted, window.Size);
        }
    }

    [TestMethod]
    [DataRow(5)]
    [DataRow(8)]
    [DataRow(17)]
    public void ContentThatChangesFasterThanTheWindow_HasItsLastSize(int count)
    {
        // The system gives each size, but only after the content has the next one. This is not a content that is never content.
        var content = new Probe(100, 50);
        var window = new Window("Test") { SizeToContent = true, Content = content };
        var time = new ManualTime();
        using var test = new ScriptedRun(new ScriptedPlatform(), window, time);
        test.Turn();
        for (var i = 1; i <= count; i++)
        {
            var asked = test.Window.Request.Size;
            content.Wanted = new SizeF64(100 + (i * 10), 50);
            test.Window.Resize(asked.Width, asked.Height);
            test.Turn();
        }

        for (var i = 0; i < 3; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            test.Turn();
            var asked = test.Window.Request.Size;
            test.Window.Resize(asked.Width, asked.Height);
            test.Turn();
        }

        Assert.AreEqual(content.Wanted, window.Size);
    }

    [TestMethod]
    public void WindowThatOpensOften_HasItsSizeEachTime()
    {
        using var app = new TestApplication(() => new Window("Main"));
        var content = new Probe(100, 50);
        var window = new Window("Test") { SizeToContent = true, Content = content };
        for (var i = 1; i < 15; i++)
        {
            Application.Current.Show(window);
            app.Turn();
            Assert.AreEqual(content.Wanted, window.Size, $"Open {i}");
            window.Close();
            app.Turn();
        }
    }

    private sealed class Changing(Func<double, double> getWidth) : Visual
    {
        private readonly State<Func<double, double>> _getWidth = new(getWidth);

        public void Want(Func<double, double> width) => _getWidth.Value = width;

        protected override SizeHints OnMeasure(MeasureContext context) => new(new SizeF64(Math.Min(5000, _getWidth.Value(Window!.Size.Width)), 20));
    }
}
