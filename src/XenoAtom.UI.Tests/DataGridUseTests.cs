// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a person does with a grid: sorts it, filters it, moves its columns, and writes in its cells.</summary>
[TestClass]
public sealed class DataGridUseTests
{
    [TestMethod]
    public void Title_SortsByItsColumn_AndWithShiftByOneMore()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        app.Find(Role.ColumnHeader, "Name").Click();
        AssertRows(grid, "audio bluetooth display network packages printing session");
        Assert.AreEqual("Sorted ascending", app.Find(Role.ColumnHeader, "Name").Value);
        app.Find(Role.ColumnHeader, "Name").Click();
        AssertRows(grid, "session printing packages network display bluetooth audio");
        Assert.AreEqual("Sorted descending", app.Find(Role.ColumnHeader, "Name").Value);

        // Another one alone, and then the name for those that are the same.
        app.Find(Role.ColumnHeader, "Priority").Click();
        Assert.IsNull(app.Find(Role.ColumnHeader, "Name").Value);
        AssertRows(grid, "bluetooth printing packages audio session display network");
        ClickTitle(app, "Name", KeyModifiers.Shift);
        ClickTitle(app, "Name", KeyModifiers.Shift);
        AssertRows(grid, "printing bluetooth packages audio session network display");
        Assert.HasCount(2, grid.Sorts);
        ClickTitle(app, "Name", KeyModifiers.Shift);
        Assert.HasCount(1, grid.Sorts);
        AssertRows(grid, "bluetooth printing packages audio session display network");
    }

    [TestMethod]
    public void ItemsWithoutANumber_ComeLast_InBothOrders()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        app.Find(Role.ColumnHeader, "Memory").Click();
        AssertRows(grid, "audio session display packages network bluetooth printing");
        app.Find(Role.ColumnHeader, "Memory").Click();
        AssertRows(grid, "network packages display session audio bluetooth printing");
    }

    [TestMethod]
    public void SortedItems_KeepTheSelectionAndTheCurrentItem()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 2, "Name");
        Assert.AreEqual("melody.network", GetCurrent(grid));
        app.Find(Role.ColumnHeader, "Name").Click();
        Assert.AreEqual("melody.network", GetCurrent(grid));
        Assert.AreEqual(3, grid.CurrentIndex);
        Assert.IsTrue(grid.Selection.Contains("melody.network"));

        // The click on the title leaves the keyboard in the rows.
        app.PressKey(Key.Down);
        Assert.AreEqual("melody.packages", GetCurrent(grid));

        // An item with a new value goes where it belongs.
        app.Run(() => items[3] = items[3] with { Name = "melody.a" });
        app.Turn();
        AssertRows(grid, "a audio bluetooth display network printing session");
    }

    [TestMethod]
    public void Filters_LeaveOutItems_ByTextAndByNumber()
    {
        var (grid, _) = Create();
        grid.ShowsFilters = true;
        using var app = Show(grid);
        app.Find(Role.TextBox, "Filter Name").Fill("P");
        AssertRows(grid, "display packages printing");
        app.Find(Role.TextBox, "Filter Priority").Fill(">1");
        AssertRows(grid, "display packages");
        app.Find(Role.TextBox, "Filter Name").Fill("");
        app.Find(Role.TextBox, "Filter Priority").Fill(">");
        AssertRows(grid, "display audio network packages bluetooth printing session");
        app.Find(Role.TextBox, "Filter Memory").Fill("<= 12");
        AssertRows(grid, "audio session");
        app.Find(Role.TextBox, "Filter Memory").Fill("6.1");
        AssertRows(grid, "network");
        app.Find(Role.TextBox, "Filter Memory").Focus();
        app.PressKey(Key.Down);
        Assert.IsTrue(grid.IsFocused);
        app.Run(() => grid.ShowsFilters = false);
        app.Turn();
        Assert.IsFalse(app.Exists(Role.TextBox));
    }

    [TestMethod]
    public void Seam_MakesAColumnWider_AndThoseBeforeItStay()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        var name = app.Find(Role.ColumnHeader, "Name").Bounds;
        var state = app.Find(Role.ColumnHeader, "State").Bounds;
        Drag(app, new PointF64(state.Right - 3, state.Center.Y), 40, 0);
        var wider = app.Find(Role.ColumnHeader, "State").Bounds;
        Assert.AreEqual(state.Left, wider.Left, 1);
        Assert.AreEqual(state.Width + 40, wider.Width, 1);
        Assert.AreEqual(name.Width, app.Find(Role.ColumnHeader, "Name").Bounds.Width, 1);
        Assert.IsEmpty(grid.Sorts, "It sorts nothing.");

        // It has a smallest width, and the cells are where the titles are.
        Drag(app, new PointF64(wider.Right - 3, wider.Center.Y), -500, 0);
        var narrow = app.Find(Role.ColumnHeader, "State").Bounds;
        Assert.AreEqual(32, narrow.Width, 1);
        Assert.AreEqual(narrow.Left, CellBounds(grid, 0, "State").Left, 1);
        Assert.AreEqual(narrow.Width, CellBounds(grid, 0, "State").Width, 1);
    }

    [TestMethod]
    public void DoubleClickOnASeam_FitsTheColumn()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        var column = grid.Columns[1];
        var before = app.Find(Role.ColumnHeader, "State").Bounds;
        Drag(app, new PointF64(before.Right - 3, before.Center.Y), 100, 0);
        Assert.AreEqual(TrackKind.Fixed, column.Width.Kind);
        app.Advance(TimeSpan.FromSeconds(2));
        var wide = app.Find(Role.ColumnHeader, "State").Bounds;
        DoubleClick(app, new PointF64(wide.Right - 3, wide.Center.Y));
        Assert.AreEqual(TrackKind.Auto, column.Width.Kind);
        Assert.AreEqual(before.Width, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
    }

    [TestMethod]
    public void CanceledResize_GivesTheColumnsTheirWidthBack()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        var state = app.Find(Role.ColumnHeader, "State").Bounds;
        var from = new PointF64(state.Right - 3, state.Center.Y);
        app.MovePointer(from);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + 50, from.Y), HeldButtons = PointerButtons.Left });
        app.Turn();
        Assert.AreEqual(TrackKind.Fixed, grid.Columns[1].Width.Kind);
        app.Send(new InputEvent { Kind = InputEventKind.PointerCanceled, Position = from });
        app.Turn();
        Assert.AreEqual(Track.Share(1), grid.Columns[0].Width);
        Assert.AreEqual(TrackKind.Auto, grid.Columns[1].Width.Kind);
        Assert.AreEqual(state, app.Find(Role.ColumnHeader, "State").Bounds);
    }

    [TestMethod]
    public void Title_IsDraggedToAnotherPlace()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        Drag(app, app.Find(Role.ColumnHeader, "Priority").Bounds.Center, app.Find(Role.ColumnHeader, "State").Bounds.Left + 4 - app.Find(Role.ColumnHeader, "Priority").Bounds.Center.X, 0);
        AssertColumns(grid, "Name Priority State Memory Auto");
        Drag(app, app.Find(Role.ColumnHeader, "Name").Bounds.Center, 2000, 0);
        AssertColumns(grid, "Priority State Memory Auto Name");
        Assert.IsEmpty(grid.Sorts, "It sorts nothing.");

        // One that stays while the others are scrolled remains among those that do so.
        app.Run(() => grid.FrozenColumns = 2);
        app.Turn();
        Drag(app, app.Find(Role.ColumnHeader, "Priority").Bounds.Center, 2000, 0);
        AssertColumns(grid, "State Priority Memory Auto Name");
    }

    [TestMethod]
    public void Header_IsUsedWithTheKeys()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        app.Run(() => grid.HeaderPart!.Focus());
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        app.PressKey(Key.Enter);
        Assert.AreEqual(new DataGridSort(grid.Columns[2], IsDescending: false), grid.Sorts.Single());
        app.PressKey(Key.Left);
        app.PressKey(Key.Space, KeyModifiers.Shift);
        Assert.HasCount(2, grid.Sorts);
        var width = app.Find(Role.ColumnHeader, "State").Bounds.Width;
        app.PressKey(Key.Right, KeyModifiers.Control);
        Assert.AreEqual(width + 16, app.Find(Role.ColumnHeader, "State").Bounds.Width, 1);
        app.PressKey(Key.Right, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "Name Memory State Priority Auto");
        app.PressKey(Key.Left, KeyModifiers.Control | KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Control | KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Control | KeyModifiers.Shift);
        AssertColumns(grid, "State Name Memory Priority Auto");
        app.PressKey(Key.Down);
        Assert.IsTrue(grid.IsFocused);
    }

    [TestMethod]
    public void Cell_IsEdited_AndEnterGivesTheValueToTheApp()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        DoubleClick(app, Center(grid, 1, "Priority"));
        Assert.IsTrue(grid.IsEditing);
        Assert.AreEqual("Priority", app.Find(Role.NumberBox).Name);
        app.Type("8");
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(8, items[1].Priority);
        Assert.IsTrue(grid.IsFocused);
        Assert.IsFalse(app.Exists(Role.NumberBox));

        // Escape gives it up.
        app.PressKey(Key.F2);
        app.Type("7");
        app.PressKey(Key.Escape);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(8, items[1].Priority);
        Assert.IsTrue(grid.IsFocused);
    }

    [TestMethod]
    public void ValueThatCannotBeTaken_KeepsTheCellOpen()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 0, "Priority");
        app.PressKey(Key.Enter);
        app.Type("12");
        app.PressKey(Key.Enter);
        Assert.IsTrue(grid.IsEditing);
        Assert.AreEqual("Use 0 to 9.", app.Find(Role.NumberBox).Error);
        app.PressKey(Key.Tab);
        Assert.IsTrue(grid.IsEditing);

        // Who goes away gives it up.
        Click(app, grid, 2, "Name");
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(5, items[0].Priority);
    }

    [TestMethod]
    public void EditedCell_KeepsAValidValue_WhenTheKeyboardLeaves()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 0, "Priority");
        app.PressKey(Key.F2);
        app.Type("9");
        Click(app, grid, 2, "Name");
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(9, items[0].Priority);
        Assert.AreEqual(2, grid.CurrentIndex);
    }

    [TestMethod]
    public void Tab_GoesToTheNextCellThatCanBeWritten()
    {
        var items = GridSample.CreateItems(4);
        var grid = new DataGrid<GridItem, int>(items, static item => item.Priority)
        {
            Columns =
            {
                new TextColumn<GridItem>("Name", static item => item.Name) { Write = (item, value) => items[items.IndexOf(item)] = item with { Name = value } },
                new NumberColumn<GridItem, double>("Memory", static item => item.Memory),
                new TextColumn<GridItem>("State", static item => item.State) { Write = (item, value) => items[items.IndexOf(item)] = item with { State = value } },
            },
        };
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.F2);
        app.Type("one");
        app.PressKey(Key.Tab);
        Assert.AreEqual("one", items[0].Name);
        Assert.IsTrue(grid.IsEditing);
        Assert.AreSame(grid.Columns[2], grid.CurrentColumn);
        app.Type("two");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        Assert.AreEqual("two", items[0].State);
        Assert.AreSame(grid.Columns[0], grid.CurrentColumn);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Tab);
        Assert.IsFalse(grid.IsEditing, "There is no other cell.");
        Assert.IsTrue(grid.IsFocused);
    }

    [TestMethod]
    public void ItemThatIsReplacedWhileSomebodyWrites_GetsTheValue()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 1, "Priority");
        app.PressKey(Key.F2);
        app.Type("9");
        app.Run(() => items[1] = items[1] with { Memory = 99, Priority = 4 });
        app.Run(() => items.Insert(0, items[2] with { Name = "new" }));
        app.Turn();
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Enter);
        Assert.AreEqual((99, 9), (items[2].Memory, items[2].Priority));
    }

    [TestMethod]
    public void ItemThatGoesWhileSomebodyWrites_TakesTheEditorWithIt()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 1, "Priority");
        app.PressKey(Key.F2);
        app.Type("9");
        app.Run(() => items.RemoveAt(1));
        app.Turn();
        Assert.IsFalse(grid.IsEditing);
        Assert.IsFalse(items.Any(static item => item.Priority == 9));
        Assert.IsTrue(grid.IsFocused);
        Assert.AreEqual(1, grid.CurrentIndex);
    }

    [TestMethod]
    public void EditedColumn_CanGoAway()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        Click(app, grid, 1, "Priority");
        app.PressKey(Key.F2);
        app.Run(() => grid.Columns[3].IsVisible = false);
        app.Turn();
        app.Turn();
        Assert.IsFalse(grid.IsEditing);
        Assert.IsTrue(grid.IsFocused);
        Assert.IsFalse(app.Exists(Role.NumberBox));
    }

    [TestMethod]
    public void EditedColumn_CanGoToTheOnesThatStay()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 1, "Priority");
        app.PressKey(Key.F2);
        app.Type("7");
        app.Run(() => grid.FrozenColumns = 4);
        app.Turn();
        Assert.IsFalse(grid.IsEditing);
        Assert.AreEqual(7, items[1].Priority);
        Assert.IsTrue(grid.IsFocused);
        app.PressKey(Key.F2);
        app.Run(() => grid.FrozenColumns = 0);
        app.Turn();
        Assert.IsFalse(grid.IsEditing);
        Assert.IsFalse(app.Exists(Role.NumberBox));
        Assert.IsNull(((DataGridRow)grid.Rows.Find(1)!).FrozenPart);
    }

    [TestMethod]
    public void FilterWithTheKeyboard_CanGoAway_AndComesBackEmpty()
    {
        var (grid, _) = Create();
        grid.ShowsFilters = true;
        using var app = Show(grid);
        for (var i = 0; i < 2; i++)
        {
            app.Find(Role.TextBox, "Filter Name").Focus();
            app.Type("p");
            AssertRows(grid, "display packages printing");
            app.Run(() => grid.ShowsFilters = false);
            app.Turn();
            Assert.IsFalse(app.Exists(Role.TextBox));
            Assert.IsNotNull(app.Window.FocusedVisual);

            // The filter counts also when nobody sees it, as the app has it.
            AssertRows(grid, "display packages printing");
            app.Run(() => (grid.Columns[0].Filter, grid.ShowsFilters) = ("", true));
            app.Turn();
            AssertRows(grid, "display audio network packages bluetooth printing session");
            Assert.AreEqual("", app.Find(Role.TextBox, "Filter Name").Value ?? "");
        }
    }

    [TestMethod]
    public void CheckCell_IsPressed_AndSpaceDoesTheSame()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Click(app, grid, 3, "Auto");
        Assert.IsTrue(items[3].IsAutomatic);
        Assert.AreEqual(3, grid.CurrentIndex);
        app.PressKey(Key.Space);
        Assert.IsFalse(items[3].IsAutomatic);
        app.PressKey(Key.Space);
        Assert.IsTrue(items[3].IsAutomatic);
    }

    [TestMethod]
    public void Copy_WritesTheSelectedRows_AsASpreadsheetReadsThem()
    {
        var (grid, items) = Create();
        items[1] = items[1] with { State = "a\"b\tc" };
        grid.SelectionMode = SelectionMode.Several;
        using var app = Show(grid);
        Click(app, grid, 0, "Name");
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("melody.display\tRunning\t14.2\t5\tTRUE\nmelody.audio\t\"a\"\"b\tc\"\t10.8\t3\tTRUE", app.System.Clipboard.Text);

        // The columns that can be seen, in their order.
        app.Run(() =>
        {
            grid.Columns.Move(3, 0);
            grid.Columns[2].IsVisible = false;
            grid.Selection.Clear();
        });
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("3\tmelody.audio\t10.8\tTRUE", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void ScreenReader_HearsTheCells()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        Click(app, grid, 1, "Memory");
        var row = app.Find(Role.Row, static node => (node.States & SemanticStates.Selected) != 0);
        Assert.AreEqual("melody.audio, Running, 10.8, 3, Yes", row.Name);
        Assert.AreEqual("Memory: 10.8", row.Value);
        app.PressKey(Key.Right);
        Assert.AreEqual("Priority: 3", app.Find(Role.Row, static node => (node.States & SemanticStates.Selected) != 0).Value);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ScrolledToTheSide_CellsAreWhereTheyAreSeen(bool isRightToLeft)
    {
        var (grid, items) = Create();
        grid.FrozenColumns = 1;
        grid.Columns[0].Width = Track.Fixed(120);
        grid.Columns[1].Width = Track.Fixed(300);
        using var app = Show(grid, width: 400);
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        app.Turn();
        var name = CellBounds(grid, 0, "Name");
        var auto = CellBounds(grid, 0, "Auto");
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(10_000, 0), Motion.None));
        app.Turn();
        var by = grid.ScrollPart.Offset.X;
        Assert.IsGreaterThan(100, by);
        Assert.AreEqual(name, CellBounds(grid, 0, "Name"));
        Assert.AreEqual(auto.Left + (isRightToLeft ? by : -by), CellBounds(grid, 0, "Auto").Left, 0.01);
        Assert.AreEqual(CellBounds(grid, 0, "Auto").Left, app.Find(Role.ColumnHeader, "Auto").Bounds.Left, 1);
        Assert.AreEqual(CellBounds(grid, 0, "Name").Left, app.Find(Role.ColumnHeader, "Name").Bounds.Left, 1);
        Click(app, grid, 3, "Auto");
        Assert.IsTrue(items[3].IsAutomatic);

        // Where a cell is behind the ones that stay, those get the press.
        Click(app, grid, 2, "Name");
        Assert.AreSame(grid.Columns[0], grid.CurrentColumn);
        app.Find(Role.ColumnHeader, "Auto").Click();
        Assert.AreSame(grid.Columns[4], grid.Sorts.Single().Column);
        app.Find(Role.ColumnHeader, "Name").Click();
        Assert.AreSame(grid.Columns[0], grid.Sorts.Single().Column);
    }

    [TestMethod]
    public void Keys_BringTheirColumnIntoSight()
    {
        var (grid, _) = Create();
        grid.FrozenColumns = 1;
        grid.Columns[0].Width = Track.Fixed(120);
        grid.Columns[1].Width = Track.Fixed(300);
        using var app = Show(grid, width: 400);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        for (var i = 0; i < 5; i++)
        {
            app.PressKey(Key.Right);
        }

        Assert.AreSame(grid.Columns[4], grid.CurrentColumn);
        Assert.AreEqual(grid.ScrollPart.MaxOffset.X, grid.ScrollPart.Offset.X, 0.01);
        app.PressKey(Key.Left);
        app.PressKey(Key.Left);
        app.PressKey(Key.Left);
        Assert.AreEqual(0, grid.ScrollPart.Offset.X, 0.01);
    }

    [TestMethod]
    public void ColumnsThatAreNotImportant_GoWithoutRoom()
    {
        var (grid, _) = Create();
        grid.Columns[1].Priority = 1;
        grid.Columns[4].Priority = 2;
        using var app = Show(grid, width: 330);
        Assert.IsFalse(app.Exists(Role.ColumnHeader, "Auto"));
        Assert.IsTrue(app.Exists(Role.ColumnHeader, "State"));
        app.Resize(new SizeF64(260, 300));
        Assert.IsFalse(app.Exists(Role.ColumnHeader, "State"));
        Assert.IsTrue(app.Exists(Role.ColumnHeader, "Memory"));
        app.Resize(new SizeF64(600, 300));
        Assert.HasCount(5, app.FindAll(Role.ColumnHeader));
    }

    [TestMethod]
    public void VisualCells_AreMadeForEachRow_AndMakeItHigher()
    {
        var items = GridSample.CreateItems(300);
        var made = 0;
        var grid = new DataGrid<GridItem, string>(items, static item => item.Name)
        {
            Columns =
            {
                new TextColumn<GridItem>("Name", static item => item.Name) { Width = Track.Share(1) },
                new VisualColumn<GridItem>("Stop", item =>
                {
                    made++;
                    return new Button("Stop").Name(() => "Stop " + item.Value.Name).Click(() => items.Remove(item.Value));
                }, static _ => ""),
            },
        };
        using var app = Show(grid);
        Assert.IsGreaterThan(28, grid.Rows.Find(0)!.Size.Height);
        app.Find(Role.Button, "Stop melody.audio").Click();
        Assert.AreEqual("melody.network", items[1].Name);
        Assert.IsGreaterThan(app.Find(Role.Button, "Stop melody.network").Bounds.Width, grid.Columns[1].ContentWidth);
        Assert.IsLessThan(40, app.Find(Role.Button, "Stop melody.network").Bounds.Height, "It is one line.");
        var before = made;
        app.Run(() => grid.GoTo(200));
        app.Turn();
        Assert.IsTrue(app.Exists(Role.Button, "Stop service 201"));
        Assert.IsLessThan(before + 40, made, "The rows are used again.");
    }

    [TestMethod]
    public void GroupHeaders_GoOverTheWholeWidth()
    {
        var (grid, _) = Create();
        grid.ItemGroup = static item => item.State;
        using var app = Show(grid);
        Assert.HasCount(4, app.FindAll(Role.Heading));
        app.Find(Role.ColumnHeader, "Name").Click();
        Assert.AreEqual("melody.printing", ((DataGridCells<GridItem>)((DataGridRow)grid.Rows.Find(1)!).ScrolledPart).PeekItem().Name);

        // The keys go past the headers.
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        Assert.AreEqual(1, grid.CurrentIndex);
        app.PressKey(Key.Down);
        Assert.AreEqual(3, grid.CurrentIndex);
    }

    private static (DataGrid<GridItem, string> Grid, BindableList<GridItem> Items) Create()
    {
        var items = GridSample.CreateItems(7);
        return (GridSample.Create(items), items);
    }

    private static TestApplication Show(Visual grid, double width = 560, double height = 300)
        => new(() => new Window("Test") { Width = width, Height = height, Content = grid }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static void AssertRows(DataGrid<GridItem, string> grid, string names)
    {
        var rows = grid.Rows.Rows.ToArray().Where(static row => row.Index >= 0).OrderBy(static row => row.Index).Select(static row => ((DataGridCells<GridItem>)((DataGridRow)row).ScrolledPart).PeekItem().Name.Replace("melody.", ""));
        Assert.AreEqual(names, string.Join(' ', rows));
    }

    private static string? GetCurrent(DataGrid<GridItem, string> grid) => grid.TryGetCurrent(out var item) ? item.Name : null;

    private static void AssertColumns(DataGrid<GridItem, string> grid, string names) => Assert.AreEqual(names, string.Join(' ', grid.Columns.Select(static column => column.Name)));

    private static RectF64 CellBounds<TKey>(DataGrid<GridItem, TKey> grid, int row, string column)
        where TKey : notnull
    {
        var cells = (DataGridRow)grid.Rows.Find(row)!;
        var part = cells.GetPart(grid.Columns.Single(item => item.Name == column))!;
        var places = part.Columns.Bind.Places.Peek()!;
        var place = places.Items[places.IndexOf(grid.Columns.Single(item => item.Name == column))];
        var left = place.Left - (part.IsFrozen ? 0 : places.FrozenWidth);
        var position = part.GetPositionInWindow();
        return RectF64.FromSize(position.X + (part.IsRightToLeft ? part.Size.Width - left - place.Width : left), position.Y, place.Width, part.Size.Height);
    }

    private static PointF64 Center<TKey>(DataGrid<GridItem, TKey> grid, int row, string column)
        where TKey : notnull
        => CellBounds(grid, row, column).Center;

    private static void Click<TKey>(TestApplication app, DataGrid<GridItem, TKey> grid, int row, string column)
        where TKey : notnull
    {
        app.Advance(TimeSpan.FromSeconds(2));
        Press(app, Center(grid, row, column), KeyModifiers.None);
    }

    private static void ClickTitle(TestApplication app, string name, KeyModifiers modifiers)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        Press(app, app.Find(Role.ColumnHeader, name).Bounds.Center, modifiers);
    }

    private static void DoubleClick(TestApplication app, PointF64 position)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        Press(app, position, KeyModifiers.None);
        Press(app, position, KeyModifiers.None);
    }

    private static void Press(TestApplication app, PointF64 position, KeyModifiers modifiers)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left, HeldButtons = PointerButtons.Left, Modifiers = modifiers });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left, Modifiers = modifiers });
        app.Turn();
    }

    private static void Drag(TestApplication app, PointF64 from, double x, double y)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(from);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = from, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        for (var i = 1; i <= 4; i++)
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerMoved, Position = new PointF64(from.X + (x * i / 4), from.Y + (y * i / 4)), HeldButtons = PointerButtons.Left });
            app.Turn();
        }

        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = new PointF64(from.X + x, from.Y + y), Button = PointerButton.Left });
        app.Turn();
    }
}
