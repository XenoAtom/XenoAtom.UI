// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a grid can have around its cells: columns that stay at the end, colors behind rows, titles above several columns, and totals.</summary>
[TestClass]
public sealed class DataGridPartsTests
{
    private const double Width = 400;

    private sealed record Month(string Name, double Rent, double Food, double Trips, double Books)
    {
        public double Sum => Rent + Food + Trips + Books;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ColumnsAtTheEnd_StayWhileTheOthersAreScrolled(bool isRightToLeft)
    {
        var (grid, _) = Create();
        (grid.FrozenColumns, grid.FrozenColumnsAtEnd) = (1, 1);
        grid.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        using var app = Show(grid);
        var (name, sum, rent) = (Title(app, "Month"), Title(app, "Sum"), Title(app, "Rent"));

        // It ends where the rows end, and the cell is below its title.
        var rows = app.Find(Role.Row, static node => node.Name?.StartsWith("January", StringComparison.Ordinal) == true).Bounds;
        Assert.AreEqual(isRightToLeft ? rows.Left : rows.Right, isRightToLeft ? sum.Left : sum.Right, .01);
        Assert.AreEqual(sum.Left, Cell(grid, 0, "Sum").Left, .01);
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(10_000, 0), Motion.None));
        app.Turn();
        var by = grid.ScrollPart.Offset.X;
        Assert.AreEqual((120 * 6) - rows.Width, by, 1);
        Assert.AreEqual(name, Title(app, "Month"));
        Assert.AreEqual(sum, Title(app, "Sum"));
        Assert.AreEqual(rent.Left + (isRightToLeft ? by : -by), Title(app, "Rent").Left, .01);

        // The last one that is scrolled is right beside it now.
        var books = Title(app, "Books");
        Assert.AreEqual(isRightToLeft ? sum.Right : sum.Left, isRightToLeft ? books.Left : books.Right, .01);
    }

    [TestMethod]
    public void Keys_GoThroughAllColumns()
    {
        var (grid, _) = Create();
        (grid.FrozenColumns, grid.FrozenColumnsAtEnd) = (1, 1);
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        string[] names = ["Month", "Rent", "Food", "Trips", "Books"];
        foreach (var name in names)
        {
            app.PressKey(Key.Right);
            Assert.AreEqual(name, grid.CurrentColumn!.Name);

            // None is behind those that stay.
            var (cell, start, end) = (Cell(grid, 0, name), Cell(grid, 0, "Month"), Cell(grid, 0, "Sum"));
            Assert.IsTrue(name == "Month" || (cell.Left >= start.Right - .01 && cell.Right <= end.Left + .01), $"{name} at {cell}");
        }

        var offset = grid.ScrollPart.Offset.X;
        app.PressKey(Key.Right);
        Assert.AreEqual("Sum", grid.CurrentColumn!.Name);
        Assert.AreEqual(offset, grid.ScrollPart.Offset.X);
    }

    [TestMethod]
    public void AClickOnAColumnAtTheEnd_IsForItsCell()
    {
        var (grid, _) = Create();
        grid.FrozenColumnsAtEnd = 2;
        using var app = Show(grid);
        Click(app, Cell(grid, 1, "Books").Center);
        Assert.AreEqual("Books", grid.CurrentColumn!.Name);
        Assert.AreEqual(1, grid.CurrentIndex);
        app.PressKey(Key.F2);
        Assert.AreEqual(Cell(grid, 1, "Books").Center.X, app.Find(Role.NumberBox).Bounds.Center.X, 2);
        app.PressKey(Key.Escape);
        app.Find(Role.ColumnHeader, "Sum").Click();
        Assert.AreEqual("Sum", grid.Sorts.Single().Column.Name);
    }

    [TestMethod]
    public void WithoutRoom_TheColumnsAtTheEndAreScrolledFirst()
    {
        var (grid, _) = Create();
        (grid.FrozenColumns, grid.FrozenColumnsAtEnd) = (1, 1);
        using var app = Show(grid);
        AssertFrozen(1, 1);
        app.Run(() => grid.Width = 280);
        AssertFrozen(1, 0);
        app.Run(() => grid.Width = 160);
        AssertFrozen(0, 0);
        app.Run(() => (grid.Width, grid.FrozenColumns, grid.FrozenColumnsAtEnd) = (Width, 9, 9));
        AssertFrozen(0, 0);
        app.Run(() => grid.FrozenColumns = -1);
        AssertFrozen(0, 0);
        app.Run(() => grid.FrozenColumnsAtEnd = 2);
        AssertFrozen(0, 2);

        void AssertFrozen(int start, int end)
        {
            app.Turn();
            var places = ((IDataGrid)grid).Columns.Bind.Places.Peek()!;
            Assert.AreEqual((start, end), (places.Frozen, places.Items.Length - places.ScrolledEnd));
            app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(10_000, 0), Motion.None));
            app.Turn();
        }
    }

    [TestMethod]
    public void ATitle_StaysAmongThoseOfItsPart()
    {
        var (grid, _) = Create();
        (grid.FrozenColumns, grid.FrozenColumnsAtEnd) = (1, 2);
        grid.Columns[4].Width = grid.Columns[5].Width = Track.Fixed(60);
        using var app = Show(grid);
        app.Run(() => grid.HeaderPart!.Focus());
        app.PressKey(Key.End);
        app.PressKey(Key.Left, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "Month Rent Food Trips Sum Books");
        app.PressKey(Key.Left, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "Month Rent Food Trips Sum Books");

        // The last one that is scrolled does not come to those at the end.
        app.PressKey(Key.Left);
        app.PressKey(Key.Right, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "Month Rent Food Trips Sum Books");
        app.PressKey(Key.Left, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "Month Rent Trips Food Sum Books");
        app.PressKey(Key.Right, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "Month Rent Food Trips Sum Books");
    }

    [TestMethod]
    public void RowFill_IsBehindTheRow_AndFollowsTheItem()
    {
        var (grid, items) = Create();
        grid.RowFill = static month => month.Sum > 1400 ? ThemeColor.CautionSoft : null;
        using var app = Show(grid);
        Assert.AreEqual(ThemeColor.CautionSoft, GetRow(1).Fill);
        Assert.IsNull(GetRow(0).Fill);
        app.Run(() => items[0] = items[0] with { Rent = 2000 });
        app.Turn();
        Assert.AreEqual(ThemeColor.CautionSoft, GetRow(0).Fill);
        app.Run(() => grid.RowFill = null);
        app.Turn();
        Assert.IsNull(GetRow(0).Fill);

        DataGridRow GetRow(int index) => (DataGridRow)grid.Rows.Find(index)!;
    }

    [TestMethod]
    public void RowFill_LooksRight() => StateSheet.Capture(
        static () =>
        {
            var (grid, _) = Create();
            grid.RowFill = static month => month.Sum > 1400 ? ThemeColor.CautionSoft : month.Trips == 0 ? ThemeColor.OkSoft : null;
            (grid.Width, grid.Height) = (380, 160);
            return grid;
        },
        new StateSheetOptions
        {
            Skins = [Skin.Default, new DraftSkin()],
            Densities = [Density.Regular],
            States =
            [
                ControlState.Normal,
                new("Selected", static (app, visual) =>
                {
                    visual.Focus();
                    app.PressKey(Key.Home);
                    app.PressKey(Key.Down);
                }),
                new("The pointer is there", static (app, _) => app.FindAll(Role.Row).First(static row => row.Name?.StartsWith("February", StringComparison.Ordinal) == true).Hover()),
            ],
        }).Verify();

    [TestMethod]
    public void AGroup_HasOneTitleAboveItsColumns()
    {
        var (grid, _) = Create();
        grid.FrozenColumns = 1;
        using var app = Show(grid);
        var before = Title(app, "Rent");
        app.Run(() => (grid.Columns[1].Group, grid.Columns[2].Group, grid.Columns[4].Group) = ("Home", "Home", "Fun"));
        app.Turn();
        Assert.AreEqual(new RectF64(before.Left, before.Top, before.Left + 240, before.Bottom), Place("Home"));

        // The titles are below it, also where there is none.
        Assert.AreEqual(before.Bottom, Title(app, "Rent").Top);
        Assert.AreEqual(before.Bottom, Title(app, "Month").Top);

        // It keeps its place among the columns, and ends where another one comes between.
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(100, 0), Motion.None));
        app.Turn();
        Assert.AreEqual(before.Left - 100, Place("Home").Left, .01);
        app.Run(() => grid.ScrollPart.ScrollTo(default, Motion.None));
        app.Run(() => grid.Columns.Move(3, 2));
        app.Turn();
        Assert.AreEqual(2, GetGroups().Count(static title => title.Text == "Home"));
        app.Run(() => grid.Columns[2].Group = "Home");
        app.Turn();
        Assert.AreEqual(1, GetGroups().Count(static title => title.Text == "Home"));
        Assert.AreEqual(360, Place("Home").Width, .01);

        // One that stays and one that is scrolled are not beside each other for long.
        app.Run(() => grid.Columns[0].Group = "Home");
        app.Turn();
        Assert.AreEqual(2, GetGroups().Count(static title => title.Text == "Home"));
        app.Run(() =>
        {
            foreach (var column in grid.Columns)
            {
                column.Group = null;
            }
        });
        app.Turn();
        Assert.AreEqual(before, Title(app, "Rent"));
        Assert.IsEmpty(GetGroups());

        DataGridGroupTitle[] GetGroups() => [.. app.FindAll<DataGridGroupTitle>().Select(static found => found.Visual).Where(static title => title.IsVisible)];

        RectF64 Place(string text)
        {
            var title = GetGroups().Single(title => title.Text == text);
            return RectF64.FromSize(title.GetPositionInWindow().X, title.GetPositionInWindow().Y, title.Size.Width, title.Size.Height);
        }
    }

    [TestMethod]
    public void GroupsAndColumnsAtTheEnd_LookRight() => StateSheet.Capture(
        static () =>
        {
            var (grid, _) = Create();
            (grid.FrozenColumns, grid.FrozenColumnsAtEnd) = (1, 1);
            (grid.Columns[1].Group, grid.Columns[2].Group) = ("Every month", "Every month");
            (grid.Columns[3].Group, grid.Columns[4].Group) = ("Sometimes", "Sometimes");
            (grid.Width, grid.Height) = (460, 210);
            return grid;
        },
        new StateSheetOptions
        {
            Skins = [Skin.Default, new DraftSkin()],
            Densities = [Density.Regular],
            States =
            [
                ControlState.Normal,
                new("Scrolled, with filters", static (app, node) =>
                {
                    var grid = (DataGrid<Month, string>)app.Inspector.GetVisual(node.Target)!;
                    grid.ShowsFilters = true;
                    grid.ScrollPart.ScrollTo(new PointF64(170, 0), Motion.None);
                }),
                new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
                ControlState.Disabled,
            ],
        }).Verify();

    private static (DataGrid<Month, string> Grid, BindableList<Month> Items) Create()
    {
        var items = new BindableList<Month>(
        [
            new("January", 820, 310, 0, 24),
            new("February", 820, 290, 460, 12.5),
            new("March", 820, 355, 75, 40),
            new("April", 845, 322, 0, 0),
        ]);
        return (new DataGrid<Month, string>(items, static month => month.Name)
        {
            Name = "Costs",
            Columns =
            {
                new TextColumn<Month>("Month", static month => month.Name) { Width = Track.Fixed(120) },
                new NumberColumn<Month, double>("Rent", static month => month.Rent) { Width = Track.Fixed(120), Format = "N2" },
                new NumberColumn<Month, double>("Food", static month => month.Food) { Width = Track.Fixed(120), Format = "N2" },
                new NumberColumn<Month, double>("Trips", static month => month.Trips) { Width = Track.Fixed(120), Format = "N2" },
                new NumberColumn<Month, double>("Books", static month => month.Books) { Width = Track.Fixed(120), Format = "N2", Write = static (_, _) => { } },
                new NumberColumn<Month, double>("Sum", static month => month.Sum) { Width = Track.Fixed(120), Format = "N2" },
            },
        }, items);
    }

    private static TestApplication Show(DataGrid<Month, string> grid)
    {
        (grid.Width, grid.Height) = (Width, 220);
        return new(() => new Window("Test") { Width = 420, Height = 240, Content = grid }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });
    }

    private static RectF64 Title(TestApplication app, string name) => app.Find(Role.ColumnHeader, name).Bounds;

    private static RectF64 Cell(DataGrid<Month, string> grid, int row, string name)
    {
        var column = grid.Columns.Single(item => item.Name == name);
        var part = ((DataGridRow)grid.Rows.Find(row)!).GetPart(column)!;
        var places = part.Columns.Bind.Places.Peek()!;
        var place = places.Items[places.IndexOf(column)];
        var (left, position) = (place.Left - places.GetLeft(part.Part), part.GetPositionInWindow());
        return RectF64.FromSize(position.X + (part.IsRightToLeft ? part.Size.Width - left - place.Width : left), position.Y, place.Width, part.Size.Height);
    }

    private static void AssertColumns(DataGrid<Month, string> grid, string names) => Assert.AreEqual(names, string.Join(' ', grid.Columns.Select(static column => column.Name)));

    private static void Click(TestApplication app, PointF64 position)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(position);
        app.PointerDown();
        app.PointerUp();
        app.Turn();
    }
}
