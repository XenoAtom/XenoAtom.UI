// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Shell;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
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
