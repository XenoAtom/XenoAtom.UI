// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Visuals at the edges, and the rest in the middle.</summary>
[TestClass]
public sealed class DockLayoutTests
{
    /// <summary>A bar of 20, a rail of 30, a second rail of 10 at the right, a status of 15, and a center that asks for 50 x 40.</summary>
    [TestMethod]
    [DataRow(200, 100, "0 0 200 20", "0 20 30 80", "190 20 10 80", "30 85 160 15", "30 20 160 65", DisplayName = "Too large")]
    [DataRow(60, 60, "0 0 60 20", "0 20 30 40", "50 20 10 40", "30 45 20 15", "30 20 20 25", DisplayName = "The center gets smaller first")]
    [DataRow(35, 30, "0 0 35 20", "0 20 30 10", "30 20 5 10", "30 20 0 10", "30 20 0 0", DisplayName = "The last ones get what is left")]
    [DataRow(10, 10, "0 0 10 10", "0 10 10 0", "10 10 0 0", "10 10 0 0", "10 10 0 0", DisplayName = "Room for the first one only")]
    public void Places(double width, double height, string bar, string rail, string right, string status, string center)
    {
        var probes = new[] { new Probe(40, 20), new Probe(30, 40), new Probe(10, 10), new Probe(10, 15), new Probe(50, 40) };

        // The order of the center does not count.
        var dock = new DockLayout().Center(probes[4]).Top(probes[0]).Left(probes[1]).Right(probes[2]).Bottom(probes[3]);
        using var app = Show(dock, width, height);
        foreach (var (probe, expected) in probes.Zip([bar, rail, right, status, center]))
        {
            Assert.AreEqual(expected, FormattableString.Invariant($"{probe.Position.X} {probe.Position.Y} {probe.Size.Width} {probe.Size.Height}"));
        }
    }

    /// <summary>It is the frame of a window. One that was only as large as its content left half of a window empty.</summary>
    [TestMethod]
    public void ByItself_FillsItsRoom()
    {
        var (inner, center) = (new DockLayout(), new Probe(10, 10));
        var dock = new DockLayout().Top(new Probe(10, 20)).Center(new Plate(inner.Center(center)) { Padding = default, HorizontalAlignment = HorizontalAlignment.Stretch });
        using var app = Show(dock);
        Assert.AreEqual(new SizeF64(200, 100), dock.Size);
        Assert.AreEqual(new SizeF64(200, 80), inner.Size);
        Assert.AreEqual(new SizeF64(200, 80), center.Size);
    }

    [TestMethod]
    public void NaturalSize_HoldsAll()
    {
        var (bar, rail, center) = (new Probe(40, 20), new Probe(30, 90), new Probe(50, 40));
        var dock = AsLargeAsNeeded(new DockLayout { Padding = new InsetsF64(1) }.Top(bar).Left(rail).Center(center));
        using var app = Show(dock, 300, 300);
        Assert.AreEqual(new SizeF64(82, 112), dock.Size);
        Assert.AreEqual(new SizeF64(80, 20), bar.Size);
        Assert.AreEqual(new SizeF64(50, 90), center.Size);
        bar.Wanted = new SizeF64(130, 20);
        app.Turn();
        Assert.AreEqual(new SizeF64(132, 112), dock.Size);
        Assert.AreEqual(new SizeF64(100, 90), center.Size);
    }

    [TestMethod]
    public void NoChildren_HasOnlyItsPadding()
    {
        var dock = AsLargeAsNeeded(new DockLayout { Padding = new InsetsF64(3) });
        using var app = Show(dock);
        Assert.AreEqual(new SizeF64(6, 6), dock.Size);
    }

    [TestMethod]
    public void CenterThatGrows_FillsTheWindow()
    {
        var (rail, center) = (new Probe(30, 10) { Grow = 1 }, new Probe(10, 10));
        var dock = AsLargeAsNeeded(new DockLayout().Left(rail).Center(center));
        using var app = Show(dock);
        Assert.AreEqual(new SizeF64(40, 10), dock.Size, "At an edge nobody grows.");
        center.Grow = 1;
        app.Turn();
        Assert.AreEqual(new SizeF64(200, 100), dock.Size);
        Assert.AreEqual(RectF64.FromSize(30, 0, 170, 100), GetBounds(center));
        Assert.AreEqual(new SizeF64(30, 100), rail.Size);
        center.MaxWidth = 50;
        app.Turn();
        Assert.AreEqual(new SizeF64(50, 100), center.Size);
    }

    [TestMethod]
    public void Hidden_TakesNoRoom()
    {
        var (bar, rail, center) = (new Probe(10, 20), new Probe(30, 10), new Probe(10, 10));
        using var app = Show(new DockLayout().Top(bar).Left(rail).Center(center));
        rail.IsVisible = false;
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(0, 20, 200, 80), GetBounds(center));
        Assert.AreEqual(default, rail.Size);
        center.IsVisible = false;
        rail.IsVisible = true;
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(0, 20, 30, 80), GetBounds(rail));
    }

    [TestMethod]
    public void SeveralAtOneEdge_AreInTheirOrder()
    {
        var (first, second, center) = (new Probe(10, 20), new Probe(10, 5), new Probe(10, 10));
        var dock = new DockLayout().Bottom(first).Bottom(second).Center(center);
        using var app = Show(dock);
        Assert.AreEqual(RectF64.FromSize(0, 80, 200, 20), GetBounds(first));
        Assert.AreEqual(RectF64.FromSize(0, 75, 200, 5), GetBounds(second));
        dock.Right(first);
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(190, 0, 10, 100), GetBounds(first), "It moves to another edge.");
        Assert.AreEqual(RectF64.FromSize(0, 95, 190, 5), GetBounds(second));
        dock.Remove(first);
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(0, 95, 200, 5), GetBounds(second));
        Assert.ThrowsExactly<ArgumentNullException>(() => dock.Left(null!));
    }

    [TestMethod]
    public void Alignment_WinsOverFilling()
    {
        var (bar, center) = (new Probe(10, 20) { HorizontalAlignment = HorizontalAlignment.End }, new Probe(10, 10) { VerticalAlignment = VerticalAlignment.Center });
        using var app = Show(new DockLayout().Top(bar).Center(center));
        Assert.AreEqual(RectF64.FromSize(190, 0, 10, 20), GetBounds(bar));
        Assert.AreEqual(RectF64.FromSize(0, 55, 200, 10), GetBounds(center));
    }

    [TestMethod]
    public void TextAtTheTop_GetsMoreLinesAndPushesTheRest()
    {
        var (text, center) = (new TextBlock("A text that is too long for one line of this window"), new Probe(10, 10));
        using var app = Show(new DockLayout().Top(text).Center(center));
        Assert.IsTrue(text.Size.Height >= 36, $"{text.Size}");
        Assert.AreEqual(text.Size.Height, center.Position.Y);
        app.Resize(new SizeF64(1000, 100));
        Assert.AreEqual(18, center.Position.Y);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void Neighbors_HaveNoGap(double scale)
    {
        var (top, left, right, bottom, center) = (new Probe(1, 7.3), new Probe(9.7, 1), new Probe(3.1, 1), new Probe(1, 5.9), new Probe(1, 1));
        var dock = new DockLayout { Padding = new InsetsF64(1.3) }.Top(top).Left(left).Right(right).Bottom(bottom).Center(center);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = dock }, scale);
        for (var size = 100; size < 120; size++)
        {
            app.Resize(new SizeF64(size, size));
            Assert.AreEqual(GetBounds(top).Bottom, GetBounds(center).Top, 1e-6);
            Assert.AreEqual(GetBounds(left).Right, GetBounds(center).Left, 1e-6);
            Assert.AreEqual(GetBounds(center).Right, GetBounds(right).Left, 1e-6);
            Assert.AreEqual(GetBounds(center).Bottom, GetBounds(bottom).Top, 1e-6);
            Assert.AreEqual(GetBounds(top).Right, GetBounds(right).Right, 1e-6);
            Assert.AreEqual(GetBounds(left).Bottom, GetBounds(bottom).Bottom, 1e-6);
        }
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void NewSize_AllocatesNothing()
    {
        var bar = new Probe(10, 10);
        using var app = Show(new DockLayout().Top(bar).Left(new Button("Go")).Center(new TextBlock("A text that is too long for this narrow place")));
        var height = 10;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            bar.Wanted = new SizeF64(10, ++height);
            app.Turn();
        }));
    }

    private static DockLayout AsLargeAsNeeded(DockLayout dock)
    {
        (dock.HorizontalAlignment, dock.VerticalAlignment) = (HorizontalAlignment.Auto, VerticalAlignment.Auto);
        return dock;
    }

    private static TestApplication Show(Visual content, double width = 200, double height = 100)
        => new(() => new Window("Test") { Width = width, Height = height, Content = content });

    private static RectF64 GetBounds(Visual visual)
        => RectF64.FromSize(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y, visual.Size.Width, visual.Size.Height);
}
