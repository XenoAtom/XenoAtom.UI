// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Layout from right to left, and texts of different sizes on one line.</summary>
[TestClass]
public sealed class DirectionTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void RightToLeft_IsTheMirrorOfLeftToRight(double scale)
    {
        for (var seed = 0; seed < 60; seed++)
        {
            var (left, right) = (Draw(seed, FlowDirection.LeftToRight), Draw(seed, FlowDirection.RightToLeft));
            Assert.HasCount(left.Length, right);
            for (var i = 0; i < left.Length; i++)
            {
                Assert.AreEqual(200 - left[i].Right, right[i].Left, 1e-6, $"{seed}, {i}");
                Assert.AreEqual(left[i].Width, right[i].Width, 1e-6);
                Assert.AreEqual(left[i].Top, right[i].Top, 1e-6);
            }
        }

        RectF64[] Draw(int seed, FlowDirection direction)
        {
            var random = new Random(seed);
            var probes = new List<Visual>();
            var content = Create(3);
            using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, FlowDirection = direction, Content = content }, scale);
            return [.. probes.Select(GetBounds)];

            Visual Create(int depth)
            {
                Visual visual = depth == 0
                    ? new Probe(random.Next(40), 10)
                    : random.Next(2) == 0
                        ? new VStack(Create(depth - 1), Create(depth - 1)) { Padding = new InsetsF64(random.Next(9), 0, random.Next(9), 0) }
                        : new HStack(Create(depth - 1), Create(depth - 1)) { Spacing = random.Next(5) };
                visual.HorizontalAlignment = (HorizontalAlignment)random.Next(5);
                visual.Margin = new InsetsF64(random.Next(6), 1, random.Next(6), 0);
                visual.Grow = random.Next(3);
                probes.Add(visual);
                return visual;
            }
        }
    }

    [TestMethod]
    public void Direction_IsInheritedAndCanChange()
    {
        var (first, inner) = (new Probe(10, 10), new Probe(10, 10));
        var island = new HStack(inner) { FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Stretch };
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = new VStack(first, island) { HorizontalAlignment = HorizontalAlignment.Stretch } });
        app.Window.FlowDirection = FlowDirection.RightToLeft;
        app.Turn();
        Assert.AreEqual((190, 0), (GetBounds(first).Left, GetBounds(inner).Left));
        Assert.AreEqual((true, false), (first.IsRightToLeft, inner.IsRightToLeft));
        island.FlowDirection = FlowDirection.Inherited;
        app.Turn();
        Assert.AreEqual(190, GetBounds(inner).Left);
        app.Resize(new SizeF64(150, 100));
        Assert.AreEqual((140, 140), (GetBounds(first).Left, GetBounds(inner).Left));
    }

    [TestMethod]
    public void Text_StartsAtTheRight()
    {
        var text = new TextBlock("abc") { HorizontalAlignment = HorizontalAlignment.Stretch };
        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 30, FlowDirection = FlowDirection.RightToLeft, Content = text });
        var picture = app.Capture();
        var pixel = picture.Pixels.Length / (200 * 30);
        var columns = Enumerable.Range(0, 200).Where(x => Enumerable.Range(0, 30).Any(y => !picture.GetRow(y).Slice(x * pixel, pixel).SequenceEqual(picture.GetRow(29)[..pixel]))).ToArray();
        Assert.IsTrue(columns[0] > 160, $"{columns[0]}");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    [DataRow(2)]
    public void TextsInARow_StandOnOneLine(double scale)
    {
        TextBlock[] texts = [new("small") { Kind = TextKind.Label }, new("Large") { Kind = TextKind.Title }, new("in a button"), new("in an if"), new("raised") { Margin = new InsetsF64(0, 0, 0, 20) }];
        var (probe, top) = (new Probe(10, 10), new TextBlock("top") { VerticalAlignment = VerticalAlignment.Top });
        var row = new HStack(texts[0], texts[1], new Button(texts[2]), new If(static () => true, () => texts[3]), texts[4], probe, top) { MinHeight = 90 };
        using var app = new TestApplication(() => new Window("Test") { Width = 900, Height = 100, Content = row }, scale);
        var lines = texts.Select(text => Math.Round((GetBounds(text).Top + text.Bind.Layout.Peek()!.Lines[0].Baseline) * scale)).ToArray();
        Assert.IsTrue(lines.All(line => line == lines[0]), string.Join(' ', lines));
        Assert.AreEqual(45, GetBounds(probe).Center.Y, 1);
        Assert.AreEqual(0, GetBounds(top).Top);
    }

    private static RectF64 GetBounds(Visual visual) => visual.Bounds.Offset(new SizeF64(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y));
}
