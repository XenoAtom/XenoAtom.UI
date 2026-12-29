// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class LayoutTests
{
    [TestMethod]
    public void VStack_PutsVisualsBelowEachOther()
    {
        var (first, second) = (new Probe(30, 10), new Probe(50, 20) { Margin = new InsetsF64(1, 2, 3, 4) });
        using var app = Show(new VStack(first, second) { Spacing = 5, Padding = new InsetsF64(10) });
        Assert.AreEqual(RectF64.FromSize(10, 10, 30, 10), GetBounds(first));
        Assert.AreEqual(RectF64.FromSize(11, 27, 50, 20), GetBounds(second));
        Assert.AreEqual(new SizeF64(74, 61), app.Window.Content!.Size);
    }

    [TestMethod]
    public void HStack_CentersVisualsInItsHeight()
    {
        var (first, second, third) = (new Probe(30, 10), new Probe(50, 20), new Probe(5, 6) { VerticalAlignment = VerticalAlignment.Bottom });
        using var app = Show(new HStack(first, second, third) { Spacing = 5 });
        Assert.AreEqual(RectF64.FromSize(0, 5, 30, 10), GetBounds(first));
        Assert.AreEqual(RectF64.FromSize(35, 0, 50, 20), GetBounds(second));
        Assert.AreEqual(RectF64.FromSize(90, 14, 5, 6), GetBounds(third));
    }

    [TestMethod]
    [DataRow(HorizontalAlignment.Auto, 0, 40)]
    [DataRow(HorizontalAlignment.Start, 0, 40)]
    [DataRow(HorizontalAlignment.Center, 30, 40)]
    [DataRow(HorizontalAlignment.End, 60, 40)]
    [DataRow(HorizontalAlignment.Stretch, 0, 100)]
    public void Alignment_PlacesAVisualInItsRoom(HorizontalAlignment alignment, double left, double width)
    {
        var probe = new Probe(40, 10) { HorizontalAlignment = alignment };
        using var app = Show(new VStack(probe) { Width = 100 });
        Assert.AreEqual(RectF64.FromSize(left, 0, width, 10), GetBounds(probe));
    }

    [TestMethod]
    public void WidthAndHeight_WinOverTheContent()
    {
        var probe = new Probe(40, 10) { Width = 70, Height = 5, HorizontalAlignment = HorizontalAlignment.Stretch };
        var odd = new Probe(40, 10) { Width = -1 };
        using var app = Show(new VStack(probe, odd));
        Assert.AreEqual(new SizeF64(70, 5), probe.Size);
        Assert.AreEqual(new SizeF64(0, 10), odd.Size);
        probe.Width = double.NaN;
        app.Turn();
        Assert.AreEqual(new SizeF64(40, 5), probe.Size, "The window is wider, and the stack follows its widest visual.");
    }

    [TestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    [DataRow(3)]
    public void Edges_AreOnPixels(double scale)
    {
        var visuals = Enumerable.Range(0, 20).Select(static i => new Probe(10.3 + i, 7.1) { Margin = new InsetsF64(.7, .3) }).ToArray();
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 400, Content = new VStack([.. visuals]) { Spacing = 1.1 } }, scale);
        foreach (var visual in visuals)
        {
            var bounds = GetBounds(visual);
            foreach (var edge in (double[])[bounds.Left, bounds.Top, bounds.Right, bounds.Bottom])
            {
                Assert.AreEqual(Math.Round(edge * scale), edge * scale, 1e-6, $"{bounds}");
            }

            Assert.IsTrue(bounds.Width >= visual.Wanted.Width - 1e-9, "Nothing is cut off.");
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void Text_KeepsItsLineAtEachScale(double scale)
    {
        var texts = Enumerable.Range(1, 40).Select(static i => new TextBlock(new string('w', i)) { Margin = new InsetsF64(.3 * i, 0) }).ToArray();
        using var app = new TestApplication(() => new Window("Test") { Width = 800, Height = 900, Content = new VStack([.. texts.Select(static text => new HStack(text))]) }, scale);
        foreach (var text in texts)
        {
            Assert.IsTrue(text.Size.Height < 20, $"{text.Text} has {text.Size}");
        }
    }

    [TestMethod]
    public void Text_GetsMoreLinesInANarrowWindow()
    {
        var text = new TextBlock("A text that is too long for one line of a narrow window.");
        var below = new Probe(10, 10);
        using var app = Show(new VStack(text, below));
        var lines = text.Size.Height / 18;
        Assert.IsTrue(lines >= 2, $"{lines}");
        Assert.AreEqual(text.Size.Height, below.Position.Y);

        app.Resize(new SizeF64(1000, 100));
        Assert.AreEqual(18, text.Size.Height);
        Assert.AreEqual(18, below.Position.Y);
        app.Resize(new SizeF64(200, 200));
        Assert.AreEqual(lines, text.Size.Height / 18);
    }

    [TestMethod]
    public void OnlyWhatChanges_RunsAgain()
    {
        var (first, second) = (new Probe(30, 10), new Probe(50, 20));
        using var app = Show(new VStack(new HStack(first), second));
        first.Take();
        second.Take();

        first.Fill = ThemeColor.Signal;
        app.Turn();
        Assert.AreEqual((0, 0, 1), first.Take());
        Assert.AreEqual((0, 0, 1), second.Take(), "Both are in one group.");

        // The same size: nobody else is asked.
        first.Wanted = new SizeF64(30, 10.0000000001);
        app.Turn();
        Assert.AreEqual((1, 1, 0), first.Take());
        Assert.AreEqual((0, 0, 0), second.Take());

        first.Wanted = new SizeF64(30, 15);
        app.Turn();
        Assert.AreEqual((1, 1, 1), first.Take());
        Assert.AreEqual((0, 0, 1), second.Take(), "It only moves.");
        Assert.AreEqual(15, second.Position.Y);
    }

    [TestMethod]
    public void NothingChanges_NothingRuns()
    {
        var probe = new Probe(30, 10);
        using var app = Show(probe);
        probe.Take();
        var frames = app.FrameCount;
        app.Turn();
        probe.Fill = ThemeColor.Accent;
        app.MovePointer(new PointF64(150, 90));
        Assert.AreEqual((0, 0, 0), probe.Take());
        Assert.AreEqual(frames, app.FrameCount);
    }

    [TestMethod]
    public void Children_CanComeAndGo()
    {
        var (first, second) = (new Probe(30, 10), new Probe(50, 20));
        var stack = new VStack(first);
        using var app = Show(stack);
        stack.Insert(0, second);
        app.Turn();
        Assert.AreEqual(20, first.Position.Y);
        Assert.AreSame(app.Window, second.Window);

        Assert.IsTrue(stack.Remove(second));
        Assert.IsFalse(stack.Remove(second));
        app.Turn();
        Assert.AreEqual(0, first.Position.Y);
        Assert.IsNull(second.Window);
        Assert.IsNull(second.Parent);

        second.Take();
        second.Wanted = new SizeF64(1, 1);
        app.Turn();
        Assert.AreEqual((0, 0, 0), second.Take());
        stack.Add(second);
        app.Turn();
        Assert.AreEqual(10, second.Position.Y);
        Assert.AreEqual(new SizeF64(1, 1), second.Size);
    }

    [TestMethod]
    public void Children_AreInOnePlaceOnly()
    {
        var probe = new Probe(1, 1);
        var (inner, other) = (new VStack(probe), new VStack());
        var outer = new VStack(inner);
        Assert.ThrowsExactly<InvalidOperationException>(() => other.Add(probe));
        Assert.ThrowsExactly<ArgumentException>(() => inner.Add(outer));
        Assert.ThrowsExactly<ArgumentException>(() => other.Add(other));
        Assert.ThrowsExactly<ArgumentException>(() => other.Add(new Window("Test")));
        Assert.ThrowsExactly<ArgumentNullException>(() => other.Add(null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => other.Insert(1, new Probe(1, 1)));
        Assert.AreEqual(0, other.Children.Length);
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 200, Height = 100, Content = content });

    private static RectF64 GetBounds(Visual visual) => visual.Bounds.Offset(new SizeF64(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y));
}
