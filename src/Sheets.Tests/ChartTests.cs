// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;

namespace Sheets.Tests;

/// <summary>Charts that lie on a sheet.</summary>
[TestClass]
public sealed class ChartTests
{
    private const string Numbers = "Month  Rain  Sun\nJan  10  40\nFeb  20  70\nMar  15  110";

    private static SheetsBench OpenWithChart()
    {
        var bench = new SheetsBench(create: () => Books.Create(Numbers).Book);
        bench.App.Run(() => bench.Grid.Selection.Set(Books.Range("A1:C4")));
        Assert.IsTrue(bench.Window.Actions.AddChart.IsEnabled);
        bench.App.Run(() => _ = bench.Window.Actions.AddChart.Execute(bench.Grid));
        bench.App.FinishMotion();
        return bench;
    }

    private static PointF64 FindCorner(SheetsBench bench, bool isEnd)
    {
        var grid = bench.Grid;
        var place = grid.GetBounds(bench.View.Sheet.Charts[0].Place)!.Value;
        var origin = grid.GetPositionInWindow();
        return isEnd ? new PointF64(origin.X + place.Right - 8, origin.Y + place.Bottom - 8) : new PointF64(origin.X + place.Left + 60, origin.Y + place.Top + 18);
    }

    private static BarChart<int> FindBars(SheetsBench bench) => bench.App.FindAll<BarChart<int>>().Select(static node => node.Visual).Single(static chart => chart.Name == "Chart on the sheet");

    private static void Drag(SheetsBench bench, PointF64 from, double x, double y, bool ends = true)
    {
        bench.App.MovePointer(from);
        bench.App.PointerDown();
        bench.App.MovePointer(new PointF64(from.X + (x / 2), from.Y + (y / 2)));
        bench.App.MovePointer(new PointF64(from.X + x, from.Y + y));
        if (ends)
        {
            bench.App.PointerUp();
        }
    }

    [TestMethod]
    public void TheChartOfTheSelection_LiesBesideIt_AndShowsWhatIsThereNow()
    {
        using var bench = OpenWithChart();
        var chart = bench.View.Sheet.Charts.Single();
        Assert.AreEqual(Books.Range("A1:C4"), chart.Data);
        Assert.AreEqual(new CellPosition(0, 3), chart.Place.Start);
        var bars = FindBars(bench);
        Assert.AreEqual("Rain, Sun", string.Join(", ", bars.Series.Select(static one => one.Name)));

        bench.View.Sheet.Write("B1", "Snow");
        bench.App.FinishMotion();
        bars = FindBars(bench);
        Assert.AreEqual("Snow", bars.Series[0].Name);

        // Nobody makes it again for a cell that it does not read.
        bench.View.Sheet.Write("A20", "5");
        bench.App.FinishMotion();
        Assert.AreSame(bars, FindBars(bench));
    }

    [TestMethod]
    public void TheHand_MovesIt_AndMakesItLarger()
    {
        using var bench = OpenWithChart();
        var chart = bench.View.Sheet.Charts.Single();
        var first = chart.Place;
        var (width, height) = (bench.View.Sheet.Columns.DefaultSize, bench.View.Sheet.Rows.DefaultSize);

        // It goes with the hand, and is one step in the end.
        Drag(bench, FindCorner(bench, isEnd: false), width * 2, height * 5, ends: false);
        Assert.AreEqual(first, chart.Place);
        Assert.AreEqual(new CellPosition(5, 5), bench.Grid.Pins.Single().Range.Start);
        bench.App.PointerUp();
        Assert.AreEqual(new CellRange(5, 5, first.RowCount, first.ColumnCount), chart.Place);

        Drag(bench, FindCorner(bench, isEnd: true), width, height * 2);
        Assert.AreEqual(new CellRange(5, 5, first.RowCount + 2, first.ColumnCount + 1), chart.Place);

        // It never gets so small that nobody sees its numbers.
        Drag(bench, FindCorner(bench, isEnd: true), -2_000, -2_000);
        Assert.AreEqual(new CellRange(5, 5, 5, 2), chart.Place);
        for (var i = 0; i < 3; i++)
        {
            bench.App.PressKey(Key.Z, KeyModifiers.Control);
        }

        Assert.AreEqual(first, chart.Place);
        Assert.AreEqual(first, bench.Grid.Pins.Single().Range);
    }

    [TestMethod]
    public void Lines_ComeAndGo_AndItFollows()
    {
        using var bench = OpenWithChart();
        var (sheet, chart) = (bench.View.Sheet, bench.View.Sheet.Charts.Single());
        var place = chart.Place;
        bench.App.Run(() =>
        {
            using var edit = bench.Book.Edit("Insert");
            Assert.IsNull(edit.InsertLines(sheet, isRow: true, 2, 3));
            Assert.IsNull(edit.InsertLines(sheet, isRow: false, 0, 1));
            edit.Commit();
        });
        Assert.AreEqual(Books.Range("B1:D7"), chart.Data);
        Assert.AreEqual(new CellRange(0, place.Column + 1, place.RowCount + 3, place.ColumnCount), chart.Place);
        Assert.AreEqual(chart.Place, bench.Grid.Pins.Single().Range);

        // Without its numbers there is no chart, and a step back brings both.
        bench.App.Run(() => bench.Grid.Selection.Set(CellRange.Columns(0, 4)));
        bench.App.Run(() => _ = bench.Window.Actions.RemoveColumns.Execute(bench.Grid));
        Assert.AreEqual(0, sheet.Charts.Count);
        Assert.AreEqual(0, bench.Grid.Pins.Count);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreSame(chart, sheet.Charts.Single());
        Assert.AreEqual(Books.Range("B1:D7"), chart.Data);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual((Books.Range("A1:C4"), place), (chart.Data, chart.Place));
        Assert.AreEqual(place, bench.Grid.Pins.Single().Range);
        Assert.IsNotNull(bench.App.Find(Role.Chart, "Chart on the sheet"));
    }

    [TestMethod]
    public void ItsMenu_TakesItAway_AndAStepBackBringsIt()
    {
        using var bench = OpenWithChart();
        bench.App.Find(Role.Button, "More about the chart").Press();
        bench.App.FinishMotion();
        bench.App.Find(Role.MenuItem, "Remove the chart").Press();
        bench.App.FinishMotion();
        Assert.AreEqual(0, bench.View.Sheet.Charts.Count);
        Assert.AreEqual(0, bench.Grid.Pins.Count);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(1, bench.Grid.Pins.Count);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(0, bench.View.Sheet.Charts.Count);
    }

    [TestMethod]
    public void AnotherSheet_HasItsOwn()
    {
        using var bench = OpenWithChart();
        var first = bench.View.Sheet;
        bench.App.Run(bench.View.AddSheet);
        Assert.AreEqual(0, bench.Grid.Pins.Count);
        bench.App.Run(() => bench.View.Show(first));
        bench.App.FinishMotion();
        Assert.IsNotNull(bench.App.Find(Role.Chart, "Chart on the sheet"));
    }

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    public void TheWeather_HasOneOfItsDays(string theme)
    {
        using var bench = new SheetsBench(theme: theme == "Aubade" ? Theme.Aubade : Theme.Nocturne);
        bench.App.Run(() => bench.View.GoTo(bench.Book.Sheets[2], Books.Range("J19")));
        bench.App.MovePointer(new PointF64(2, 400));
        bench.App.FinishMotion();
        bench.App.Verify(theme);
    }
}
