// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary><c>samples/Gallery</c> in windows from the narrowest one to a very wide one, and while somebody pulls at their edge.</summary>
[TestClass]
public sealed class GalleryWidthTests
{
    // High enough for each page, so nothing scrolls up and down.
    private const double Height = 5000;

    private static readonly double[] s_widths = [420, 620, 700, 940, 1180, 1500, 2000, 2800];

    public static IEnumerable<object[]> Pages => GalleryTests.Pages;

    /// <summary>Nothing is cut off, no page scrolls to its side, and a page takes the room that there is, up to a width where it stands in the middle.</summary>
    [TestMethod]
    [DynamicData(nameof(Pages))]
    public void Page_UsesTheWidth(string name)
    {
        // Once with the panel for the look, and once from right to left without it.
        foreach (var isRightToLeft in new[] { false, true })
        {
            using var app = Create(name, s_widths[^1], Height, isRightToLeft);
            if (isRightToLeft)
            {
                app.Find(Role.ToggleButton, "Look").Press();
            }

            foreach (var width in s_widths)
            {
                app.Resize(new SizeF64(width, Height));
                app.FinishMotion();
                var how = $"{width}{(isRightToLeft ? ", from right to left" : ", with the panel")}";
                GalleryLargeTextTests.VerifySides(app, how);

                var body = GalleryTests.FindBody(app);
                Assert.AreEqual(0, body.MaxOffset.X, how);

                var (left, right) = (double.PositiveInfinity, 0d);
                foreach (var section in FindSections(app))
                {
                    var x = section.GetPositionInWindow().X;
                    (left, right) = (Math.Min(left, x), Math.Max(right, x + section.Size.Width));
                }

                var start = body.GetPositionInWindow().X + body.Viewport.Left;
                var (before, after) = (left - start, start + body.Viewport.Width - right);
                Assert.AreEqual(before, after, 1, $"{how}: the page is not in the middle.");
                Assert.IsGreaterThan(Math.Min(body.Viewport.Width - 80, 1900), right - left, $"{how}: the page leaves room.");

                // The end of a long line is hard to find. The first one is the summary of the page.
                Assert.IsLessThanOrEqualTo(PageView.ReadingWidth, app.FindAll<TextBlock>().First(static text => text.Visual.Kind == TextKind.BodyLarge).Bounds.Width, how);
            }
        }
    }

    /// <summary>In a wide window the code stands beside what it is about, and the sections beside each other.</summary>
    [TestMethod]
    public void AWideWindow_HasColumns()
    {
        using var app = Create("Button", 1180, Height);
        Assert.AreEqual(1, CountColumns());
        app.Resize(new SizeF64(1500, Height));
        Assert.AreEqual(2, CountColumns());
        app.Resize(new SizeF64(2800, Height));
        Assert.AreEqual(3, CountColumns());

        int CountColumns() => FindSections(app).Select(static section => section.GetPositionInWindow().X).Distinct().Count();
    }

    /// <summary>Somebody pulls at the edge of the window. The same controls move, with all that was done in them, and the one with the keyboard stays in sight.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PullingAtTheEdge_KeepsTheKeyboardAndTheState(bool isRightToLeft)
    {
        using var app = Create("Button", 2800, 500, isRightToLeft);
        var forward = app.Find<Button>(static button => button.Content is TextBlock { Text: "Forward" });
        var button = forward.Visual;
        forward.Click();
        forward.Focus();
        var body = GalleryTests.FindBody(app);
        foreach (var width in GetWidthsOfAPull())
        {
            app.Resize(new SizeF64(width, 500));
            Assert.AreSame(button, app.Window.FocusedVisual, $"{width}");
            var top = button.GetPositionInWindow().Y - body.GetPositionInWindow().Y;
            Assert.IsTrue(top >= 0 && top + button.Size.Height <= body.Size.Height, $"{width}: the button is at {top}.");
        }

        Assert.IsTrue(app.Exists(Role.Text, "1 steps"));
    }

    /// <summary>What the person reads stays in sight when it goes into another column, and a page that is at its top stays there.</summary>
    [TestMethod]
    public void PullingAtTheEdge_KeepsWhatThePersonReads()
    {
        using var app = Create("Text box", 2800, 500);
        var body = GalleryTests.FindBody(app);
        foreach (var width in GetWidthsOfAPull())
        {
            app.Resize(new SizeF64(width, 500));
            Assert.AreEqual(0, body.Offset.Y, $"{width}");
        }

        app.Resize(new SizeF64(700, 500));
        app.Run(() => body.Offset = body.MaxOffset);
        var code = FindSections(app).MaxBy(GetSeen)!;
        foreach (var width in GetWidthsOfAPull().Reverse())
        {
            app.Resize(new SizeF64(width, 500));
            Assert.IsGreaterThan(60, GetSeen(code), $"{width}");
        }

        double GetSeen(Visual visual)
        {
            var (start, top) = (visual.GetPositionInWindow().Y, body.GetPositionInWindow().Y);
            return Math.Min(top + body.Size.Height, start + visual.Size.Height) - Math.Max(top, start);
        }
    }

    /// <summary>A page that only gets a little wider, without another column, stays where it is.</summary>
    [TestMethod]
    public void WithoutOtherColumns_ThePageStays()
    {
        using var app = Create("Button", 700, 400);
        var body = GalleryTests.FindBody(app);
        app.Run(() => body.Offset = new PointF64(0, 200));
        app.Resize(new SizeF64(701, 400));
        Assert.AreEqual(200, body.Offset.Y);
    }

    /// <summary>Somebody pulls at the lower edge, or makes the window much lower at once.</summary>
    [TestMethod]
    public void ALowerWindow_KeepsTheKeyboardInSight()
    {
        using var app = Create("Button", 700, 1000);
        var forward = app.Find<Button>(static button => button.Content is TextBlock { Text: "Forward" }).Visual;
        app.Run(() => forward.Focus());
        var body = GalleryTests.FindBody(app);
        foreach (var height in new[] { 400d, 1000, 700, 390 })
        {
            app.Resize(new SizeF64(700, height));
            var top = forward.GetPositionInWindow().Y - body.GetPositionInWindow().Y;
            Assert.IsTrue(top >= 0 && top + forward.Size.Height <= body.Size.Height, $"{height}: the button is at {top}.");
        }
    }

    /// <summary>What the person saw while the window was pulled is forgotten after it. They scroll on, and something else changes the columns.</summary>
    [TestMethod]
    public void OtherColumnsWithoutAPull_DoNotScroll()
    {
        var last = CreateBox(200, 40);
        var row = new Columns { ColumnWidth = 200 };
        row.Add(CreateBox(200, 40));
        row.Add(last);
        var page = new Columns();
        page.Add(CreateBox(200, 700));
        page.Add(row);
        page.Add(CreateBox(200, 1500));
        var viewer = new ScrollViewer(new PagePlace(page));
        using var app = TestApplication.Show(viewer);
        app.Resize(new SizeF64(700, 400));
        app.Run(() => viewer.Offset = new PointF64(0, 100));
        app.Resize(new SizeF64(690, 400));
        app.Run(() => viewer.Offset = new PointF64(0, 750));
        app.Run(() => last.IsVisible = false);
        app.FinishMotion();
        Assert.AreEqual(750, viewer.Offset.Y);
    }

    /// <summary>A panel finds the same columns when it measures and when it gives the places, also where a width has no exact number. Otherwise its last row is below its end.</summary>
    [TestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    public void Panels_HoldAllThatIsInThem(double scale)
    {
        var columns = new Columns { ColumnWidth = 92, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Stretch };
        for (var i = 0; i < 5; i++)
        {
            columns.Add(CreateBox(20, 20));
        }

        var beside = new Beside(CreateBox(20, 20), CreateBox(20, 30)) { ColumnWidth = 340, Spacing = 1, HorizontalAlignment = HorizontalAlignment.Stretch };
        using var app = new TestApplication(() => new Window("Panels") { Content = new VStack(columns, beside) }, scale);
        var margins = Enumerable.Range(0, 30).Select(i => i / scale).ToArray();

        // Around the widths at which the last column comes: 5 of 92 with 4 spaces, and 2 of 340 with one.
        foreach (var pixels in new[] { 492, 681 }.SelectMany(width => Enumerable.Range((int)(width * scale) - 2, 6)))
        {
            foreach (var margin in margins)
            {
                app.Run(() => columns.Margin = beside.Margin = new InsetsF64(margin, 0, 0, 0));
                app.Resize(new SizeF64((pixels / scale) + margin, 300));
                foreach (var panel in new Visual[] { columns, beside })
                {
                    foreach (var child in panel.Children)
                    {
                        Assert.IsLessThanOrEqualTo(panel.Size.Height + .01, child.Position.Y + child.Size.Height, $"{panel}: {pixels} pixels behind {margin}");
                    }
                }
            }
        }
    }

    /// <summary>A control that the person saw only in part does not pull the page away from its top.</summary>
    [TestMethod]
    public void AControlSeenInPart_DoesNotScroll()
    {
        var button = new Button("Next") { MinHeight = 40 };
        var page = new Columns();
        page.Add(CreateBox(200, 350));
        page.Add(button);
        page.Add(CreateBox(200, 1500));
        var viewer = new ScrollViewer(new PagePlace(page));
        using var app = TestApplication.Show(viewer);
        app.Resize(new SizeF64(700, 1000));
        app.Run(() => button.Focus());
        app.Resize(new SizeF64(700, 400));
        app.Run(() => viewer.Offset = default);
        app.FinishMotion();
        app.Resize(new SizeF64(710, 400));
        app.FinishMotion();
        Assert.AreEqual(0, viewer.Offset.Y);
    }

    /// <summary>One of two that is not there takes no room and has no line.</summary>
    [TestMethod]
    [DataRow(300)]
    [DataRow(700)]
    public void Beside_GivesTheRoomToTheOtherOne(double width)
    {
        var (first, second) = (CreateBox(20, 40), CreateBox(20, 50));
        var beside = new Beside(first, second) { ColumnWidth = 200, Spacing = 32, HasLine = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        using var app = TestApplication.Show(new VStack(beside));
        app.Resize(new SizeF64(width, 300));
        app.Run(() => first.IsVisible = false);
        app.FinishMotion();
        Assert.AreEqual(RectF64.FromSize(0, 0, width, 50), RectF64.FromSize(second.Position.X, second.Position.Y, second.Size.Width, beside.Size.Height));
        app.Run(() => (first.IsVisible, second.IsVisible) = (true, false));
        app.FinishMotion();
        Assert.AreEqual(RectF64.FromSize(0, 0, width, 40), RectF64.FromSize(first.Position.X, first.Position.Y, first.Size.Width, beside.Size.Height));
        app.Run(() => first.IsVisible = false);
        app.FinishMotion();
        Assert.AreEqual(0, beside.Size.Height);
    }

    /// <summary>The line is in the space between the two, on whole pixels, also when the second one stands lower.</summary>
    [TestMethod]
    [DataRow(1, false)]
    [DataRow(1, true)]
    [DataRow(1.5, false)]
    [DataRow(2, false)]
    public void Beside_HasASharpLine(double scale, bool isRightToLeft)
    {
        var second = CreateBox(20, 20);
        second.VerticalAlignment = VerticalAlignment.Center;
        var beside = new Beside(CreateBox(20, 60), second) { ColumnWidth = 100, Spacing = 1, HasLine = true, HorizontalAlignment = HorizontalAlignment.Stretch };
        using var app = new TestApplication(() => new Window("Line") { Content = new VStack(beside) { FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight } }, scale);
        app.Resize(new SizeF64(300, 100));
        app.FinishMotion();
        var row = app.Capture().GetRow((int)(5 * scale)).ToArray().Chunk(4).Select(static pixel => BitConverter.ToUInt32(pixel)).ToArray();
        var ground = row[2];
        var line = Enumerable.Range(0, (int)(300 * scale)).Where(x => row[x] != ground).ToArray();
        var gap = (int)Math.Round(scale, MidpointRounding.AwayFromZero);
        var end = (int)Math.Round((isRightToLeft ? second.Position.X + second.Size.Width : second.Position.X) * scale);
        CollectionAssert.AreEqual(Enumerable.Range(isRightToLeft ? end : end - gap, gap).ToArray(), line);
        Assert.HasCount(1, line.Select(x => row[x]).Distinct());
    }

    /// <summary>All columns of a row have the same width up to one pixel for each, also with small pixels.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.5)]
    [DataRow(3)]
    public void Columns_AreEqual(double scale)
    {
        var columns = new Columns { ColumnWidth = 100, Spacing = 32, HorizontalAlignment = HorizontalAlignment.Stretch };
        columns.Add(CreateBox(20, 20));
        columns.Add(CreateBox(20, 20));
        using var app = new TestApplication(() => new Window("Columns") { Content = new VStack(columns) }, scale);
        for (var pixels = 900; pixels < 912; pixels++)
        {
            app.Resize(new SizeF64(pixels / scale, 100));
            Assert.AreEqual(columns.Children[0].Size.Width * scale, columns.Children[1].Size.Width * scale, 1.01, $"{pixels} pixels");
        }
    }

    /// <summary>The page gets the width with which it was measured. Otherwise its last line could be cut off.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    public void ThePage_GetsItsMeasuredWidth(double scale)
    {
        var page = new Probe();
        using var app = new TestApplication(() => new Window("Page") { Content = new ScrollViewer(new PagePlace(page)) }, scale);
        app.System.TextScale = 1.25;
        foreach (var width in Enumerable.Range(0, 12).Select(i => 2520 + i).Concat([10, 39, 300]))
        {
            app.Resize(new SizeF64(width, 300));
            app.FinishMotion();
            Assert.IsGreaterThanOrEqualTo(0, page.Measured, $"{width}");
            Assert.AreEqual(page.Measured, page.Size.Width, 1e-6, $"{width}");
        }
    }

    /// <summary>Remembers the width that it was asked for last.</summary>
    private sealed class Probe : Visual
    {
        public double Measured { get; private set; }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            if (double.IsPositiveInfinity(context.Constraints.MaxHeight))
            {
                Measured = context.Constraints.MaxWidth;
            }

            return new SizeHints(new SizeF64(context.Constraints.MaxWidth, 100)) { GrowX = 1, ShrinkX = 1 };
        }
    }

    private static ZStack CreateBox(double width, double height) => new() { MinWidth = width, MinHeight = height };

    private static IEnumerable<double> GetWidthsOfAPull() => Enumerable.Range(0, 181).Select(static step => 2220 - (step * 10d));

    /// <summary>Finds what the columns of the page have in them.</summary>
    private static List<Visual> FindSections(TestApplication app)
    {
        var sections = new List<Visual>();
        Visit(((ComputedVisual)GalleryTests.FindBody(app).Content!).Children[0].Children[0]);
        return sections;

        void Visit(Visual visual)
        {
            if (visual is not Flow)
            {
                sections.Add(visual);
                return;
            }

            foreach (var child in visual.Children)
            {
                Visit(child);
            }
        }
    }

    private static TestApplication Create(string page, double width, double height, bool isRightToLeft = false)
    {
        var app = new TestApplication(() => MainWindow.Create(new GalleryOptions { Page = page, IsRightToLeft = isRightToLeft }), GalleryTests.WithTitle);
        app.Resize(new SizeF64(width, height));
        app.FinishMotion();
        return app;
    }
}
