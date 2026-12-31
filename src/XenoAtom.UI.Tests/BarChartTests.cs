// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a person does with a <see cref="BarChart{T}"/>, and what it shows.</summary>
[TestClass]
public sealed class BarChartTests
{
    private static readonly StateSheetOptions s_sheet = new()
    {
        States =
        [
            ControlState.Normal,
            new("Item", static (app, _) => { app.Find<BarChart>().Visual.CurrentIndex = 1; }),
            new("Stacked", static (app, _) => { app.Find<BarChart>().Visual.IsStacked = true; }),
            new("Values", static (app, _) => { app.Find<BarChart>().Visual.Values = BarValues.Bars; }),
            new("Patterns", static (app, _) => { app.Find<BarChart>().Visual.HasPatterns = true; }),
            new("Hidden", static (app, _) => { app.Find<BarChart>().Visual.GetSeries(0).IsShown = false; }),
            new("Table", static (app, _) => { var chart = app.Find<BarChart>().Visual; (chart.ShowsTable, chart.CurrentIndex) = (true, 2); chart.Focus(); }),
            ControlState.Focused,
            ControlState.Disabled,
        ],
    };

    private sealed record Row(string Name, double Used, double Kept, double Lost);

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public void BarChart_KeepsTheContract(bool isHorizontal, bool isStacked) => ControlContract.Verify(
        () => Create(isHorizontal, isStacked),
        new ContractOptions { Change = static chart => ((BarChart)chart).CurrentIndex = ((BarChart)chart).CurrentIndex is 1 ? 2 : 1 });

    /// <summary>One series, whose values stand at the bars, with more items than room; and a table.</summary>
    [TestMethod]
    public void AChartThatScrolls_AndATable_KeepTheContract()
    {
        ControlContract.Verify(static () => CreateMany(true), new ContractOptions { Change = static chart => ((BarChart)chart).Scroll = ((BarChart)chart).Scroll is 2 ? 3 : 2 });
        ControlContract.Verify(
            static () =>
            {
                var chart = Create(true, false);
                chart.ShowsTable = true;
                return chart;
            },
            new ContractOptions { Change = static chart => ((BarChart)chart).CurrentIndex = ((BarChart)chart).CurrentIndex is 2 ? 3 : 2 });
    }

    [TestMethod]
    [DataRow("Upwards", false)]
    [DataRow("Sideways", true)]
    public void BarChart_LooksLikeTimbre(string name, bool isHorizontal) => StateSheet.Capture(() => Create(isHorizontal, false), s_sheet).Verify(name);

    /// <summary>The length of a bar is its value: one that is twice as large is twice as long, in all ways to show them.</summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ABar_IsAsLongAsItsValue(bool isHorizontal, bool isRightToLeft)
    {
        BindableList<Row> rows = [new("one", 10, 0, 0), new("two", 20, 0, 0), new("less", -10, 0, 0), new("nothing", 0, 0, 0), new("unknown", double.NaN, 0, 0)];
        var chart = new BarChart<Row>(rows, static row => row.Name) { Name = "Load", Width = 400, Height = 200, IsHorizontal = isHorizontal, Series = { new BarSeries<Row>("used", static row => row.Used) } };
        using var app = TestApplication.Show(chart.FlowDirection(isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight));
        var (one, two, less) = (Get(0), Get(1), Get(2));
        Assert.AreEqual(2 * GetLength(one), GetLength(two), 1.01);
        Assert.AreEqual(GetLength(one), GetLength(less), 1.01);
        Assert.AreEqual(isHorizontal ? isRightToLeft ? BarSide.Left : BarSide.Right : BarSide.Top, two.End);
        Assert.AreEqual(isHorizontal ? isRightToLeft ? BarSide.Right : BarSide.Left : BarSide.Bottom, less.End);
        Assert.IsFalse(chart.Frame.TryGetBar(3, 0, out _));
        Assert.IsFalse(chart.Frame.TryGetBar(4, 0, out _));
        Assert.AreEqual("unknown, used \u2014", chart.GetRowText(4));

        BarPlace Get(int item)
        {
            Assert.IsTrue(chart.Frame.TryGetBar(item, 0, out var bar));
            return bar;
        }

        double GetLength(BarPlace bar) => isHorizontal ? bar.Place.Width : bar.Place.Height;
    }

    [TestMethod]
    public void BarsOnEachOther_AreAsLongAsTheirSum()
    {
        using var app = Show(Create(true, true), out var chart);
        Assert.IsTrue(chart.Frame.TryGetBar(0, 0, out var first));
        Assert.IsTrue(chart.Frame.TryGetBar(0, 1, out var second));
        Assert.IsTrue(chart.Frame.TryGetBar(0, 2, out var third));
        Assert.IsFalse(first.IsLast);
        Assert.IsTrue(third.IsLast);
        Assert.AreEqual(first.Place.Right + 2, second.Place.Left);
        Assert.AreEqual(chart.Frame.GetPlace(40 + 25 + 10), third.Place.Right, .51);

        // Those below zero are a stack of their own.
        Assert.IsTrue(chart.Frame.TryGetBar(3, 2, out var below));
        Assert.AreEqual(BarSide.Left, below.End);
        Assert.AreEqual(chart.Frame.GetPlace(0), below.Place.Right, .51);

        // A hidden one leaves no gap.
        chart.Series[1].IsShown = false;
        app.Turn();
        Assert.IsTrue(chart.Frame.TryGetBar(0, 2, out third));
        Assert.AreEqual(chart.Frame.GetPlace(40 + 10), third.Place.Right, .51);
    }

    /// <summary>A length is only right when it begins at zero, whatever the app says.</summary>
    [TestMethod]
    public void TheAxis_AlwaysHasZero()
    {
        var chart = Create(false, false);
        (chart.ValueAxis.Minimum, chart.ValueAxis.Maximum) = (20, 30);
        using var app = Show(chart, out _);
        Assert.AreEqual((0d, 30d), chart.Frame.Values);

        // The one that goes on beyond the end is cut, and not round there.
        Assert.IsTrue(chart.Frame.TryGetBar(0, 0, out var bar));
        Assert.IsFalse(bar.IsLast);
        Assert.AreEqual(chart.Frame.Inner.Top, bar.Place.Top, .51);
    }

    [TestMethod]
    public void ThePointer_ShowsTheItemAndTheSeries()
    {
        using var app = Show(Create(false, false), out var chart);
        Assert.IsTrue(chart.Frame.TryGetBar(1, 2, out var bar));
        var origin = chart.GetPositionInWindow();
        app.MovePointer(new PointF64(bar.Place.Center.X + origin.X, bar.Place.Center.Y + origin.Y));
        Assert.AreEqual(1, chart.CurrentIndex);
        Assert.AreEqual("beta, lost 8 GB", app.Find(Role.Chart, "Load").Value);

        // Between two groups the item is meant, with all its values.
        var band = chart.Frame.GetBand(1);
        app.MovePointer(new PointF64(band.Left + 1 + origin.X, band.Top + 2 + origin.Y));
        Assert.AreEqual("beta, used 30 GB, kept 18 GB, lost 8 GB", app.Find(Role.Chart, "Load").Value);
        app.MovePointer(new PointF64(1, 1));
        Assert.IsNull(chart.CurrentIndex);

        // Nobody looks at an item, so the one with the largest sum is told.
        Assert.AreEqual("alpha, used 40 GB, kept 25 GB, lost 10 GB", app.Find(Role.Chart, "Load").Value);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void Keys_GoFromItemToItem(bool isHorizontal, bool isRightToLeft)
    {
        using var app = Show(Create(isHorizontal, false).FlowDirection(isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight), out var chart);
        var (next, previous, other) = isHorizontal ? (Key.Down, Key.Up, Key.Right) : isRightToLeft ? (Key.Left, Key.Right, Key.Down) : (Key.Right, Key.Left, Key.Down);
        var node = app.Find(Role.Chart, "Load");
        node.Focus();
        app.PressKey(next);
        Assert.AreEqual(0, chart.CurrentIndex);
        app.PressKey(next);
        app.PressKey(next);
        app.PressKey(previous);
        Assert.AreEqual(1, chart.CurrentIndex);
        app.PressKey(other);
        app.PressKey(other);
        Assert.AreEqual("beta, kept 18 GB", node.Value);
        app.PressKey(Key.End);
        Assert.AreEqual(3, chart.CurrentIndex);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, chart.CurrentIndex);
        app.PressKey(Key.Escape);
        Assert.IsNull(chart.CurrentIndex);
        Assert.AreEqual(-1, chart.CurrentSeries);
    }

    /// <summary>The names, the numbers and the lines beside the bars can leave less than one pixel for all bars.</summary>
    [TestMethod]
    public void Keys_WorkWithoutRoomForABar()
    {
        using var app = Show(Create(isHorizontal: true, isStacked: false), out var chart);
        app.SetScale(1.75);
        app.Find(Role.Chart, "Load").Focus();
        var least = double.MaxValue;
        for (var size = 20.0; size < 220; size += .5)
        {
            app.Run(() => chart.Height = size);
            least = Math.Min(least, chart.Frame.Seen);
            app.PressKey(Key.End);
            app.PressKey(Key.Left);
            app.PressKey(Key.Down);
            app.PressKey(Key.Home);
        }

        Assert.IsLessThan(1, least);
    }

    /// <summary>Not all items have room. A wheel, a drag and the keys move them, and the current one is always seen.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void MoreItemsThanRoom_Move(bool isHorizontal)
    {
        using var app = Show(CreateMany(isHorizontal), out var chart);
        Assert.IsTrue(chart.Frame.CanScroll);
        var node = app.Find(Role.Chart, "Many");
        node.Wheel(0, 1);
        Assert.AreEqual(3, chart.Frame.Scroll);
        node.Wheel(0, -9);
        Assert.AreEqual(0, chart.Frame.Scroll);

        var from = new PointF64(node.Bounds.Width / 2, node.Bounds.Height / 2);
        node.DragTo(isHorizontal ? new PointF64(from.X, from.Y - 40) : new PointF64(from.X - 40, from.Y));
        Assert.AreEqual(40 / chart.Frame.Band, chart.Frame.Scroll, 1e-6);

        node.Focus();
        app.PressKey(Key.End);
        Assert.AreEqual(199, chart.CurrentIndex);
        Assert.AreEqual(chart.Frame.MaxScroll, chart.Frame.Scroll, 1e-9);
        app.PressKey(Key.Home);
        Assert.AreEqual(0, chart.Frame.Scroll);

        // With fewer items than were seen, the last ones are seen.
        app.PressKey(Key.End);
        chart.Items.RemoveRange(20, 180);
        app.Turn();
        Assert.IsNull(chart.CurrentRow);
        Assert.AreEqual(chart.Frame.MaxScroll, chart.Frame.Scroll, 1e-9);
    }

    /// <summary>In a chart that is squeezed to nothing not even one item has room. Its beginning is at the start then.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithoutRoomForOneItem_KeysGoFromStartToStart(bool isHorizontal)
    {
        using var app = Show(CreateMany(isHorizontal), out var chart);
        app.SetScale(1.25);
        (chart.Width, chart.Height) = (8, 8);
        app.Turn();
        Assert.IsLessThan(1, chart.Frame.Seen);
        app.Find(Role.Chart, "Many").Focus();
        app.PressKey(Key.Home);
        app.PressKey(isHorizontal ? Key.Down : Key.Right);
        Assert.AreEqual((1, 1d), (chart.CurrentIndex, chart.Frame.Scroll));
        app.PressKey(Key.End);
        Assert.AreEqual((199, 199d), (chart.CurrentIndex, Math.Floor(chart.Frame.Scroll)));
        app.PressKey(Key.Home);
        Assert.AreEqual((0, 0d), (chart.CurrentIndex, chart.Frame.Scroll));
    }

    /// <summary>A fast wheel sends several steps before the next frame. Each one goes on from the one before.</summary>
    [TestMethod]
    public void StepsBeforeTheNextFrame_AllCount()
    {
        using var app = Show(CreateMany(true), out var chart);
        var place = app.Find(Role.Chart, "Many").Bounds.Center;
        app.MovePointer(place);
        for (var i = 0; i < 3; i++)
        {
            app.Platform.Send(app.Platform.Windows[0], new InputEvent { Kind = InputEventKind.PointerScrolled, Position = place, Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel } });
        }

        app.Turn();
        Assert.AreEqual(9, chart.Frame.Scroll);
    }

    /// <summary>At the end the page around it goes on.</summary>
    [TestMethod]
    public void AWheelAtTheEnd_ScrollsThePage()
    {
        var chart = CreateMany(true);
        var body = new ScrollViewer(new VStack(chart, new TextBlock("After") { Height = 900 })) { Height = 300 };
        using var app = TestApplication.Show(body);
        app.Find(Role.Chart, "Many").Focus();
        app.PressKey(Key.End);
        app.Find(Role.Chart, "Many").Wheel(0, 1);
        app.FinishMotion();
        Assert.IsGreaterThan(0, body.Offset.Y);
    }

    /// <summary>One value for each item needs no axis, as long as all of them have room.</summary>
    [TestMethod]
    public void OneSeries_HasItsValuesAtTheBars()
    {
        var chart = Create(false, false);
        chart.Series[1].IsShown = chart.Series[2].IsShown = false;
        chart.Width = 480;
        using var app = Show(chart, out _);
        Assert.IsTrue(chart.Frame.HasLabels);
        Assert.AreEqual(4, chart.Frame.Labels.Length);
        Assert.AreEqual(0, chart.Frame.Marks.Length);
        Assert.IsTrue(chart.Frame.TellsAll);

        chart.Width = 60;
        app.Turn();
        Assert.IsFalse(chart.Frame.HasLabels);
        Assert.IsGreaterThan(1, chart.Frame.Marks.Length);
    }

    /// <summary>No label lies over another one, at each size, in each language and with each size of the texts.</summary>
    [TestMethod]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public void Labels_NeverOverlap(bool isHorizontal, bool isStacked)
    {
        var chart = Create(isHorizontal, isStacked);
        chart.Limits.Add(new ChartLimit("Another limit that is near", 31));
        using var app = Show(chart, out _);
        foreach (var values in Enum.GetValues<BarValues>())
        {
            for (var width = 130; width < 700; width += 31)
            {
                (chart.Values, chart.Width, chart.Height) = (values, width, 120 + (width % 170));
                app.Turn();
                Verify(chart.Frame.Names, width);
                Verify(chart.Frame.Marks, width);
                Verify(chart.Frame.Labels, width);
                if (isHorizontal)
                {
                    Verify(chart.Frame.Limits, width);
                }
            }
        }

        void Verify(ReadOnlySpan<ChartMark> marks, int width)
        {
            for (var i = 0; i < marks.Length; i++)
            {
                var place = Get(marks[i]);
                Assert.IsTrue(place.Left >= -1 && place.Right <= width + 1, $"{place} in {width}");
                for (var j = 0; j < i; j++)
                {
                    var other = Get(marks[j]);
                    Assert.IsFalse(place.Left < other.Right - 1 && other.Left < place.Right - 1 && place.Top < other.Bottom - 3 && other.Top < place.Bottom - 3, $"{place} and {other} in {width}, {chart.Values}");
                }
            }
        }

        RectF64 Get(ChartMark mark) => RectF64.FromSize(mark.Left, mark.Top, chart.Texts[mark.Text].Width, chart.Texts[mark.Text].Height);
    }

    [TestMethod]
    public void ATable_HasAllItems()
    {
        using var app = Show(Create(true, false), out var chart);
        app.Find(Role.Chart, "Load").Focus();
        app.PressKey(Key.T);
        Assert.AreEqual(4, app.Find(Role.Grid, "Load").Node.ItemCount);
        Assert.AreEqual("alpha, used 40 GB, kept 25 GB, lost 10 GB", app.FindAll(Role.Row)[0].Name);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        Assert.AreEqual(1, chart.CurrentIndex);
        app.PressKey(Key.T);
        Assert.IsFalse(app.Exists(Role.Grid, "Load"));
    }

    /// <summary>A value of the app that changes is there in the next frame.</summary>
    [TestMethod]
    public void AValueThatChanges_MovesItsBar()
    {
        var used = new State<double>(10);
        var chart = new BarChart<string>(["one", "two"], static name => name) { Name = "Load", Width = 300, Height = 160, Series = { new BarSeries<string>("used", name => name == "one" ? used.Value : 40) } };
        using var app = Show(chart, out _);
        Assert.IsTrue(chart.Frame.TryGetBar(0, 0, out var before));
        used.Value = 20;
        app.Turn();
        Assert.IsTrue(chart.Frame.TryGetBar(0, 0, out var after));
        Assert.AreEqual(2 * before.Place.Height, after.Place.Height, 1.01);
        Assert.AreEqual("two, used 40", app.Find(Role.Chart, "Load").Value);
        used.Value = 80;
        app.Turn();
        Assert.AreEqual("one, used 80", app.Find(Role.Chart, "Load").Value);
    }

    /// <summary>A million bars would be no picture. Ten thousand are, and only those that are seen are drawn.</summary>
    [TestMethod]
    public void NoItemsAndMany_ArePossible()
    {
        var chart = new BarChart<Row>([], static row => row.Name) { Name = "Load", Width = 300, Height = 160, Series = { new BarSeries<Row>("used", static row => row.Used) } };
        using var app = Show(chart, out _);
        Assert.AreEqual("No data yet", app.Find(Role.Chart, "Load").Value);
        app.Find(Role.Chart, "Load").Focus();
        app.PressKey(Key.Right);
        app.PressKey(Key.T);
        app.PressKey(Key.Down);
        app.PressKey(Key.T);
        chart.Items.AddRange(Enumerable.Range(0, 10_000).Select(static i => new Row($"{i}", i, 0, 0)));
        app.Turn();
        Assert.IsLessThan(80, chart.Frame.End - chart.Frame.First);
        Assert.AreEqual("9999, used 9,999", app.Find(Role.Chart, "Load").Value);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnInfiniteValue_IsNone(bool isStacked)
    {
        BindableList<Row> rows = [new("one", 10, 5, 0), new("two", double.PositiveInfinity, double.NegativeInfinity, 0)];
        using var app = Show(CreateValues(rows, false, isStacked), out var chart);
        chart.CurrentIndex = 1;
        app.Turn();
        Assert.AreEqual("two, used \u2014, kept \u2014", app.Find(Role.Chart, "Load").Value);
        CollectionAssert.AreEquivalent(isStacked ? new[] { 15, double.NaN } : new[] { 10, 5, double.NaN, double.NaN }, chart.Frame.Labels.ToArray().Select(static label => label.Value).ToArray());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ABarBeyondTheAxis_IsNotThere(bool isHorizontal)
    {
        BindableList<Row> rows = [new("one", 100, 40, 0), new("less", -20, 10, 0)];
        var chart = CreateValues(rows, isHorizontal, isStacked: true);
        (chart.ValueAxis.Minimum, chart.ValueAxis.Maximum) = (0, 100);
        using var app = Show(chart, out _);
        Assert.IsTrue(chart.Frame.TryGetBar(0, 0, out _));
        Assert.IsFalse(chart.Frame.TryGetBar(0, 1, out _), "It begins where the axis ends.");
        Assert.IsFalse(chart.Frame.TryGetBar(1, 0, out _), "It ends where the axis begins.");
        Assert.IsTrue(chart.Frame.TryGetBar(1, 1, out _));
    }

    [TestMethod]
    public void TheLargest_IsOneWithAValue()
    {
        BindableList<Row> rows = [new("none", double.NaN, double.NaN, 0), new("five", -5, double.NaN, 0), new("one", -1, double.NaN, 0)];
        using var app = Show(CreateValues(rows, false, isStacked: true), out _);
        Assert.StartsWith("one, ", app.Find(Role.Chart, "Load").Value!);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheLargest_HasTheLargestSum(bool isStacked)
    {
        BindableList<Row> rows = [new("six", -3, -3, 0), new("five", -4, -1, 0)];
        using var app = Show(CreateValues(rows, false, isStacked), out _);
        Assert.StartsWith("five, ", app.Find(Role.Chart, "Load").Value!);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void AZeroBesideNegativeValues_StandsInTheChart(bool isHorizontal, bool isRightToLeft)
    {
        BindableList<Row> rows = [new("less", -50, 0, 0), new("zero", 0, 0, 0), new("none", double.NaN, 0, 0)];
        var chart = CreateValues(rows, isHorizontal, isStacked: false);
        chart.Series.Remove(chart.Series[1]);
        using var app = Show((BarChart<Row>)chart.FlowDirection(isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight), out _);
        Assert.AreEqual(3, chart.Frame.Labels.Length);
        foreach (var label in chart.Frame.Labels)
        {
            Assert.IsTrue(label.Left >= 0 && label.Left + chart.Texts[label.Text].Width <= chart.Size.Width && label.Top >= 0, $"{label.Value} is at {label.Left}, {label.Top}.");
            Assert.IsTrue(isHorizontal || label.Top >= chart.Frame.Plot.Top - 1, $"{label.Value} is at {label.Top}.");
        }
    }

    [TestMethod]
    public void ATableThatIsClosed_IsGone()
    {
        using var app = Show(Create(true, false), out var chart);
        chart.ShowsTable = true;
        app.Turn();
        Assert.IsNotNull(chart.Table);
        chart.ShowsTable = false;
        app.Turn();
        Assert.IsNull(chart.Table);
    }

    private static BarChart<Row> CreateValues(BindableList<Row> rows, bool isHorizontal, bool isStacked) => new(rows, static row => row.Name)
    {
        Name = "Load",
        Width = 400,
        Height = 200,
        IsHorizontal = isHorizontal,
        IsStacked = isStacked,
        Values = BarValues.Bars,
        Series = { new BarSeries<Row>("used", static row => row.Used), new BarSeries<Row>("kept", static row => row.Kept) },
    };

    private static TestApplication Show(BarChart<Row> create, out BarChart<Row> chart)
    {
        chart = create;
        return TestApplication.Show(create);
    }

    private static TestApplication Show(BarChart<string> create, out BarChart<string> chart)
    {
        chart = create;
        return TestApplication.Show(create);
    }

    private static BarChart<Row> CreateMany(bool isHorizontal) => new([.. Enumerable.Range(0, 200).Select(static i => new Row($"Item {i}", 20 + (i * 7 % 50), 0, 0))], static row => row.Name)
    {
        Name = "Many",
        Width = 360,
        Height = 200,
        IsHorizontal = isHorizontal,
        Series = { new BarSeries<Row>("used", static row => row.Used) },
    };

    private static BarChart<Row> Create(bool isHorizontal, bool isStacked) => new([new("alpha", 40, 25, 10), new("beta", 30, 18, 8), new("gamma and more", 12, 0, 21), new("delta", 22, double.NaN, -14)], static row => row.Name)
    {
        Name = "Load",
        Width = 360,
        Height = 200,
        IsHorizontal = isHorizontal,
        IsStacked = isStacked,
        ValueAxis = { Unit = "GB" },
        Limits = { new ChartLimit("Limit", 35) },
        Series =
        {
            new BarSeries<Row>("used", static row => row.Used),
            new BarSeries<Row>("kept", static row => row.Kept),
            new BarSeries<Row>("lost", static row => row.Lost),
        },
    };
}
