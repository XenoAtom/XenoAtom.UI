// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a person does with a <see cref="LineChart"/>, and what it shows.</summary>
[TestClass]
public sealed class LineChartTests
{
    private static readonly StateSheetOptions s_sheet = new()
    {
        States =
        [
            ControlState.Normal,
            new("Moment", static (app, _) => { app.Find<LineChart>().Visual.CurrentX = 6; }),
            new("Part", static (app, _) => { app.Find<LineChart>().Visual.VisibleRange = ChartRange.Between(2, 7); }),
            new("Hidden", static (app, _) => { app.Find<LineChart>().Visual.Series[0].IsShown = false; }),
            new("Table", static (app, _) => { var chart = app.Find<LineChart>().Visual; (chart.ShowsTable, chart.CurrentX) = (true, 3); chart.Focus(); }),
            ControlState.Focused,
            ControlState.Disabled,
        ],
    };

    [TestMethod]
    public void LineChart_KeepsTheContract()
        => ControlContract.Verify(static () => Create(), new ContractOptions { Change = static chart => ((LineChart)chart).CurrentX = ((LineChart)chart).CurrentX is null ? 4 : null });

    /// <summary>With names at the ends of the lines, which stay at the right side in each language, and as a table.</summary>
    [TestMethod]
    public void AWideChart_AndATable_KeepTheContract()
    {
        ControlContract.Verify(static () => CreateWide(), new ContractOptions { Change = static chart => ((LineChart)chart).VisibleRange = new ChartRange(((LineChart)chart).VisibleRange is { Length: 4 } ? 3 : 4) });
        ControlContract.Verify(
            static () =>
            {
                var chart = CreateWide();
                chart.ShowsTable = true;
                return chart;
            },
            new ContractOptions { Change = static chart => ((LineChart)chart).CurrentX = ((LineChart)chart).CurrentX is 2 ? 3 : 2 });

        static LineChart CreateWide()
        {
            var chart = Create();
            (chart.Width, chart.Height, chart.VisibleRange) = (640, 260, new ChartRange(3));
            return chart;
        }
    }

    [TestMethod]
    public void LineChart_LooksLikeTimbre() => StateSheet.Capture(static () => Create(), s_sheet).Verify();

    [TestMethod]
    public void ThePointer_ShowsTheNearestPoint()
    {
        using var app = Show(Create(), out var chart);
        app.MovePointer(At(chart, 3.2, 10));
        Assert.AreEqual(3, chart.CurrentX);
        Assert.AreEqual("3, steady 40 ms, busy 18 ms", app.Find(Role.Chart, "Load").Value);
        app.MovePointer(At(chart, 3.8, 10));
        Assert.AreEqual(4, chart.CurrentX);

        // Both lines have a gap at 5, and one that is hidden has no value.
        app.MovePointer(At(chart, 5, 10));
        Assert.AreEqual("5, steady 40 ms, busy \u2014", app.Find(Role.Chart, "Load").Value);
        app.Find(Role.ToggleButton, "busy").Toggle();
        Assert.AreEqual("5, steady 40 ms", app.Find(Role.Chart, "Load").Value);

        app.MovePointer(new PointF64(1, 1));
        Assert.IsNull(chart.CurrentX);
    }

    [TestMethod]
    public void Keys_GoFromPointToPoint()
    {
        using var app = Show(Create(), out var chart);
        var node = app.Find(Role.Chart, "Load");
        node.Focus();
        app.PressKey(Key.Left);
        Assert.AreEqual(10, chart.CurrentX);
        app.PressKey(Key.Left);
        Assert.AreEqual(9, chart.CurrentX);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, chart.CurrentX);
        app.PressKey(Key.Down);
        Assert.AreEqual("0, steady 40 ms", node.Value);
        app.PressKey(Key.Down);
        Assert.AreEqual("0, busy 0 ms", node.Value);
        app.PressKey(Key.PageDown);
        Assert.AreEqual(1, chart.CurrentX);
        app.PressKey(Key.Escape);
        Assert.IsNull(chart.CurrentX);
    }

    /// <summary>A person cannot change what follows a function, and nothing fails when they try.</summary>
    [TestMethod]
    public void WhatFollowsAFunction_StaysAsItIs()
    {
        var (range, x) = (new State<ChartRange?>(new ChartRange(5)), new State<double?>(null));
        using var app = Show(Create().VisibleRange(() => range.Value).CurrentX(() => x.Value).ShowsTable(() => x.Value == 1), out var chart);
        app.MovePointer(At(chart, chart.Frame.Range.From + 2, chart.Frame.Values.From));
        app.Find<LineChart>().Wheel(0, -2);
        app.Find<LineChart>().Focus();
        foreach (var key in (Key[])[Key.Right, Key.Plus, Key.D0, Key.T, Key.Home, Key.Escape])
        {
            app.PressKey(key);
        }

        app.MovePointer(new PointF64(0, 0));
        Assert.AreEqual((new ChartRange(5), null, false), (chart.VisibleRange, chart.CurrentX, chart.ShowsTable));
    }

    /// <summary>A fast wheel sends several steps before the next frame. Each one goes on from the one before, in the picture and in the table.</summary>
    [TestMethod]
    public void StepsBeforeTheNextFrame_AllCount()
    {
        using var app = Show(Create(), out var chart);
        var place = At(chart, 5, 10);
        app.MovePointer(place);
        Turn(3, -1);
        Assert.AreEqual(10 / Math.Pow(1.25, 3), chart.VisibleRange!.Value.Length, 1e-9);
        Assert.AreEqual(5, chart.Frame.GetPoint(chart.Frame.GetX(5)), 1e-9);
        Assert.AreEqual(place.X, At(chart, 5, 10).X, 1e-6);

        (chart.VisibleRange, chart.CurrentX, chart.ShowsTable, chart.Height) = (null, 0, true, 130);
        app.Turn();
        place = app.Find(Role.Grid, "Load").Bounds.Center;
        var first = chart.Table!.Rows[0];
        Turn(2, 1);
        Assert.AreEqual(first + 6, chart.Table.Rows[0]);

        void Turn(int steps, int way)
        {
            for (var i = 0; i < steps; i++)
            {
                app.Platform.Send(app.Platform.Windows[0], new InputEvent { Kind = InputEventKind.PointerScrolled, Position = place, Scroll = new ScrollDelta(0, way) { Source = ScrollSource.Wheel } });
            }

            app.Turn();
        }
    }

    /// <summary>The names and the labels of a very small chart leave nothing for the lines, and still everybody sees where the keyboard is.</summary>
    [TestMethod]
    public void AChartWithoutRoom_ShowsThatItHasTheKeyboard()
    {
        using var app = TestApplication.Show(new VStack(Create().Width(40).Height(60)) { Padding = new InsetsF64(12) }.Use(Theme.Aubade with { TextScale = 2 }));
        var node = app.Find(Role.Chart, "Load");
        var side = RectF64.FromSize(node.Bounds.Left - 4, node.Bounds.Top, 3, node.Bounds.Height);
        var before = app.Capture(side).Pixels.ToArray();

        // The ring is only there for who uses the keyboard.
        app.PressKey(Key.Tab);
        Assert.IsTrue(node.IsFocused);
        CollectionAssert.AreNotEqual(before, app.Capture(side).Pixels.ToArray());
    }

    [TestMethod]
    public void Zoom_KeepsThePlaceOfThePointer()
    {
        using var app = Show(Create(), out var chart);
        var place = At(chart, 4, 10);
        app.MovePointer(place);
        app.Find(Role.Chart, "Load").Wheel(0, -2);
        var center = chart.Frame.Plot.Center.X;
        Assert.AreEqual(10 / 1.5625, chart.VisibleRange!.Value.Length, 1e-9);
        Assert.IsGreaterThan(0, center);

        // All again, with the button that is there now.
        app.Find(Role.Button, "Show all").Press();
        Assert.IsNull(chart.VisibleRange);
        Assert.IsFalse(app.Exists(Role.Button, "Show all"));

        app.Find(Role.Chart, "Load").Focus();
        app.PressKey(Key.Plus);
        Assert.IsNotNull(chart.VisibleRange);
        app.PressKey(Key.D0);
        Assert.IsNull(chart.VisibleRange);
    }

    [TestMethod]
    public void ADrag_ChoosesAPart_AndThenMovesIt()
    {
        using var app = Show(Create(), out var chart);
        Drag(app, At(chart, 2, 20), At(chart, 7, 20));
        Assert.AreEqual((2, 7), Round(chart.Frame.Range));

        // Half of what is seen to the right: earlier points come in.
        Drag(app, At(chart, 4, 20), At(chart, 5, 20));
        Assert.AreEqual((1, 6), Round(chart.Frame.Range));

        // Not further than the first point.
        Drag(app, At(chart, 2, 20), At(chart, 6, 20));
        Assert.AreEqual((0, 5), Round(chart.Frame.Range));
    }

    /// <summary>While the end is seen, new points come in. Somebody who looks at something older is not disturbed.</summary>
    [TestMethod]
    public void NewPoints_ComeIn_WhileTheEndIsSeen()
    {
        var data = new ChartData(100);
        data.Fill(0, 1, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]);
        using var app = Show(new LineChart { Name = "Load", Width = 400, Height = 200, Series = { new LineSeries("load", data) } }, out var chart);
        app.Run(() => chart.VisibleRange = new ChartRange(4));
        app.Turn();
        Assert.AreEqual((6, 10), Round(chart.Frame.Range));
        Add(11);
        Assert.AreEqual((7, 11), Round(chart.Frame.Range));

        app.Find(Role.Chart, "Load").Focus();
        app.PressKey(Key.Left, KeyModifiers.Shift);
        var range = chart.Frame.Range;
        Add(12);
        Assert.AreEqual(range, chart.Frame.Range);

        app.PressKey(Key.End);
        Assert.IsTrue(chart.VisibleRange!.Value.IsFollowing);

        void Add(double x)
        {
            data.Add(x, x);
            app.Advance(TimeSpan.FromMilliseconds(20));
        }
    }

    /// <summary>A color belongs to a series: it stays when another one goes, and the next one gets the free one.</summary>
    [TestMethod]
    public void AColor_StaysWithItsSeries()
    {
        var chart = new LineChart();
        var series = Enumerable.Range(0, 4).Select(static i => new LineSeries($"{i}", new ChartData())).ToArray();
        chart.Series.Add(series[0]);
        chart.Series.Add(series[1]);
        chart.Series.Add(series[2]);
        Assert.IsTrue(chart.Series.Remove(series[1]));
        Assert.AreEqual((ThemeColor.Chart1, ThemeColor.Chart3), (series[0].ShownColor, series[2].ShownColor));
        chart.Series.Add(series[3]);
        Assert.AreEqual(ThemeColor.Chart2, series[3].ShownColor);
        Assert.ThrowsExactly<ArgumentException>(() => new LineChart().Series.Add(series[3]));
    }

    /// <summary>At each width: labels do not touch each other, and names at the ends neither.</summary>
    [TestMethod]
    public void Labels_NeverOverlap()
    {
        var chart = Create();
        for (var i = 0; i < 4; i++)
        {
            var data = new ChartData();
            data.Fill(0, 1, [39, 39.5, 40.2]);
            chart.Series.Add(new LineSeries($"another one {i}", data));
        }

        using var app = Show(chart, out _);
        for (var width = 120; width < 900; width += 17)
        {
            app.Run(() => (chart.Width, chart.Height) = (width, 100 + (width / 3)));
            app.Turn();
            var end = double.NegativeInfinity;
            foreach (var mark in chart.Frame.Marks)
            {
                Assert.IsTrue(mark.Left > end + 8, $"{width}");
                end = mark.Left + chart.Texts[mark.Text].Width;
            }

            Assert.IsLessThanOrEqualTo(width + .5, end);
            var ends = chart.Frame.Ends.ToArray().Order().ToArray();
            for (var i = 1; i < ends.Length; i++)
            {
                Assert.IsGreaterThanOrEqualTo(chart.Keys.Items[0].Size.Height - .01, ends[i] - ends[i - 1], $"{width}");
            }
        }
    }

    /// <summary>A layout around it can ask how large it is with little room, and then give it much. The names get the room that they need there.</summary>
    [TestMethod]
    public void NamesAtTheEnds_DoNotKeepTheSizeOfAnotherWidth()
    {
        Assert.AreEqual(GetWidth(isAskedTwice: false), GetWidth(isAskedTwice: true));

        static double GetWidth(bool isAskedTwice)
        {
            var chart = Create();
            (chart.Legend, chart.Width) = (ChartLegend.Ends, double.NaN);
            using var app = TestApplication.Show(new AsksTwice(chart, isAskedTwice));
            Assert.IsGreaterThan(20, chart.Keys.Items[0].Size.Width);
            return chart.Keys.Items[0].Size.Width;
        }
    }

    private sealed class AsksTwice : Visual
    {
        private readonly bool _asksTwice;

        public AsksTwice(Visual child, bool asksTwice)
        {
            _asksTwice = asksTwice;
            AddChild(child);
        }

        protected override SizeHints OnMeasure(MeasureContext context)
        {
            var hints = context.Measure(Children[0], context.Constraints);
            if (_asksTwice)
            {
                context.Measure(Children[0], new LayoutConstraints(30, double.PositiveInfinity));
            }

            return hints;
        }

        protected override void OnArrange(ArrangeContext context) => context.Arrange(Children[0], context.Bounds);
    }

    /// <summary>The steady state: new points, a pointer that moves and a zoom need no memory.</summary>
    [TestMethod]
    [DoNotParallelize]
    public void NewPointsAndThePointer_AllocateNothing()
    {
        var data = new ChartData(500);
        data.Fill(0, 1, [.. Enumerable.Range(0, 500).Select(static i => 50 + (40 * Math.Sin(i / 9d)))]);
        using var app = Show(new LineChart { Name = "Load", Width = 500, Height = 240, XAxis = new TimeAxis(), Series = { new LineSeries("load", data) { IsFilled = true } } }, out var chart);
        var x = 500;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            data.Add(x, 50 + (40 * Math.Sin(x++ / 9d)));
            app.Advance(TimeSpan.FromMilliseconds(20));
        }));

        // The library for texts remembers each one that it sees for the first time, so these come again and again.
        var step = 0;
        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.MovePointer(new PointF64(120 + (step++ % 4 * 90), 100));
            chart.VisibleRange = ChartRange.Between(x - 300, x - (step % 2 == 0 ? 80 : 200));
            app.Turn();
        }));
    }

    [TestMethod]
    public void WithoutPoints_ItSaysSo()
    {
        var data = new ChartData();
        using var app = Show(new LineChart { Name = "Load", Width = 300, Height = 160, Series = { new LineSeries("load", data) } }, out var chart);
        Assert.AreEqual("No data yet", app.Find(Role.Chart, "Load").Value);
        app.Find(Role.Chart, "Load").Focus();
        app.PressKey(Key.Left);
        app.MovePointer(new PointF64(150, 80));
        Assert.IsNull(chart.CurrentX);

        // One point alone, and then one without a value.
        data.Add(1e9, 5);
        app.Advance(TimeSpan.FromMilliseconds(20));
        Assert.IsTrue(chart.Frame.HasPoints);
        data.Fill([new(1, double.NaN)]);
        app.Advance(TimeSpan.FromMilliseconds(20));
        Assert.AreEqual("1, load \u2014", app.Find(Role.Chart, "Load").Value);
    }

    /// <summary>The values as rows: for somebody who does not see the picture, and for exact numbers.</summary>
    [TestMethod]
    public void TheTable_HasAllValues()
    {
        using var app = Show(Create(), out var chart);
        app.Find(Role.Chart, "Load").Focus();
        app.PressKey(Key.T);
        var table = app.Find(Role.Grid, "Load");
        var rows = table.FindAll(Role.Row);
        Assert.AreEqual("0, steady 40 ms, busy 0 ms", rows[0].Name);
        Assert.AreEqual(new SemanticPosition(1, 11), rows[1].Node.Position);
        Assert.IsFalse(app.Exists(Role.Row, "10, steady 40 ms, busy 60 ms"));

        // The keys go from row to row, and the table follows.
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        Assert.AreEqual(1, chart.CurrentX);
        app.PressKey(Key.End);
        Assert.AreEqual(10, chart.CurrentX);
        app.Find(Role.Row, "10, steady 40 ms, busy 60 ms");
        app.PressKey(Key.PageUp);
        app.PressKey(Key.PageUp);
        app.PressKey(Key.PageUp);
        Assert.AreEqual(0, chart.CurrentX);
        app.Find(Role.Row, "0, steady 40 ms, busy 0 ms").Select();
        app.Find(Role.Grid, "Load").Wheel(0, 1);
        Assert.AreEqual(0, chart.CurrentX);
        Assert.IsFalse(app.Exists(Role.Row, "0, steady 40 ms, busy 0 ms"));

        // A hidden series has no column. The picture shows the same place.
        app.Find(Role.ToggleButton, "steady").Toggle();
        app.Find(Role.Row, "5, busy \u2014").Select();
        app.Find(Role.Grid, "Load").Focus();
        app.PressKey(Key.T);
        Assert.AreEqual("5, busy \u2014", app.Find(Role.Chart, "Load").Value);
    }

    /// <summary>Series with points at other places: each place is a row, and a series without a point there has no value.</summary>
    [TestMethod]
    public void TheTable_JoinsSeriesWithOtherPlaces()
    {
        var (first, second) = (new ChartData([new(0, 1), new(2, 3)]), new ChartData([new(1, 7), new(2, 8), new(9, 9)]));
        using var app = Show(new LineChart { Name = "Load", Width = 400, Height = 300, ShowsTable = true, Series = { new LineSeries("a", first), new LineSeries("b", second) } }, out _);
        CollectionAssert.AreEqual(new[] { "0, a 1", "1, b 7", "2, a 3, b 8", "9, b 9" }, app.Find(Role.Grid, "Load").FindAll(Role.Row).Select(static row => row.Name).ToArray());
        Assert.IsNull(app.Find(Role.Row, "1, b 7").Node.Position);
        second.Add(10, 1);
        app.Advance(TimeSpan.FromMilliseconds(20));
        app.Find(Role.Row, "10, b 1");
    }

    private static LineChart Create()
    {
        var (steady, busy) = (new ChartData(), new ChartData());
        for (var i = 0; i <= 10; i++)
        {
            steady.Add(i, 40);
            busy.Add(i, i == 5 ? double.NaN : i * 6);
        }

        return new LineChart
        {
            Name = "Load",
            Width = 360,
            Height = 200,
            ValueAxis = { Unit = "ms" },
            Limits = { new ChartLimit("Limit", 55) },
            Series = { new LineSeries("steady", steady), new LineSeries("busy", busy) { IsFilled = true } },
        };
    }

    private static TestApplication Show(LineChart create, out LineChart chart)
    {
        chart = create;
        create.HorizontalAlignment = HorizontalAlignment.Start;
        create.VerticalAlignment = VerticalAlignment.Top;
        create.Margin = new InsetsF64(20);
        return TestApplication.Show(create);
    }

    private static PointF64 At(LineChart chart, double x, double value)
    {
        var origin = chart.GetPositionInWindow();
        return new PointF64(origin.X + chart.Frame.GetX(x), origin.Y + chart.Frame.GetY(value));
    }

    private static void Drag(TestApplication app, PointF64 from, PointF64 to)
    {
        app.MovePointer(from);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = to, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = to, Button = PointerButton.Left });

        // Two of them are not a double click.
        app.Advance(TimeSpan.FromSeconds(2));
    }

    private static (double, double) Round((double From, double To) range) => (Math.Round(range.From, 1), Math.Round(range.To, 1));
}
