// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Cases at the edge: rows that are too low, grids in grids, visuals on top of each other, and lines outside of a visual.</summary>
[TestClass]
public sealed class LayoutEdgeTests
{
    private static TestApplication Show(Visual content, double height = 100, double scale = 1) =>
        new(() => new Window("Test") { Content = content, Width = 300, Height = height }, scale);

    private static WrapStack Wrap(int count, double height) =>
        new WrapStack([.. Enumerable.Range(0, count).Select(_ => new Probe(10, height))]) { IsVertical = true };

    [TestMethod]
    public void GridsInGrids_AskForFewSizes()
    {
        Visual current = new Probe(10, 300) { Shrink = 1 };
        foreach (var height in new[] { 10, 20, 40, 80, 160 })
        {
            current = new Grid().Cell(0, 0, current).Cell(1, 0, new Probe(10, height) { Shrink = 1 });
        }

        using var app = Show(current, 260);
        Assert.AreEqual(260, current.Size.Height);
    }

    private static Grid Pair() => new Grid()
        .Cell(0, 0, Wrap(12, 10))
        .Cell(1, 0, Wrap(12, 11))
        .Cell(0, 1, new Probe(5, 5));

    [TestMethod]
    public void LowerWindow_IsLikeANewOne()
    {
        static (SizeF64 Grid, SizeF64 Top, SizeF64 Bottom) Sizes(Grid grid)
            => (grid.Size, grid.Children[0].Size, grid.Children[1].Size);

        var resized = Pair();
        using (var app = Show(resized, 145))
        {
            app.Resize(new SizeF64(300, 126));
            app.Turn();
        }

        var fresh = Pair();
        using var other = Show(fresh, 126);
        Assert.AreEqual(Sizes(fresh), Sizes(resized));
    }

    [TestMethod]
    public void LastColumn_EndsWhereTheGridEnds()
    {
        var grid = Pair();
        using var app = Show(grid, 145);
        var right = grid.Children[2];
        Assert.AreEqual(right.Position.X + right.Size.Width, grid.Size.Width);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Column_IsMeasuredWithTheHeightOfFixedRows(bool overlap)
    {
        var wrap = Wrap(8, 10);
        var right = new Probe(10, 10);
        var grid = new Grid().Cell(0, 0, wrap).Cell(0, 1, right);
        if (overlap)
        {
            grid.Rows(Track.Fixed(80), Track.Fixed(10));
            grid.RowSpacing = -20;
        }
        else
        {
            grid.Rows(Track.Fixed(80));
        }

        using var app = Show(grid, overlap ? 100 : 40);
        Assert.AreEqual(new SizeF64(10, 80), wrap.Size);
        Assert.AreEqual(wrap.Size.Width, right.Position.X, $"Grid {grid.Size}");
    }

    private static double Line(TextBlock text, double scale)
        => Math.Round((text.GetPositionInWindow().Y + text.Shown!.Lines[0].Baseline) * scale);

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.75)]
    public void ButtonAndLabel_StandOnOneLineAtEachScale(double scale)
    {
        var label = new TextBlock("Text");
        var inner = new TextBlock("Button");
        var button = new Button(inner).Use(new ButtonStyle { Height = 30 });
        var grid = new Grid().Cell(0, 0, label).Cell(0, 1, button);
        using var app = Show(grid, 100, scale);
        Assert.AreEqual(Line(label, scale), Line(inner, scale), $"Button {button.Size}, inner {inner.Position}");
    }

    [TestMethod]
    public void FirstRow_CanHaveItsLineAtTheTop()
    {
        var text = new TextBlock("test");
        var beside = new TextBlock("beside");
        var grid = new Grid().Cell(0, 0, text);
        using var app = Show(new HStack(grid, beside));
        var baseline = text.GetLastHints().Baseline!.Value;
        text.Margin = new InsetsF64(0, -baseline, 0, 0);
        app.Turn();
        Assert.AreEqual(0d, text.GetLastHints().Baseline);
        Assert.AreEqual(Line(beside, 1), Line(text, 1), $"Grid baseline {grid.GetLastHints().Baseline}");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TextAboveItsPlace_StaysThere(bool isGrid)
    {
        static TextBlock Create() => new("Hello") { Margin = new InsetsF64(0, -30, 0, 0) };
        var text = Create();
        Panel panel = isGrid ? new Grid().Cell(0, 0, text) : new HStack(text);
        var alone = Create();
        var stack = new VStack(alone);
        using var app = Show(new ZStack(panel, stack) { HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = VerticalAlignment.Top });
        Assert.AreEqual(alone.GetPositionInWindow().Y, text.GetPositionInWindow().Y);
        Assert.AreEqual(stack.GetLastHints().Natural.Height, panel.GetLastHints().Natural.Height);
    }

    [TestMethod]
    [DataRow(300, 2)]
    [DataRow(20, 3)]
    public void VisualsThatOverlap_FillTheRoom(double room, int count)
    {
        var probes = Enumerable.Range(0, count).Select(static _ => new Probe(20, 20) { Grow = 1 }).ToArray();
        using (Show(new ZStack(new HStack(probes) { Spacing = -50, Width = room })))
        {
            Assert.AreEqual(room, probes[^1].Position.X + probes[^1].Size.Width);
        }

        var cells = Enumerable.Range(0, count).Select(static _ => new Probe(20, 20) { HorizontalAlignment = HorizontalAlignment.Stretch }).ToArray();
        var grid = new Grid { ColumnSpacing = -50, Width = room }.Columns([.. cells.Select(static _ => Track.Share(1))]);
        for (var i = 0; i < count; i++)
        {
            grid.Cell(0, i, cells[i]);
        }

        using var app = Show(new ZStack(grid));
        Assert.AreEqual(room, cells[^1].Position.X + cells[^1].Size.Width);
    }

    [TestMethod]
    public void SizeHints_DoNotKnowTheSignOfZero()
        => Assert.AreEqual(new SizeHints { Baseline = 0d, Max = new SizeF64(0d, 0d) }, new SizeHints { Baseline = -0d, Max = new SizeF64(-0d, -0d) });

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void RandomGrids_AreAsInANewWindow(int seed)
    {
        for (var i = 0; i < 150; i++)
        {
            var (type, random) = ((seed * 1000) + i, new Random((seed * 7919) + i));
            var heights = Enumerable.Range(0, 6).Select(_ => random.Next(5, 200)).ToArray();
            var results = new string[heights.Length];
            var grid = CreateGrid(new Random(type), depth: 0);
            using (var app = Show(grid, 200))
            {
                for (var step = 0; step < heights.Length; step++)
                {
                    app.Resize(new SizeF64(300, heights[step]));
                    app.Turn();
                    results[step] = Describe(grid);
                    var right = grid.Children.ToArray().Max(static child => child.Position.X + child.Size.Width);
                    Assert.AreEqual(right, grid.Size.Width, .01, $"The columns of grid {type} in the height {heights[step]}:\n{results[step]}");
                }
            }

            for (var step = 0; step < heights.Length; step++)
            {
                var other = CreateGrid(new Random(type), depth: 0);
                using var app = Show(other, heights[step]);
                Assert.AreEqual(Describe(other), results[step], $"Grid {type} in the height {heights[step]}, step {step}");
            }
        }
    }

    private static Grid CreateGrid(Random random, int depth)
    {
        var grid = new Grid { RowSpacing = random.Next(-4, 6), HorizontalAlignment = HorizontalAlignment.Start, VerticalAlignment = random.Next(2) == 0 ? VerticalAlignment.Top : VerticalAlignment.Stretch };
        var rows = random.Next(1, 4);
        grid.Rows([.. Enumerable.Range(0, rows).Select(_ => random.Next(6) switch
        {
            0 => Track.Fixed(random.Next(10, 60)),
            1 => Track.Share(1),
            2 => Track.Auto.Max(random.Next(20, 80)),
            _ => Track.Auto,
        })]);
        for (var row = 0; row < rows; row++)
        {
            Visual visual = random.Next(depth < 2 ? 6 : 5) switch
            {
                0 => new Probe(random.Next(5, 40), random.Next(5, 60)) { Shrink = 1 },
                1 => new TextBlock("A few words"),
                2 => new HStack(new Button("Edit"), Wrap(random.Next(2, 9), 11)),
                3 or 4 => Wrap(random.Next(1, 14), random.Next(5, 25)),
                _ => CreateGrid(random, depth + 1),
            };
            grid.Cell(row, 0, visual);
        }

        // It fills the last column, so its edge is the one of the grid.
        return grid.Cell(0, 1, rows, 1, new Probe(7, 5) { VerticalAlignment = VerticalAlignment.Top });
    }

    private static string Describe(Visual visual)
        => string.Create(CultureInfo.InvariantCulture, $"{visual.GetType().Name} {visual.Position} {visual.Size}\n") + string.Concat(visual.Children.ToArray().Select(Describe));
}
