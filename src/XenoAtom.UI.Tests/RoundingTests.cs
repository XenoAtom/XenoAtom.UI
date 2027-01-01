// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Docking;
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
                var texts = GetTexts(app);
                var cut = texts.Where(static text => text.Contains('\u2026', StringComparison.Ordinal));
                Assert.IsEmpty(cut, $"{width} at {scale}: {string.Join(", ", cut)}");
                Assert.HasCount((numbers.Length * 6) + 4, texts, $"{width} at {scale}: {string.Join(", ", texts)}");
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

    [TestMethod]
    [DataRow(1.25, 212, 101, 103)]
    [DataRow(1.1, 207, 100, 100)]
    public void ColumnsThatFillTheGrid_AreAllThere(double scale, double width, double first, double second)
    {
        var grid = CreateGrid(width, Track.Fixed(first), Track.Fixed(second));
        using var app = Show(grid, scale);
        app.FinishMotion();
        CollectionAssert.AreEquivalent(new[] { "A", "First", "B", "Last" }, GetTexts(app));
    }

    [TestMethod]
    public void AColumnThatGetsAPixel_LeavesTheOthersTheirRoom()
    {
        const double scale = 1.5;
        var grid = CreateGrid(210, Track.Fixed(100), Track.Fixed(101 + (1 / 3d)));
        using var app = Show(grid, scale);
        app.FinishMotion();
        app.Run(() => ((IDataGrid)grid).Columns.Resize(grid.Columns[0], 151 / scale));
        app.FinishMotion();
        CollectionAssert.AreEquivalent(new[] { "A", "First", "B", "Last" }, GetTexts(app));
        Assert.AreEqual(151, ((IDataGrid)grid).Columns.Places!.Items[0].Width * scale, 1e-6);
    }

    [TestMethod]
    public void AColumnThatStays_LeavesExactlyTheRoomToScroll()
    {
        DataGridColumn[] columns =
        [
            new TextColumn<int>("A", static _ => "First") { Width = Track.Fixed(67) },
            new TextColumn<int>("B", static _ => "Last") { Width = Track.Fixed(100) },
        ];
        var places = new ColumnSet(columns, Array.ConvertAll(columns, ColumnSet.Read), 1, 0).GetPlaces(184 / 1.25, 1.25);
        Assert.AreEqual(1, places.Frozen);
    }

    [TestMethod]
    public void ADockStrip_ShowsAllToolsThatHaveRoom()
    {
        var dock = new DockView(static _ => null);
        var strip = new DockStrip(dock) { Height = 426 / 1.75, Width = 38 };
        var tools = Enumerable.Range(1, 7).Select(number => new DockStripItem(dock, new DockPane($"Tool {number}", static () => new Button("Tool")))).ToList();
        strip.Show(tools, []);
        using var app = Show(strip, 1.75);
        Assert.AreEqual(7, tools.Count(static tool => tool.IsPresent));
    }

    [TestMethod]
    public void ADockHead_ShowsItsTools_AtItsNaturalWidth()
    {
        var tools = new TextBlock("OK") { Width = 34 / 1.5 };
        var head = new DockHead(new DockView(static _ => null), static () => null);
        head.Show(tools, false);
        using var app = Show(head, 1.5);
        Assert.IsTrue(tools.IsPresent);
        CollectionAssert.Contains(GetTexts(app), "OK");
    }

    [TestMethod]
    public void AChartTable_ShowsAllRowsThatHaveRoom()
    {
        var chart = new BarChart<int>([1, 2, 3, 4], static item => $"Item {item}")
        {
            Name = "Sizes",
            ShowsTable = true,
            Legend = ChartLegend.None,
            Height = 112,
            Series = { new BarSeries<int>("code", static item => item) },
        };
        using var app = Show(chart.Use(Theme.Nocturne with { TextScale = 1.5 }), 1.5);
        Assert.AreEqual(2, chart.Table!.Count);
    }

    [TestMethod]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(1.75)]
    public void ABreadcrumb_KeepsTheButtonForTheOthers(double scale)
    {
        var crumbs = new Breadcrumb<string>("Long name", static name => name == "Long name" ? "Parent" : null, static name => name) { Width = Visual.RoundUp(52.85, scale) + 32 };
        using var app = Show(crumbs.Use(Theme.Nocturne with { TextScale = 1.5 }), scale);
        Assert.IsTrue(crumbs.HasMore);
    }

    [TestMethod]
    public void AMeterOfParts_ShowsItsNumbers_WhenTheyHaveRoom()
    {
        const double scale = 1.5;
        var meter = new Meter { Name = "Disk", Look = MeterLooks.Parts, Maximum = 500, Format = "0", Unit = "GB", Width = 325 / scale, Parts = [new("Projects", 120), new("Games", 80)] };
        using var app = Show(meter, scale);
        Assert.AreEqual("Projects, 120 GB, Games, 80 GB", string.Join(", ", GetTexts(app)));
    }

    /// <summary>The largest offset is a difference. Its last bits do not say that somebody has scrolled away from the end.</summary>
    [TestMethod]
    public void ADocumentThatFollowsItsEnd_StaysThere_AtEachWidth()
    {
        foreach (var scale in s_scales)
        {
            var text = new TextPart();
            var flow = new DocumentFlow { Name = "Answer", FollowsEnd = true, Parts = { new TextPart("Why does a guitar sound different?") { Kind = TextKind.Subheading }, text } };
            using var app = Show(flow.Use(Theme.Nocturne with { TextScale = 1.5 }), scale);
            for (var count = 1; count < 80; count++)
            {
                app.Run(() => text.Runs = [string.Join(' ', Enumerable.Repeat("Near the bridge", count))]);
                app.Resize(new SizeF64(600 - ((count % 9) * 28), 180 + (count % 5 * 4)));
                app.FinishMotion();
                Assert.AreEqual(flow.ScrollPart.MaxOffset.Y, flow.ScrollPart.Offset.Y, .5 / scale, $"{count} at {scale}");
            }
        }
    }

    [TestMethod]
    public void ALogThatFollowsItsEnd_StaysThere_AtEachHeight()
    {
        foreach (var scale in s_scales)
        {
            var document = new LogDocument();
            var log = new LogView(document) { Name = "Log" };
            using var app = Show(log.Use(Theme.Nocturne with { TextScale = 1.5 }), scale);
            for (var count = 1; count < 80; count++)
            {
                app.Run(() => document.Add($"Line {count}"));
                app.Resize(new SizeF64(600, 180 + (count % 9 * 4)));
                app.FinishMotion();
                Assert.IsTrue(log.IsFollowing, $"{count} at {scale}");
            }
        }
    }

    /// <summary>Either there is room for all names, or only the one of the step at work is there. None is cut off.</summary>
    [TestMethod]
    public void AProgressBarWithSteps_CutsNoName()
    {
        foreach (var scale in s_scales)
        {
            var bar = new ProgressBar { Name = "Work", Look = ProgressBarLooks.Steps, Steps = ["Download", "Check", "Install"], Value = .4 };
            using var app = Show(new HStack(bar), scale);
            var natural = bar.Size.Width;
            Assert.AreEqual("Download, Check, Install", string.Join(", ", GetTexts(app)), $"at {scale}");
            for (var pixels = 1; pixels < 40; pixels++)
            {
                app.Run(() => bar.Width = natural - (pixels / scale));
                Assert.IsFalse(DrawnTexts.Read(app).Exists(static text => text.IsCut || text.IsClipped), $"{pixels} less at {scale}: {string.Join(", ", GetTexts(app))}");
            }
        }
    }

    [TestMethod]
    public void ALogBar_AsksForWhatItNeeds()
    {
        foreach (var scale in s_scales)
        {
            var bar = new LogBar(new LogView(new LogDocument()));
            using var app = Show(bar, scale);
            var needed = 12 + Visual.Round(bar.Scope!.Sizes.Lamp, scale) + 8 + bar.Label.Size.Width + 8 + bar.Hint.Size.Width + 8 + Math.Max(20, bar.KeyLabel.Size.Width + 10) + 6;
            app.Run(() => bar.Width = Visual.RoundUp(needed, scale));
            Assert.IsGreaterThan(0, bar.Hint.Size.Width, $"at {scale}");
        }
    }

    /// <summary>A tab with a name of a letter has no other room than that for its parts.</summary>
    [TestMethod]
    public void ATabWithAShortName_KeepsItsCross()
    {
        foreach (var scale in s_scales)
        {
            foreach (var name in new[] { "A", "I", "W", "Go", "C#", "UI", "abc" })
            {
                var dock = new DockView(static key => new DockPane(key.Name, static () => new TextBlock("Text")) { IsDocument = true }) { Layout = new DockLayout(new DockGroup(name)) };
                using var app = Show(dock, scale);
                var tab = Find<Tab>(app.Window)!;
                Assert.IsGreaterThan(0, tab.ClosePart.Size.Width, $"{name} at {scale}");
            }
        }
    }

    private static T? Find<T>(Visual visual) where T : Visual
        => visual as T ?? visual.UntrackedChildren.ToArray().Select(Find<T>).FirstOrDefault(static found => found is not null);

    private static DataGrid<int, int> CreateGrid(double width, Track first, Track second)
        => new(new BindableList<int>([1]), static item => item)
        {
            Name = "Grid",
            Width = width,
            Columns =
            {
                new TextColumn<int>("A", static _ => "First") { Width = first },
                new TextColumn<int>("B", static _ => "Last") { Width = second, Priority = 1 },
            },
        };

    private static TestApplication Show(Visual content, double scale) => new(() => new Window("Test") { Width = 600, Height = 400, Content = content }, scale);

    private static List<string> GetTexts(TestApplication app) => [.. DrawnTexts.Read(app).Select(static text => text.Text)];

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
