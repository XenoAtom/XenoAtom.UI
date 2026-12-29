// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Where the lines of a <see cref="WrapStack"/> end, and what is in them.</summary>
[TestClass]
public sealed class WrapStackTests
{
    /// <summary>Four visuals of 40 x 10, 30 x 20, 50 x 10 and 20 x 15, with 5 between them and 3 between the lines.</summary>
    [TestMethod]
    [DataRow(200, "0,0 45,0 80,0 135,0", 155, 20, DisplayName = "Too large: one line")]
    [DataRow(155, "0,0 45,0 80,0 135,0", 155, 20, DisplayName = "Just large enough")]
    [DataRow(154, "0,0 45,0 80,0 0,23", 130, 38, DisplayName = "One pixel less")]
    [DataRow(100, "0,0 45,0 0,23 55,23", 75, 38, DisplayName = "Two lines")]
    [DataRow(50, "0,0 0,13 0,36 0,49", 50, 64, DisplayName = "One in each line")]
    [DataRow(45, "0,0 0,13 0,36 0,49", 45, 64, DisplayName = "Too small for the third one")]
    public void Lines(double room, string expected, double length, double thickness)
    {
        foreach (var isVertical in new[] { false, true })
        {
            var probes = new[] { Create(40, 10), Create(30, 20), Create(50, 10), Create(20, 15) };
            var stack = new WrapStack([.. probes]) { Spacing = 5, LineSpacing = 3, IsVertical = isVertical };
            using var app = isVertical ? Show(stack, 300, room) : Show(stack, room, 300);
            var places = string.Join(' ', probes.Select(probe => isVertical
                ? FormattableString.Invariant($"{probe.Position.Y},{probe.Position.X}")
                : FormattableString.Invariant($"{probe.Position.X},{probe.Position.Y}")));
            Assert.AreEqual(expected, places);
            Assert.AreEqual(isVertical ? new SizeF64(thickness, length) : new SizeF64(length, thickness), stack.Size);
            Assert.AreEqual(50, isVertical ? probes[2].Size.Height : probes[2].Size.Width);

            Probe Create(double along, double across) => isVertical ? new Probe(across, along) : new Probe(along, across);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NoChildren_HasOnlyItsPadding(bool isVertical)
    {
        var stack = new WrapStack { Padding = new InsetsF64(3), Spacing = 5, LineSpacing = 5, IsVertical = isVertical };
        using var app = Show(stack);
        Assert.AreEqual(new SizeF64(6, 6), stack.Size);
    }

    [TestMethod]
    public void ChildThatGrows_TakesTheRestOfItsLine()
    {
        var (first, second, third) = (new Probe(80, 10), new Probe(50, 10) { Grow = 1 }, new Probe(100, 10));
        var stack = new WrapStack(first, second, third) { Spacing = 5 };
        using var app = Show(stack);
        Assert.AreEqual(new SizeF64(200, 20), stack.Size);
        Assert.AreEqual(RectF64.FromSize(85, 0, 115, 10), GetBounds(second));
        Assert.AreEqual(RectF64.FromSize(0, 10, 100, 10), GetBounds(third));
        second.MaxWidth = 60;
        app.Turn();
        Assert.AreEqual(60, second.Size.Width);
        second.Grow = 0;
        app.Turn();
        Assert.AreEqual(new SizeF64(135, 20), stack.Size);
    }

    [TestMethod]
    public void Hidden_TakesNoRoomNoSpacingAndNoLine()
    {
        var (first, second, third) = (new Probe(150, 10), new Probe(150, 10), new Probe(50, 10));
        var stack = new WrapStack(first, second, third) { Spacing = 5, LineSpacing = 5 };
        using var app = Show(stack);
        Assert.AreEqual(new PointF64(0, 30), third.Position, "150, 5 and 50 are more than 200.");
        third.Wanted = new SizeF64(40, 10);
        app.Turn();
        Assert.AreEqual(new PointF64(155, 15), third.Position);
        second.IsVisible = false;
        app.Turn();
        Assert.AreEqual(new PointF64(155, 0), third.Position);
        Assert.AreEqual(default, second.Size);
        first.IsVisible = third.IsVisible = false;
        app.Turn();
        Assert.AreEqual(default, stack.Size);
        second.IsVisible = true;
        app.Turn();
        Assert.AreEqual(new SizeF64(150, 10), stack.Size);
        Assert.AreEqual(default, second.Position);
    }

    [TestMethod]
    public void LongText_GetsALineOfItsOwnWithMoreLines()
    {
        var (first, text, last) = (new Probe(20, 10), new TextBlock("A text that is too long for one line of this window"), new Probe(20, 10));
        var stack = new WrapStack(first, text, last) { LineSpacing = 2 };
        using var app = Show(new VStack(stack));
        Assert.AreEqual(new PointF64(0, 12), text.Position);
        Assert.AreEqual(stack.Size.Width, text.Size.Width);
        Assert.IsTrue(stack.Size.Width is > 150 and <= 200, "The longest line of the text decides.");
        Assert.IsTrue(text.Size.Height >= 36, $"{text.Size}");
        Assert.AreEqual(14 + text.Size.Height, last.Position.Y);
        Assert.AreEqual(24 + text.Size.Height, stack.Size.Height);
        app.Resize(new SizeF64(1000, 100));
        Assert.AreEqual(0, last.Position.Y);
        Assert.AreEqual(18, stack.Size.Height);
    }

    [TestMethod]
    public void Alignment_SaysWhereInTheLine()
    {
        var (high, top, bottom, fill) = (
            new Probe(10, 40),
            new Probe(10, 10),
            new Probe(10, 10) { VerticalAlignment = VerticalAlignment.Bottom },
            new Probe(10, 10) { VerticalAlignment = VerticalAlignment.Stretch });
        using var app = Show(new WrapStack(high, top, bottom, fill) { Padding = new InsetsF64(2) });
        Assert.AreEqual(RectF64.FromSize(12, 2, 10, 10), GetBounds(top));
        Assert.AreEqual(RectF64.FromSize(22, 32, 10, 10), GetBounds(bottom));
        Assert.AreEqual(RectF64.FromSize(32, 2, 10, 40), GetBounds(fill));
    }

    [TestMethod]
    public void InARowThatIsTooNarrow_ItWrapsAndTheButtonStays()
    {
        var probes = Enumerable.Range(0, 6).Select(static _ => new Probe(40, 10)).ToArray();
        var (stack, button) = (new WrapStack([.. probes]), new Probe(70, 10) { Shrink = 0 });
        using var app = Show(new HStack(stack, button));
        Assert.AreEqual(130, stack.Size.Width);
        Assert.AreEqual(20, stack.Size.Height);
        Assert.AreEqual(70, button.Size.Width);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void Neighbors_HaveNoGap(double scale)
    {
        var probes = Enumerable.Range(0, 9).Select(static i => new Probe(20.3 + i, 5.1) { Grow = 1 }).ToArray();
        var stack = new WrapStack([.. probes]);
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = stack }, scale);
        for (var width = 100; width < 140; width++)
        {
            app.Resize(new SizeF64(width, 100));
            for (var i = 1; i < probes.Length; i++)
            {
                var (before, bounds) = (GetBounds(probes[i - 1]), GetBounds(probes[i]));
                if (bounds.Left == 0)
                {
                    Assert.AreEqual(stack.Size.Width, before.Right, 1e-6);
                    Assert.AreEqual(before.Bottom, bounds.Top, 1e-6);
                }
                else
                {
                    Assert.AreEqual(before.Right, bounds.Left, 1e-6);
                    Assert.AreEqual(before.Top, bounds.Top, 1e-6);
                }
            }
        }
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void NewSize_AllocatesNothing()
    {
        var probe = new Probe(10, 10) { Grow = 1 };
        using var app = Show(new WrapStack(probe, new Button("Go"), new TextBlock("A text that is too long for this narrow place")) { Spacing = 3 });
        var height = 10;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            probe.Wanted = new SizeF64(10, ++height);
            app.Turn();
        }));
    }

    private static TestApplication Show(Visual content, double width = 200, double height = 100)
        => new(() => new Window("Test") { Width = width, Height = height, Content = content });

    private static RectF64 GetBounds(Visual visual)
        => RectF64.FromSize(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y, visual.Size.Width, visual.Size.Height);
}
