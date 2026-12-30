// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The texts of a row on one line, visuals that care for the height of a row, and visuals that overlap.</summary>
[TestClass]
public sealed class GridRowTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    public void TextsOfARow_StandOnOneLine(double scale)
    {
        TextBlock[] texts = [new("Host name"), new("on a button"), new("Large") { Kind = TextKind.Title }, new("in an if")];
        var (probe, below) = (new Probe(10, 10), new TextBlock("below"));
        var grid = new Grid { RowSpacing = 5 }
            .Cell(0, 0, texts[0]).Cell(0, 1, new Button(texts[1])).Cell(0, 2, texts[2]).Cell(0, 3, new If(true, () => texts[3])).Cell(0, 4, probe)
            .Cell(1, 0, below);
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 200, Content = grid }, scale);
        var lines = texts.Select(text => GetLine(text, scale)).ToArray();
        Assert.IsTrue(lines.All(line => line == lines[0]), string.Join(' ', lines));
        Assert.AreEqual(0, GetTop(probe), "What has no text stays at the top.");
        var bottom = texts.Append<Visual>(texts[1].Parent!).Max(static visual => GetTop(visual) + visual.Size.Height);
        Assert.AreEqual(bottom + Visual.Round(5, scale), GetTop(below), 1e-6, "The row has room for all.");

        texts[0].VerticalAlignment = VerticalAlignment.Top;
        app.Turn();
        Assert.AreEqual(0, GetTop(texts[0]));
    }

    [TestMethod]
    public void Grid_StandsOnTheLineOfItsFirstRow()
    {
        var (inGrid, beside) = (new TextBlock("in the grid"), new TextBlock("beside"));
        var grid = new Grid().Cell(0, 0, inGrid).Cell(0, 1, new Button("Go")).Cell(1, 0, new Probe(10, 60));
        using var app = Show(new HStack(grid, beside));
        Assert.AreEqual(GetLine(inGrid, 1), GetLine(beside, 1));
    }

    [TestMethod]
    public void TextOverSeveralRows_StandsOnTheLineOfTheFirst()
    {
        var (first, tall) = (new TextBlock("one"), new TextBlock("a\nb\nc\nd"));
        var button = new Button("Go");
        var grid = new Grid().Cell(0, 0, button).Cell(1, 0, first).Cell(0, 1, 2, 1, tall);
        using var app = Show(grid);
        Assert.AreEqual(GetLine((TextBlock)button.Content!, 1), GetLine(tall, 1));
        Assert.IsTrue(grid.Size.Height >= GetTop(tall) + tall.Size.Height, "The rows are high enough for it.");
    }

    /// <summary>A stack with columns needs to know how high it can be, or it plans one column.</summary>
    [TestMethod]
    public void ColumnsInAGrid_UseTheHeightOfTheirRow()
    {
        foreach (var row in (Track[])[Track.Fixed(40), Track.Auto.Max(40)])
        {
            var probes = Enumerable.Range(0, 8).Select(static _ => new Probe(10, 10)).ToArray();
            var wrap = new WrapStack([.. probes]) { IsVertical = true };
            var beside = new Probe(5, 5);
            using var app = Show(new Grid().Columns(Track.Auto, Track.Auto).Rows(row).Cell(0, 0, wrap).Cell(0, 1, beside));
            Assert.AreEqual(new SizeF64(20, 40), wrap.Size);
            Assert.AreEqual(new PointF64(10, 30), probes[7].Position);
            Assert.AreEqual(20, beside.Position.X);
        }
    }

    [TestMethod]
    public void ColumnsInAGrid_UseTheHeightThatOtherRowsLeave()
    {
        var probes = Enumerable.Range(0, 12).Select(static _ => new Probe(10, 10)).ToArray();
        var wrap = new WrapStack([.. probes]) { IsVertical = true };
        var (other, beside) = (new Probe(10, 60), new Probe(5, 5));
        var grid = new Grid().Columns(Track.Auto, Track.Auto).Cell(0, 0, other).Cell(1, 0, wrap).Cell(1, 1, beside);
        using var app = Show(grid);
        Assert.AreEqual(new SizeF64(30, 40), wrap.Size, "The window is 100 high, and the first row takes 60.");
        Assert.AreEqual(30, beside.Position.X);
        app.Resize(new SizeF64(300, 200));
        Assert.AreEqual(new SizeF64(10, 120), wrap.Size);
        app.Resize(new SizeF64(300, 90));
        Assert.AreEqual(new SizeF64(40, 30), wrap.Size);
    }

    /// <summary>Pictures of persons lie over each other. They must not grow to fill what the spacing takes.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void VisualsThatOverlap_KeepTheirSize(bool isVertical)
    {
        var probes = Enumerable.Range(0, 3).Select(static _ => new Probe(20, 20) { Grow = 1 }).ToArray();
        foreach (var spacing in (double[])[-5, -20, -50])
        {
            Panel stack = isVertical ? new VStack { Spacing = spacing, VerticalAlignment = VerticalAlignment.Top } : new HStack { Spacing = spacing, HorizontalAlignment = HorizontalAlignment.Start };
            foreach (var probe in probes)
            {
                (probe.Parent as Panel)?.Remove(probe);
                stack.Add(probe);
            }

            using var app = Show(new ZStack(stack));
            Assert.AreEqual(Math.Max(0, 60 + (2 * spacing)), isVertical ? stack.Size.Height : stack.Size.Width);
            Assert.IsTrue(probes.All(static probe => probe.Size == new SizeF64(20, 20)), string.Join(' ', probes.Select(static probe => probe.Size)));
            Assert.AreEqual(20 + spacing, isVertical ? probes[1].Position.Y : probes[1].Position.X);
            foreach (var probe in probes)
            {
                stack.Remove(probe);
            }
        }
    }

    private static double GetLine(TextBlock text, double scale) => Math.Round((GetTop(text) + text.Shown!.Lines[0].Baseline) * scale);

    private static double GetTop(Visual visual) => visual.GetPositionInWindow().Y;

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 100, Content = content });
}
