// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Tracks of a grid, cells over several of them, and what changes them.</summary>
[TestClass]
public sealed partial class GridTests
{
    private const double Infinite = double.PositiveInfinity;

    /// <summary>
    /// Three columns with a <see cref="Box"/> of 40, 60 and 20 in them, spacing 5. A box shrinks to half its size. The grid fills the window.
    /// </summary>
    [TestMethod]
    [DataRow("auto auto auto", 200, "40 60 20", DisplayName = "Too large: nobody grows")]
    [DataRow("auto auto auto", 100, "30 45 15", DisplayName = "Too small: all shrink")]
    [DataRow("auto auto auto", 40, "20 30 10", DisplayName = "Much too small: the minimum")]
    [DataRow("auto share1 auto", 200, "40 130 20", DisplayName = "One share takes the rest")]
    [DataRow("share1 share1 share2", 210, "50 50 100", DisplayName = "Shares and not the content decide")]
    [DataRow("share1 share1 share2", 90, "20 30 30", DisplayName = "A share keeps its minimum")]
    [DataRow("share1 share1 share2", 30, "20 30 10", DisplayName = "All shares at their minimum")]
    [DataRow("auto share1 auto", 90, "33 30 17", DisplayName = "The share gives up first, then the others")]
    [DataRow("fixed50 share1 fixed10", 200, "50 130 10", DisplayName = "Fixed tracks")]
    [DataRow("fixed50 fixed50 fixed50", 100, "50 50 50", DisplayName = "Fixed tracks do not shrink")]
    [DataRow("share1max30 share1 share1min90", 200, "30 70 90", DisplayName = "Limits of shares")]
    [DataRow("share1max30 share1max30 auto", 200, "30 30 20", DisplayName = "Nobody takes what the limits leave")]
    [DataRow("automax25 auto automin50", 200, "25 60 50", DisplayName = "Limits of the content")]
    public void Columns_GetTheirWidths(string columns, double width, string expected)
    {
        var boxes = new[] { new Box(40, 10), new Box(60, 10), new Box(20, 10) };
        var grid = new Grid { ColumnSpacing = 5 }.Columns(ParseTracks(columns)).Cell(0, 0, boxes[0]).Cell(0, 1, boxes[1]).Cell(0, 2, boxes[2]);
        AssertLengths(grid, width, expected, static visual => (visual.Position.X, visual.Size.Width), boxes);
    }

    /// <summary>The same for rows.</summary>
    [TestMethod]
    [DataRow("auto auto auto", 200, "40 60 20")]
    [DataRow("auto auto auto", 100, "30 45 15")]
    [DataRow("", 100, "30 45 15", DisplayName = "Rows that nobody has declared")]
    [DataRow("auto share1", 200, "40 130 20")]
    [DataRow("share1 share1 share2", 210, "50 50 100")]
    [DataRow("fixed50 share1 fixed10", 200, "50 130 10")]
    public void Rows_GetTheirHeights(string rows, double height, string expected)
    {
        var boxes = new[] { new Box(10, 40), new Box(10, 60), new Box(10, 20) };
        var grid = new Grid { RowSpacing = 5 }.Rows(ParseTracks(rows)).Cell(0, 0, boxes[0]).Cell(1, 0, boxes[1]).Cell(2, 0, boxes[2]);
        AssertLengths(grid, height, expected, static visual => (visual.Position.Y, visual.Size.Height), boxes);
    }

    [TestMethod]
    public void NoChildren_HasPaddingAndDeclaredTracks()
    {
        var grid = new Grid { Padding = new InsetsF64(3), ColumnSpacing = 5, RowSpacing = 5 };
        using var app = Show(grid);
        Assert.AreEqual(new SizeF64(6, 6), grid.Size);
        grid.Columns(Track.Fixed(20), Track.Auto, Track.Fixed(10)).Rows(Track.Auto.Min(7));
        app.Turn();
        Assert.AreEqual(new SizeF64(41, 13), grid.Size);
    }

    [TestMethod]
    public void WithoutALimit_SharesShowEverything()
    {
        var (first, second) = (new Probe(50, 10), new Probe(10, 10));
        var grid = new Grid().Columns(Track.Share(1), Track.Share(1)).Cell(0, 0, first).Cell(0, 1, second);
        var asker = new Asks(grid, LayoutConstraints.Unbounded);
        using var app = Show(asker);
        Assert.AreEqual(new SizeF64(100, 10), asker.Answer.Natural, "With less, the first one would not get what it needs.");
        Assert.AreEqual(1, asker.Answer.GrowX);
        Assert.AreEqual(0, asker.Answer.GrowY);
        Assert.AreEqual(new SizeF64(50, 10), first.Size);
    }

    /// <summary>The answer for much room must be right for exactly the natural size, because it is used for it.</summary>
    [TestMethod]
    public void NaturalSize_IsEnoughForTheTexts()
    {
        var texts = new[] { new TextBlock("A text of several words"), new TextBlock("two words"), new TextBlock("A text over both columns, longer than them") };
        var grid = new Grid().Columns(Track.Share(1), Track.Share(2)).Cell(0, 0, texts[0]).Cell(0, 1, texts[1]).Cell(1, 0, 1, 2, texts[2]);
        using var app = Show(new HStack(grid), 2000);
        foreach (var text in texts)
        {
            Assert.AreEqual(18, text.Size.Height, text.Text);
        }

        Assert.AreEqual(36, grid.Size.Height);
    }

    [TestMethod]
    public void ChildThatGrows_TakesTheRestOfItsAutoTracks()
    {
        var (first, second) = (new Probe(20, 10), new Probe(30, 10) { Grow = 1, MaxWidth = 100 });
        var grid = new Grid().Columns(Track.Auto, Track.Auto).Cell(0, 0, first).Cell(0, 1, second);
        using var app = Show(grid);
        Assert.AreEqual(RectF64.FromSize(20, 0, 30, 10), GetBounds(second), "The column has the room, and the alignment says who fills it.");
        second.HorizontalAlignment = HorizontalAlignment.Stretch;
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(20, 0, 100, 10), GetBounds(second));
        Assert.AreEqual(new SizeF64(120, 100), grid.Size, "The grid grows with it, until all its columns are at their maximum.");
        grid.Columns(Track.Share(1), Track.Auto);
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(170, 0, 30, 10), GetBounds(second), "A share comes first.");
    }

    [TestMethod]
    public void Hidden_TakesNoPartInItsTracks()
    {
        var (small, large, below, last) = (new Probe(10, 10), new Probe(50, 40), new Probe(70, 30), new Probe(10, 10));
        var grid = new Grid { RowSpacing = 5, ColumnSpacing = 5 }.Cell(0, 0, small).Cell(0, 0, large).Cell(1, 0, below).Cell(2, 1, last);
        using var app = Show(grid);
        Assert.AreEqual(RectF64.FromSize(75, 80, 10, 10), GetBounds(last));
        large.IsVisible = below.IsVisible = false;
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(15, 15, 10, 10), GetBounds(last), "The row that is empty now has no spacing.");
        Assert.AreEqual(new SizeF64(25, 25), grid.Size);
        Assert.AreEqual(default, below.Size);
        below.IsVisible = true;
        app.Turn();
        Assert.AreEqual(RectF64.FromSize(75, 50, 10, 10), GetBounds(last));
    }

    [TestMethod]
    public void Text_MakesItsRowHigher()
    {
        var (text, beside, below) = (new TextBlock("A text that is too long for its narrow cell"), new Probe(120, 10), new Probe(10, 10));
        var grid = new Grid().Columns(Track.Auto, Track.Share(1)).Cell(0, 0, beside).Cell(0, 1, text).Cell(1, 0, below);
        using var app = Show(grid);
        Assert.IsTrue(text.Size.Height >= 36, $"{text.Size}");
        Assert.IsTrue(text.Size.Width <= 80, $"{text.Size}");
        Assert.AreEqual(text.Size.Height, below.Position.Y);
        app.Resize(new SizeF64(1000, 100));
        Assert.AreEqual(18, below.Position.Y);
        text.Text = "short";
        app.Resize(new SizeF64(200, 100));
        Assert.AreEqual(18, below.Position.Y);
    }

    [TestMethod]
    public void Spans_MakeTheirTracksLarger()
    {
        var (first, second, wide) = (new Probe(20, 10), new Probe(20, 10), new Probe(105, 10));
        var grid = new Grid { ColumnSpacing = 5 }.Cell(0, 0, 1, 2, wide).Cell(1, 0, first).Cell(1, 1, second);
        using var app = Show(grid);
        Assert.AreEqual(105, grid.Size.Width);
        Assert.AreEqual(55, second.Position.X, "Both columns get the same more.");
        grid.Columns(Track.Auto, Track.Share(1)).HorizontalAlignment = HorizontalAlignment.Start;
        app.Turn();
        Assert.AreEqual(105, grid.Size.Width);
        Assert.AreEqual(25, second.Position.X, "The share takes what is missing.");
        grid.Columns(Track.Fixed(30), Track.Fixed(30));
        app.Turn();
        Assert.AreEqual(65, wide.Size.Width, "Fixed tracks stay as they are.");
        grid.Columns().Cell(0, 0, 2, 1, wide).Cell(0, 1, first).Cell(1, 1, second);
        wide.Wanted = new SizeF64(10, 60);
        app.Turn();
        Assert.AreEqual(new PointF64(15, 30), second.Position);
        Assert.AreEqual(new SizeF64(10, 60), wide.Size);
    }

    [TestMethod]
    public void Alignment_SaysWhereInTheCell()
    {
        var (start, end, fill) = (
            new Probe(10, 10),
            new Probe(10, 10) { HorizontalAlignment = HorizontalAlignment.End, VerticalAlignment = VerticalAlignment.Bottom },
            new Probe(10, 10) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch });
        var grid = new Grid { Padding = new InsetsF64(2) }.Columns(Track.Fixed(50)).Rows(Track.Fixed(30)).Cell(0, 0, fill).Cell(0, 0, start).Cell(0, 0, end);
        using var app = Show(grid);
        Assert.AreEqual(RectF64.FromSize(2, 2, 10, 10), GetBounds(start));
        Assert.AreEqual(RectF64.FromSize(42, 22, 10, 10), GetBounds(end));
        Assert.AreEqual(RectF64.FromSize(2, 2, 50, 30), GetBounds(fill));
    }

    [TestMethod]
    public void Cells_CanChange()
    {
        var (first, second) = (new Probe(10, 10), new Probe(20, 20));
        var grid = new Grid().Cell(0, 0, first).Cell(0, 1, second);
        using var app = Show(grid);
        grid.Cell(1, 1, first);
        app.Turn();
        Assert.AreEqual(new PointF64(0, 20), first.Position, "The first column is empty now.");
        grid.Cell(0, 0, second);
        app.Turn();
        Assert.AreEqual(new PointF64(20, 20), first.Position);
        Assert.IsTrue(grid.Remove(second));
        app.Turn();
        Assert.AreEqual(new SizeF64(10, 10), grid.Size);
        grid.Add(second);
        app.Turn();
        Assert.AreEqual(new PointF64(20, 20), first.Position, "It has its cell again.");
    }

    [TestMethod]
    public void WrongArguments_ChangeNothing()
    {
        var (grid, probe) = (new Grid(), new Probe(1, 1));
        Assert.ThrowsExactly<ArgumentNullException>(() => grid.Cell(0, 0, null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.Cell(-1, 0, probe));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.Cell(0, -1, probe));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.Cell(0, 0, 0, 1, probe));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.Cell(0, 0, 1, 0, probe));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.Cell(int.MaxValue, 0, probe));
        Assert.AreEqual(0, grid.Children.Length);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Track.Fixed(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Track.Fixed(Infinite));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Track.Share(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Track.Share(double.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Track.Auto.Min(Infinite));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Track.Auto.Max(double.NaN));
        Assert.AreEqual(Track.Auto, default);
        Assert.AreEqual(Track.Auto, Track.Auto.Max(Infinite));
        Assert.AreEqual("Share(1.5).Min(2).Max(3)", Track.Share(1.5).Min(2).Max(3).ToString());
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void Neighbors_HaveNoGap(double scale)
    {
        var probes = Enumerable.Range(0, 7).Select(static _ => Stretched(1, 1)).ToArray();
        var grid = new Grid();
        grid.Columns([Track.Fixed(3.3), .. Enumerable.Range(1, 6).Select(static i => Track.Share(i))]).Rows([.. Enumerable.Repeat(Track.Share(1), 7)]);
        for (var i = 0; i < probes.Length; i++)
        {
            grid.Cell(i, i, probes[i]);
        }

        using var app = new TestApplication(() => new Window("Test") { Width = 200, Height = 100, Content = grid }, scale);
        for (var size = 100; size < 140; size++)
        {
            app.Resize(new SizeF64(size, size));
            for (var i = 1; i < probes.Length; i++)
            {
                Assert.AreEqual(probes[i - 1].Position.X + probes[i - 1].Size.Width, probes[i].Position.X, 1e-6);
                Assert.AreEqual(probes[i - 1].Position.Y + probes[i - 1].Size.Height, probes[i].Position.Y, 1e-6);
            }

            Assert.AreEqual(grid.Size.Width, probes[^1].Position.X + probes[^1].Size.Width, 1e-6);
            Assert.AreEqual(grid.Size.Height, probes[^1].Position.Y + probes[^1].Size.Height, 1e-6);
        }
    }

    [TestMethod]
    [DoNotParallelize] // Its memory comes from a pool that all tests share.
    public void NewSize_AllocatesNothing()
    {
        var probe = new Probe(10, 10);
        using var app = Show(new Grid { ColumnSpacing = 3 }.Columns(Track.Auto, Track.Share(1), Track.Share(2).Max(50))
            .Cell(0, 0, probe).Cell(0, 1, new TextBlock("A text that is too long for this narrow place")).Cell(1, 0, 1, 2, new Button("Go")).Cell(1, 2, new Probe(5, 5)));
        var height = 10;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            probe.Wanted = new SizeF64(10, ++height);
            app.Turn();
        }));
    }

    private static Probe Stretched(double width, double height)
        => new(width, height) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };

    private static TestApplication Show(Visual content, double width = 200) => new(() => new Window("Test") { Width = width, Height = 100, Content = content });

    private static RectF64 GetBounds(Visual visual) => RectF64.FromSize(visual.GetPositionInWindow().X, visual.GetPositionInWindow().Y, visual.Size.Width, visual.Size.Height);

    /// <summary>Shows the grid with a length in one direction, and compares the tracks. The spacing is 5.</summary>
    private static void AssertLengths(Grid grid, double room, string expected, Func<Visual, (double, double)> get, Box[] boxes)
    {
        (grid.HorizontalAlignment, grid.VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        using var app = new TestApplication(() => new Window("Test") { Width = room, Height = room, Content = grid });
        var start = 0d;
        foreach (var (box, length) in boxes.Zip(expected.Split(' ').Select(static text => double.Parse(text, System.Globalization.CultureInfo.InvariantCulture))))
        {
            Assert.AreEqual((start, length), get(box), expected);
            start += length + 5;
        }
    }

    private static Track[] ParseTracks(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static name => name switch
    {
        "auto" => Track.Auto,
        "automax25" => Track.Auto.Max(25),
        "automin50" => Track.Auto.Min(50),
        "share1" => Track.Share(1),
        "share2" => Track.Share(2),
        "share1max30" => Track.Share(1).Max(30),
        "share1min90" => Track.Share(1).Min(90),
        "fixed10" => Track.Fixed(10),
        "fixed50" => Track.Fixed(50),
        _ => throw new ArgumentException(name),
    })];

    /// <summary>Fills its place, and gives up at most half of its size.</summary>
    private sealed class Box : Visual
    {
        private readonly SizeF64 _natural;

        public Box(double width, double height)
        {
            _natural = new SizeF64(width, height);
            (HorizontalAlignment, VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        }

        protected override SizeHints OnMeasure(MeasureContext context)
            => new(_natural) { Min = new SizeF64(_natural.Width / 2, _natural.Height / 2), ShrinkX = 1, ShrinkY = 1 };
    }

    /// <summary>Asks the visual in it, and gives it its natural size.</summary>
    private sealed class Asks(Visual child, LayoutConstraints constraints) : Panel(child)
    {
        public SizeHints Answer { get; private set; }

        protected override SizeHints OnMeasure(MeasureContext context) => Answer = context.Measure(Children[0], constraints);

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], new RectF64(default, Answer.Natural));
    }
}
