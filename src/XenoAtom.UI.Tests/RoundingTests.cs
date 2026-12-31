// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A size on whole pixels stays the same, whatever place it gets. A pixel that is lost cuts a text off, or moves it into another line.</summary>
[TestClass]
public sealed class RoundingTests
{
    private static readonly double[] s_scales = [1, 1.25, 1.5, 1.75, 2, 2.25];

    /// <summary>A place can start in the middle of a pixel, such as 7 units at a scale of 1.5. Then the last bits of the sum decide where the other edge goes.</summary>
    [TestMethod]
    public void APlaceThatBeginsBetweenPixels_KeepsItsLength()
    {
        foreach (var scale in s_scales)
        {
            for (var start = -40d; start < 400; start += .25)
            {
                for (var pixels = 1; pixels < 300; pixels += 7)
                {
                    var length = Visual.Round(start + (pixels / scale), scale) - Visual.Round(start, scale);
                    Assert.AreEqual(pixels, length * scale, 1e-6, $"{pixels} pixels from {start} on at {scale}");
                }
            }
        }
    }

    [TestMethod]
    public void AVisual_GetsTheSizeThatItAskedFor_WhereverItStands()
    {
        foreach (var scale in s_scales)
        {
            var places = new Places();
            for (var i = 0; i < 400; i++)
            {
                places.Add(new TextBlock($"Name {i * 7919}"));
            }

            using var app = new TestApplication(() => new Window("Test") { Width = 1200, Height = 900, Content = places }, scale);
            foreach (var child in places.Children)
            {
                var text = (TextBlock)child;
                Assert.AreEqual(1, text.Shown!.Lines.Length, $"{text.Text} at {text.Position} at {scale}");
                Assert.IsFalse(text.IsTrimmed);
            }
        }
    }

    [TestMethod]
    public void AColumnByContent_ShowsItsNumbers_BesideAShare()
    {
        double[] numbers = [212.4, 96.1, 2125.4, 7.3, 1024.8, 333.3, 41.9, 868.6];
        foreach (var scale in s_scales)
        {
            foreach (var width in new[] { 560, 604, 648, 700 })
            {
                using var app = new TestApplication(
                    () => new Window("Test")
                    {
                        Width = width,
                        Height = 400,
                        Content = new DataGrid<double, double>(new BindableList<double>(numbers), static number => number)
                        {
                            Name = "Numbers",
                            Columns =
                            {
                                new TextColumn<double>("Name", static number => $"Of {number}") { Width = Track.Share(1).Min(140) },
                                new NumberColumn<double, double>("Memory", static number => number) { Format = "0.0", Unit = "MiB" },
                                new NumberColumn<double, double>("Half", static number => number / 2) { Format = "0.00" },
                                new NumberColumn<double, double>("Third", static number => number / 3) { Format = "0.000", Unit = "s" },
                            },
                        },
                    },
                    scale);
                app.FinishMotion();
                var cut = DrawnTexts.Read(app).Where(static text => text.IsCut).Select(static text => text.Text);
                Assert.IsEmpty(cut, $"{width} at {scale}: {string.Join(", ", cut)}");
            }
        }
    }

    [TestMethod]
    [DataRow(560)]
    [DataRow(900)]
    public void TheNamesAboveAChart_StandInOneRow(double width)
    {
        foreach (var scale in s_scales)
        {
            using var app = new TestApplication(
                () => new Window("Test")
                {
                    Width = width,
                    Height = 400,
                    Content = new BarChart<int>([1, 2, 3], static item => $"Item {item}")
                    {
                        Name = "Sizes",
                        Series = { new BarSeries<int>("code", static item => item), new BarSeries<int>("data", static item => 4 - item) },
                    },
                },
                scale);
            var (code, data) = (app.Find(Role.ToggleButton, "code").Bounds, app.Find(Role.ToggleButton, "data").Bounds);
            Assert.AreEqual(code.Top, data.Top, $"at {scale}");
            Assert.IsGreaterThan(code.Right, data.Left, $"at {scale}");
        }
    }

    /// <summary>Puts each visual at a place of its own, with the room that it asks for.</summary>
    private sealed class Places : Visual
    {
        public void Add(Visual child) => AddChild(child);

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            foreach (var child in Children)
            {
                context.Measure(child, LayoutConstraints.Unbounded);
            }

            return new SizeHints(new SizeF64(100, 100));
        }

        protected override void OnArrange(ArrangeContext context)
        {
            for (var i = 0; i < Children.Length; i++)
            {
                var size = context.Measure(Children[i], LayoutConstraints.Unbounded).Natural;
                context.Arrange(Children[i], RectF64.FromSize(1 + (i * 1.5), i, size.Width, size.Height));
            }
        }
    }
}
