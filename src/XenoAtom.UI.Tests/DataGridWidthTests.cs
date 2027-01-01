// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>When a column by content gets wider, and what stays in its place then.</summary>
[TestClass]
public sealed class DataGridWidthTests
{
    private const string Long = "A text that is much longer than all others";

    [TestMethod]
    public void TheAppShowsAnItemFarAway_AndItsCellsHaveRoom()
    {
        var items = Items(1_000);
        items[500] = items[500] with { Text = Long };
        var grid = Create(items);
        using var app = Show(grid);
        var before = Width(app, "Text");
        grid.ScrollTo(500, Motion.None);
        app.Turn();
        app.Turn();
        Assert.IsGreaterThan(before, Width(app, "Text"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AScrollOfTheUser_ChangesNoWidth(bool withKeys)
    {
        var items = Items(1_000);
        items[30] = items[30] with { Text = Long };
        var grid = Create(items);
        using var app = Show(grid);
        var before = Width(app, "Text");
        if (withKeys)
        {
            app.Run(() => grid.Focus());
            for (var i = 0; i < 32; i++)
            {
                app.PressKey(Key.Down, KeyModifiers.None);
            }
        }
        else
        {
            for (var i = 0; i < 400 && !IsLongInView(app); i++)
            {
                app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(100, 150), Scroll = new ScrollDelta(0, 1) });
                app.FinishMotion();
            }
        }

        app.Turn();
        app.Turn();
        Assert.IsTrue(IsLongInView(app));
        Assert.IsTrue(app.FindAll(Role.Row).Count > 3);
        Assert.AreEqual(before, Width(app, "Text"), "The columns would jump under the eyes of who scrolls.");

        // Who wants to see it all says so.
        grid.Fit(grid.Columns[1]);
        app.Turn();
        app.Turn();
        Assert.IsGreaterThan(before, Width(app, "Text"));
    }

    [TestMethod]
    public void AColumnThatIsNewInView_HasRoomForAllCellsInView()
    {
        var items = Items(1_000);
        items[505] = items[505] with { Text = Long };
        var grid = Create(items, columns: 100);
        grid.Columns.Add(new TextColumn<Item>("Last", static item => item.Text));
        using var app = Show(grid);
        grid.ScrollTo(505, Motion.None);
        app.Turn();

        // No cell of it was there before, and the long one is not the first.
        grid.ScrollPart.ScrollTo(new PointF64(1e9, grid.ScrollPart.Offset.Y), Motion.None);
        app.Turn();
        app.Turn();
        Assert.IsGreaterThan(200, Width(app, "Last"));
    }

    [TestMethod]
    public void AScrollAndAFitInOneTurn_MeasureWhatIsInViewThen()
    {
        var items = Items(1_000);
        items[500] = items[500] with { Text = Long };
        var grid = Create(items);
        using var app = Show(grid);
        app.Run(() =>
        {
            grid.ScrollTo(500, Motion.None);
            grid.Fit(grid.Columns[1]);
        });
        app.Turn();
        Assert.IsGreaterThan(200, Width(app, "Text"));
        Assert.ThrowsExactly<ArgumentException>(() => grid.Fit(new TextColumn<Item>("Other", static item => item.Text)));
    }

    [TestMethod]
    [DataRow("Value")]
    [DataRow("Insert")]
    [DataRow("After a scroll")]
    public void AnItemThatIsNew_MakesItsColumnWider(string what)
    {
        var items = Items(1_000);
        var grid = Create(items);
        using var app = Show(grid);
        var index = 1;
        if (what == "After a scroll")
        {
            grid.ScrollTo(300, Motion.None);
            app.Turn();
            app.Turn();
            index = 301;
        }

        var before = Width(app, "Text");
        app.Run(() =>
        {
            if (what == "Value")
            {
                items[index] = items[index] with { Text = Long };
            }
            else
            {
                items.Insert(index, new Item(-1, Long));
            }
        });
        app.Turn();
        Assert.IsGreaterThan(before, Width(app, "Text"));
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void AColumnBeforeTheViewport_GetsWider_AndNothingMoves(FlowDirection direction)
    {
        var items = Items(50);
        var grid = Create(items, columns: 30);
        using var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 300, FlowDirection = direction, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        app.Turn();
        grid.ScrollPart.ScrollTo(new PointF64(700, 40), Motion.None);
        app.Turn();
        var (title, offset) = (app.Find(Role.ColumnHeader, "C9").Bounds, grid.ScrollPart.Offset);
        app.Run(() => grid.Columns[1].Width = Track.Fixed(333));
        Assert.AreEqual(title, app.Find(Role.ColumnHeader, "C9").Bounds);
        Assert.IsGreaterThan(offset.X, grid.ScrollPart.Offset.X);
        Assert.AreEqual(offset.Y, grid.ScrollPart.Offset.Y);

        var target = grid.ScrollPart.Offset.X;
        app.Run(() => grid.Columns[1].Width = Track.Fixed(433));
        Assert.AreEqual(target + 100, grid.ScrollPart.Offset.X);
        Assert.AreEqual(title, app.Find(Role.ColumnHeader, "C9").Bounds);

        // One in view that gets wider moves those after it.
        app.Run(() => grid.Columns[12].Width = Track.Fixed(200));
        Assert.AreEqual(title, app.Find(Role.ColumnHeader, "C9").Bounds);
    }

    [TestMethod]
    public void WhereNoColumnIsYet_TheLastOnesStayInView()
    {
        var grid = Create(Items(1_000), columns: 300);
        grid.FrozenColumns = 1;
        using var app = Show(grid);
        var viewer = grid.ScrollPart;
        viewer.ScrollTo(new PointF64(8_000, 2_000), Motion.None);
        app.Turn();
        var (made, rows, viewport) = (viewer.MadeColumns, viewer.MadeRows, viewer.Viewport.Size);
        Assert.IsTrue(made.Start is > 7_000 and < 8_000 && made.End > 8_000 + viewport.Width && made.End < 10_000, made.ToString());

        // The hand is there before the app has made anything.
        Assert.AreEqual(viewer.Offset, ScrollPlaces.ShowMade(viewer.Offset, rows, made, viewport));
        Assert.AreEqual(new PointF64(made.End - viewport.Width, 2_000), ScrollPlaces.ShowMade(new PointF64(15_000, 2_000), rows, made, viewport));
        Assert.AreEqual(new PointF64(made.Start, rows.Start), ScrollPlaces.ShowMade(new PointF64(100, 100), rows, made, viewport));

        // At both ends nothing is missing.
        viewer.ScrollTo(new PointF64(0, 0), Motion.None);
        app.Turn();
        Assert.AreEqual(0, viewer.MadeColumns.Start);
        viewer.ScrollTo(new PointF64(1e9, 0), Motion.None);
        app.Turn();
        Assert.AreEqual(double.PositiveInfinity, viewer.MadeColumns.End);
    }

    [TestMethod]
    public void TitlesThatAreUsedAgain_BelongToTheirColumn()
    {
        var grid = Create(Items(100), columns: 300);
        using var app = Show(grid);
        for (var x = 0; x < 20_000; x += 3_000)
        {
            grid.ScrollPart.ScrollTo(new PointF64(x, 0), Motion.None);
            app.Turn();
        }

        // The title sorts by the column that it shows, and its edge belongs to this one.
        var title = app.FindAll(Role.ColumnHeader).First(static title => title.Bounds.Left > 150 && title.Bounds.Right < 500);
        var name = title.Name;
        title.Click();
        Assert.AreEqual(name, grid.Sorts.Single().Column!.Name);
        app.PressKey(Key.Home, KeyModifiers.None);

        // The order of the children is the one of the columns, for Tab and for a screen reader.
        var names = app.FindAll(Role.ColumnHeader).Select(static title => int.Parse(title.Name![1..], CultureInfo.InvariantCulture)).ToArray();
        CollectionAssert.AreEqual(names.Order().ToArray(), names);

        // Nothing is left of what is scrolled away.
        Assert.IsLessThanOrEqualTo(30, names.Length);
    }

    private static bool IsLongInView(TestApplication app) => app.FindAll(Role.Row).Any(static row => row.Name?.Contains(Long, StringComparison.Ordinal) == true);

    private static double Width(TestApplication app, string name) => app.Find(Role.ColumnHeader, name).Bounds.Width;

    private static BindableList<Item> Items(int count) => new(Enumerable.Range(0, count).Select(static i => new Item(i, $"Text {i % 10}")));

    private static TestApplication Show(Visual content)
    {
        var app = new TestApplication(() => new Window("Test") { Width = 600, Height = 300, Content = content }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        app.Turn();
        return app;
    }

    private static DataGrid<Item, int> Create(BindableList<Item> items, int columns = 0)
    {
        var grid = new DataGrid<Item, int>(items, static item => item.Key)
        {
            Columns =
            {
                new NumberColumn<Item, int>("Key", static item => item.Key) { Width = Track.Fixed(60) },
                new TextColumn<Item>("Text", static item => item.Text),
            },
        };
        grid.Columns.AddRange(Enumerable.Range(0, columns).Select(static i => new NumberColumn<Item, int>($"C{i}", item => item.Key + i) { Width = Track.Fixed(70) }));
        return grid;
    }

    private sealed record Item(int Key, string Text);
}
