// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A range of cells in a grid of items: how somebody selects it, and how it goes through the clipboard.</summary>
[TestClass]
public sealed class DataGridCellsTests
{
    [TestMethod]
    public void Keys_SelectARange_FromTheCellWhereShiftWentDown()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        AssertCells(grid, "1 Name : 1 Name");
        app.PressKey(Key.Down);
        app.PressKey(Key.Right);
        AssertCells(grid, "2 Amount : 2 Amount");
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        AssertCells(grid, "2 Amount : 3 Paid");
        app.PressKey(Key.Up, KeyModifiers.Shift);
        app.PressKey(Key.Up, KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        AssertCells(grid, "2 Amount : 1 Name");
        app.PressKey(Key.Left, KeyModifiers.Shift);
        AssertCells(grid, "2 Amount : 1 Name");
        app.PressKey(Key.End, KeyModifiers.Shift);
        AssertCells(grid, "2 Amount : 1 Note");
        app.PressKey(Key.End, KeyModifiers.Shift | KeyModifiers.Control);
        AssertCells(grid, "2 Amount : 6 Note");
        app.PressKey(Key.Home);
        AssertCells(grid, "6 Name : 6 Name");
        app.PressKey(Key.Right, KeyModifiers.Control);
        AssertCells(grid, "6 Note : 6 Note");
        app.PressKey(Key.A, KeyModifiers.Control);
        AssertCells(grid, "6 Note : 1 Name");
        app.PressKey(Key.Down);
        AssertCells(grid, "2 Name : 2 Name");
        Assert.IsTrue(grid.Selection.IsEmpty, "No row is selected.");
    }

    [TestMethod]
    public void TheHeadOfAGroup_ShowsThatTheKeysAreThere()
    {
        var (grid, _) = Create();
        grid.GroupBy(static cost => cost.Group).ClosedGroups(new ItemSelection<string>());
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        app.Run(() => grid.GoTo(0));
        var head = app.FindAll<ListHeader>().First(static found => found.Visual.IsCurrent).Visual;
        Assert.IsTrue(head.ShowsCurrent, "It has no cells that could show it.");
        app.PressKey(Key.Down);
        Assert.IsFalse(head.ShowsCurrent);
        Assert.IsFalse(app.FindAll<DataGridRow>().Any(static found => found.Visual.ShowsCurrent), "The cell shows it, and not the row.");
    }

    [TestMethod]
    public void RightToLeft_TheArrowsGoWhereTheyPoint()
    {
        var (grid, _) = Create();
        using var app = Show(grid, isRightToLeft: true);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Left, KeyModifiers.Shift);
        AssertCells(grid, "1 Name : 1 Amount");
        Drag(app, Center(grid, 1, "Name"), Center(grid, 3, "Paid"));
        AssertCells(grid, "2 Name : 4 Paid");
    }

    [TestMethod]
    public void Pointer_SelectsWithADragAndWithShift()
    {
        var (grid, items) = Create();
        grid.FrozenColumns = 1;
        using var app = Show(grid);
        Drag(app, Center(grid, 1, "Amount"), Center(grid, 3, "Name"));
        AssertCells(grid, "2 Amount : 4 Name");
        Press(app, Center(grid, 4, "Note"), KeyModifiers.Shift);
        AssertCells(grid, "2 Amount : 5 Note");
        Press(app, Center(grid, 0, "Amount"));
        AssertCells(grid, "1 Amount : 1 Amount");

        // A check box takes a press, and the cell is the current one. No drag begins at it.
        var paid = items[1].IsPaid;
        Drag(app, Center(grid, 1, "Paid"), Center(grid, 3, "Note"));
        Assert.AreEqual(!paid, items[1].IsPaid);
        AssertCells(grid, "2 Paid : 2 Paid");
    }

    [TestMethod]
    public void Drag_NearTheEdge_Scrolls()
    {
        var (grid, _) = Create(200);
        using var app = Show(grid, height: 200);
        var from = Center(grid, 1, "Name");
        app.MovePointer(from);
        Send(app, InputEventKind.PointerPressed, from);
        Send(app, InputEventKind.PointerMoved, new PointF64(from.X + 20, from.Y + 30));
        Send(app, InputEventKind.PointerMoved, new PointF64(from.X + 20, 230));
        app.Advance(TimeSpan.FromSeconds(1));
        var first = grid.CurrentIndex;
        Assert.IsGreaterThan(8, first);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsGreaterThan(first, grid.CurrentIndex);
        Assert.AreEqual(2, grid.SelectedCells!.Value.StartKey);
        Send(app, InputEventKind.PointerReleased, new PointF64(from.X + 20, 230));
        var last = grid.CurrentIndex;
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(last, grid.CurrentIndex);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Drag_OverColumnsThatStay_ScrollsToTheSide_AndThenSelectsThem(bool isRightToLeft)
    {
        var grid = new DataGrid<int, int>(new BindableList<int>(Enumerable.Range(1, 5)), static number => number) { Name = "Numbers", SelectionUnit = DataGridSelectionUnit.Cells, FrozenColumns = 1, FrozenColumnsAtEnd = 1 };
        for (var i = 0; i < 12; i++)
        {
            grid.Columns.Add(new TextColumn<int>($"C{i}", number => $"{i}-{number}") { Width = Track.Fixed(100) });
        }

        using var app = Show(grid, width: 420, height: 240, isRightToLeft);
        var row = grid.Rows.Find(1)!;
        var (place, width) = (row.GetPositionInWindow(), row.Size.Width);
        PointF64 At(double x) => new(place.X + (isRightToLeft ? width - x : x), place.Y + 10);

        // The last column stays at the end, over those that are scrolled. The hand goes there, and means the ones beside it.
        app.MovePointer(At(150));
        Send(app, InputEventKind.PointerPressed, At(150));
        Send(app, InputEventKind.PointerMoved, At(width - 20));
        var range = grid.SelectedCells!.Value;
        Assert.AreEqual("C1", range.StartColumn.Name);
        Assert.AreNotEqual("C11", range.EndColumn.Name);
        for (var i = 0; i < 100 && grid.SelectedCells!.Value.EndColumn.Name != "C11"; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
        }

        // All are in view now, and the hand is on the last column.
        Assert.AreEqual("C11", grid.SelectedCells!.Value.EndColumn.Name);

        // Back over the first one: again it scrolls first.
        Send(app, InputEventKind.PointerMoved, At(20));
        Assert.AreNotEqual("C0", grid.SelectedCells!.Value.EndColumn.Name);
        for (var i = 0; i < 100 && grid.SelectedCells!.Value.EndColumn.Name != "C0"; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(100));
        }

        Assert.AreEqual("C0", grid.SelectedCells!.Value.EndColumn.Name);
        Send(app, InputEventKind.PointerReleased, At(20));
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual("C0", grid.SelectedCells!.Value.EndColumn.Name);
    }

    [TestMethod]
    public void RightButton_KeepsTheRangeUnderIt()
    {
        var (grid, _) = Create();
        grid.ContextMenu(new Menu(new MenuItem("Copy")));
        using var app = Show(grid);
        Drag(app, Center(grid, 1, "Name"), Center(grid, 3, "Amount"));
        PressRight(app, Center(grid, 2, "Amount"));
        AssertCells(grid, "2 Name : 4 Amount");
        app.PressKey(Key.Escape);
        PressRight(app, Center(grid, 2, "Note"));
        AssertCells(grid, "3 Note : 3 Note");
    }

    [TestMethod]
    public void Range_FollowsItsItems_UntilOthersAreBetweenThem()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Assert.IsTrue(Select(grid, 2, "Name", 4, "Amount"));
        app.Turn();
        app.Run(() => items.Insert(0, new Cost(10, "First", "", 1, false, "")));
        app.Turn();
        AssertCells(grid, "2 Name : 4 Amount");
        app.Run(() => items.Insert(3, new Cost(11, "Between", "", 1, false, "")));
        app.Turn();
        AssertCells(grid, "2 Name : 4 Amount");
        app.Run(() => items[2] = items[2] with { Amount = 77 });
        app.Turn();
        AssertCells(grid, "2 Name : 4 Amount");
        app.Run(() => items.Move(0, 7));
        app.Turn();
        AssertCells(grid, "2 Name : 4 Amount");

        // One of its items goes away from the others.
        app.Run(() => items.Move(1, 6));
        app.Turn();
        Assert.AreEqual(grid.SelectedCells!.Value.StartKey, grid.SelectedCells.Value.EndKey);

        Assert.IsTrue(Select(grid, 1, "Name", 4, "Note"));
        app.Find(Role.ColumnHeader, "Amount").Click();
        app.Turn();
        AssertCells(grid, "4 Note : 4 Note");

        Assert.IsTrue(Select(grid, 1, "Name", 4, "Note"));
        app.Run(() => items.RemoveAt(items.IndexOf(items.Single(static item => item.Key == 1))));
        app.Turn();
        AssertCells(grid, "4 Note : 4 Note");
    }

    [TestMethod]
    public void SelectCells_ChecksWhatItGets()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        Assert.IsFalse(Select(grid, 1, "Name", 99, "Amount"));
        Assert.ThrowsExactly<ArgumentException>(() => grid.SelectCells(new DataGridRange<int>(1, grid.Columns[0], 2, new TextColumn<Cost>("Other", static cost => cost.Name))));
        grid.SelectionUnit = DataGridSelectionUnit.Rows;
        app.Turn();
        Assert.IsNull(grid.SelectedCells);
        Assert.ThrowsExactly<InvalidOperationException>(() => Select(grid, 1, "Name", 2, "Amount"));
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        Assert.IsFalse(grid.Selection.IsEmpty);
    }

    [TestMethod]
    public void CurrentCellOfTheApp_EndsTheRange()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        Assert.IsTrue(Select(grid, 1, "Name", 3, "Amount"));
        app.Turn();
        grid.CurrentColumn = grid.Columns[3];
        app.Turn();
        AssertCells(grid, "3 Note : 3 Note");
        Assert.IsTrue(Select(grid, 1, "Name", 3, "Amount"));
        grid.GoTo(4);
        app.Turn();
        AssertCells(grid, "5 Amount : 5 Amount");
    }

    [TestMethod]
    public void Copy_TakesTheRange_AsItIsShown()
    {
        var (grid, _) = Create();
        using var app = Show(grid);
        grid.Focus();
        Assert.IsTrue(Select(grid, 3, "Paid", 2, "Name"));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("Water\t42\tTRUE\nPower\t80.5\tFALSE", app.System.Clipboard.Text);

        // Headers of groups are no items.
        grid.GroupBy(static cost => cost.Group);
        app.Turn();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.HasCount(6, app.System.Clipboard.Text!.Split('\n'));
    }

    [TestMethod]
    public void Paste_GoesFromTheFirstCell_AndIsSelectedThen()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        grid.Focus();
        Assert.IsTrue(Select(grid, 2, "Name", 2, "Name"));
        app.System.Clipboard.Text = "Gas\t12\tyes\r\nPhone\t1,234.5\t0\r\n";
        app.PressKey(Key.V, KeyModifiers.Control);
        app.Turn();
        Assert.AreEqual(new Cost(2, "Gas", "Home", 12, true, "note 2"), items[1]);
        Assert.AreEqual(new Cost(3, "Phone", "Home", 1234.5, false, "note 3"), items[2]);
        AssertCells(grid, "3 Paid : 2 Name");
    }

    [TestMethod]
    public void Paste_FillsTheRange_WithOneValueAndWithLinesThatFit()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Assert.IsTrue(Select(grid, 1, "Amount", 4, "Amount"));
        app.System.Clipboard.Text = "5";
        Assert.IsTrue(Paste(app, grid));
        Assert.AreEqual("5 5 5 5 89.9 60", string.Join(' ', items.Select(static item => item.Amount.ToString(CultureInfo.InvariantCulture))));
        Assert.IsTrue(Select(grid, 1, "Amount", 4, "Amount"));
        app.System.Clipboard.Text = "1\n2";
        Assert.IsTrue(Paste(app, grid));
        Assert.AreEqual("1 2 1 2 89.9 60", string.Join(' ', items.Select(static item => item.Amount.ToString(CultureInfo.InvariantCulture))));

        // Three lines do not fit into four, so they come once.
        Assert.IsTrue(Select(grid, 1, "Amount", 4, "Amount"));
        app.System.Clipboard.Text = "7\n8\n9";
        Assert.IsTrue(Paste(app, grid));
        Assert.AreEqual("7 8 9 2 89.9 60", string.Join(' ', items.Select(static item => item.Amount.ToString(CultureInfo.InvariantCulture))));
    }

    [TestMethod]
    [DataRow("1\n2\nthree", "Use a number.")]
    [DataRow("1\tmaybe", "Use Yes or No.")]
    [DataRow("1\tyes\tnote", "Note cannot be changed.")]
    [DataRow("1\n-2", "No cost is below 0.")]
    [DataRow("1\n1\n1\n1\n1\n1\n1", "There is no room for 7 rows and 1 column here.")]
    public void Paste_WithAValueThatACellCannotTake_WritesNothing(string text, string message)
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Assert.IsTrue(Select(grid, 1, "Amount", 1, "Amount"));
        var before = items.ToArray();
        app.System.Clipboard.Text = text;
        Assert.IsFalse(Paste(app, grid));
        CollectionAssert.AreEqual(before, items.ToArray());
        Assert.AreEqual(message, app.FindAll<TextBlock>().Select(static found => found.Visual.Text).Single(shown => shown == message));
        grid.Focus();
        app.PressKey(Key.Down);
        app.Advance(TimeSpan.FromSeconds(1));
        Assert.IsFalse(app.FindAll<TextBlock>().Any(found => found.Visual.Text == message));
    }

    [TestMethod]
    public void Paste_IntoASortedList_ReachesTheItemsThatWereSelected()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        grid.Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: false));
        app.Turn();

        // By amount it is water, phone, garden, power, internet and rent. Each value moves its item, and each item is another object after the first value.
        var shown = Enumerable.Range(0, 3).Select(row => GetItem(grid, row).Key).ToArray();
        Assert.IsTrue(Select(grid, shown[0], "Name", shown[2], "Amount"));
        app.System.Clipboard.Text = "A\t900\nB\t5\nC\t300";
        Assert.IsTrue(Paste(app, grid));
        app.Turn();
        Assert.AreEqual("A 900, B 5, C 300", string.Join(", ", shown.Select(key => items.Single(item => item.Key == key)).Select(static item => $"{item.Name} {item.Amount.ToString(CultureInfo.InvariantCulture)}")));
        Assert.AreEqual(6, items.Count);
        Assert.AreEqual(grid.SelectedCells!.Value.StartKey, grid.SelectedCells.Value.EndKey, "Others are between them now.");
    }

    [TestMethod]
    public void Paste_OfTheKey_GoesOnInTheSameItem()
    {
        var items = new BindableList<Cost>([new(1, "Rent", "", 1, false, ""), new(2, "Water", "", 2, false, "")]);
        var grid = new DataGrid<Cost, string>(items, static cost => cost.Name)
        {
            SelectionUnit = DataGridSelectionUnit.Cells,
            Columns =
            {
                new TextColumn<Cost>("Name", static cost => cost.Name) { Write = (cost, name) => items[items.IndexOf(cost)] = cost with { Name = name } },
                new NumberColumn<Cost, double>("Amount", static cost => cost.Amount) { Write = (cost, amount) => items[items.IndexOf(cost)] = cost with { Amount = amount } },
            },
        };
        using var app = Show(grid);
        Assert.IsTrue(grid.SelectCells(new DataGridRange<string>("Rent", grid.Columns[0], "Rent", grid.Columns[0])));
        app.System.Clipboard.Text = "Water\t10\nRent\t20";
        Assert.IsTrue(Paste(app, grid));
        Assert.AreEqual("Water 10, Rent 20", string.Join(", ", items.Select(static item => $"{item.Name} {item.Amount}")));
    }

    [TestMethod]
    public void Paste_ThatComesLate_DoesNotGoToOtherCells()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Assert.IsTrue(Select(grid, 1, "Name", 1, "Name"));
        var before = items.ToArray();
        app.System.Clipboard.Text = "Late";
        app.System.Clipboard.IsBusy = true;
        var paste = grid.PasteAsync();
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        app.System.Clipboard.IsBusy = false;
        app.WaitUntil(() => paste.IsCompleted);
        Assert.IsFalse(paste.Result);
        CollectionAssert.AreEqual(before, items.ToArray());
    }

    [TestMethod]
    public void Rows_AreCopiedFromTheApp_AndTakeNoPaste()
    {
        var (grid, items) = Create();
        grid.SelectionUnit = DataGridSelectionUnit.Rows;
        using var app = Show(grid);
        Assert.IsTrue(Wait(app, grid.CopyAsync()) is var copied && copied == !grid.Selection.IsEmpty || grid.CurrentIndex >= 0);
        grid.Selection.Set(2);
        app.Turn();
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("Water\t42\tTRUE\tnote 2", app.System.Clipboard.Text);
        var before = items.ToArray();
        Assert.IsFalse(Paste(app, grid));
        CollectionAssert.AreEqual(before, items.ToArray());
    }

    [TestMethod]
    public void Copy_LoadsWhatIsNotHere()
    {
        var asked = 0;
        var items = new PagedItems<Cost>((request, _) =>
        {
            asked++;
            return Task.FromResult(new Page<Cost>([.. Enumerable.Range(request.Start, Math.Min(request.Count, 1000 - request.Start)).Select(static i => new Cost(i, $"Item {i}", "", i, false, ""))], 1000));
        });
        var grid = new DataGrid<Cost, int>(items, static cost => cost.Key) { SelectionUnit = DataGridSelectionUnit.Cells, Columns = { new TextColumn<Cost>("Name", static cost => cost.Name), new NumberColumn<Cost, double>("Amount", static cost => cost.Amount) } };
        using var app = Show(grid);
        app.WaitUntil(() => grid.RowCount == 1000);
        grid.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        var lines = app.System.Clipboard.Text!.Split('\n');
        Assert.HasCount(1000, lines);
        Assert.AreEqual("Item 999\t999", lines[^1]);
        Assert.IsGreaterThan(1, asked);

        grid.SelectionUnit = DataGridSelectionUnit.Rows;
        grid.SelectionMode = SelectionMode.Several;
        grid.Selection.SetAll();
        grid.Selection.Remove(500);
        app.Turn();
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        Assert.HasCount(999, app.System.Clipboard.Text!.Split('\n'));
        Assert.DoesNotContain("Item 500", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void Trees_OpenWithTheArrows_AndSelectWithShift()
    {
        var children = new BindableList<Cost>([new(20, "Oven", "", 3, false, ""), new(21, "Lamp", "", 4, false, "")]);
        var items = new BindableList<Cost>([new(1, "Kitchen", "", 1, false, ""), new(2, "Hall", "", 2, false, "")]);
        var grid = new DataGrid<Cost, int>(items, static cost => cost.Key, cost => cost.Key == 1 ? children : TreeItems<Cost>.None)
        {
            SelectionUnit = DataGridSelectionUnit.Cells,
            Columns = { new TextColumn<Cost>("Name", static cost => cost.Name), new NumberColumn<Cost, double>("Amount", static cost => cost.Amount) },
        };
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Right);
        Assert.AreEqual(4, grid.RowCount);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Right, KeyModifiers.Shift);
        AssertCells(grid, "20 Name : 21 Amount");
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("Oven\t3\nLamp\t4", app.System.Clipboard.Text);

        // With the folder closed its items are gone from the rows.
        grid.Expanded.Clear();
        app.Turn();
        Assert.AreEqual(grid.SelectedCells?.StartKey, grid.SelectedCells?.EndKey);
    }

    [TestMethod]
    public void Selecting_AllocatesNothing()
    {
        var (grid, _) = Create(200);
        using var app = Show(grid);
        grid.Focus();
        for (var i = 0; i < 20; i++)
        {
            Step(i);
        }

        var step = 0;
        Assert.AreEqual(0, app.Allocations(() => Step(step++)));

        void Step(int i)
        {
            app.PressKey(i % 2 == 0 ? Key.Down : Key.Up, KeyModifiers.Shift);
            app.PressKey(i % 2 == 0 ? Key.Right : Key.Left, KeyModifiers.Shift);
        }
    }

    [TestMethod]
    public void States_LookLikeTimbre()
    {
        var (grid, _) = Create();
        grid.FrozenColumns = 1;
        using var app = Show(grid, width: 460, height: 260);
        grid.Focus();
        Assert.IsTrue(Select(grid, 5, "Paid", 2, "Name"));
        app.Turn();
        app.Capture().Verify();
    }

    private static (DataGrid<Cost, int> Grid, BindableList<Cost> Items) Create(int count = 6)
    {
        string[] names = ["Rent", "Water", "Power", "Internet", "Garden", "Phone"];
        double[] amounts = [1250, 42, 80.5, 39.99, 89.9, 60];
        var items = new BindableList<Cost>();
        for (var i = 0; i < count; i++)
        {
            items.Add(new Cost(i + 1, names[i % 6], i % 6 < 3 ? "Home" : "Life", amounts[i % 6], i % 2 == 1, $"note {i + 1}"));
        }

        var grid = new DataGrid<Cost, int>(items, static cost => cost.Key)
        {
            Name = "Costs",
            SelectionUnit = DataGridSelectionUnit.Cells,
            Columns =
            {
                new TextColumn<Cost>("Name", static cost => cost.Name) { Width = Track.Fixed(120), Write = (cost, name) => Set(cost, cost with { Name = name }) },
                new NumberColumn<Cost, double>("Amount", static cost => cost.Amount) { Width = Track.Fixed(100), Write = (cost, amount) => Set(cost, cost with { Amount = amount }), Validate = static amount => amount < 0 ? "No cost is below 0." : null },
                new CheckColumn<Cost>("Paid", static cost => cost.IsPaid) { Width = Track.Fixed(70), Write = (cost, isPaid) => Set(cost, cost with { IsPaid = isPaid }) },
                new TextColumn<Cost>("Note", static cost => cost.Note) { Width = Track.Fixed(120) },
            },
        };
        return (grid, items);

        void Set(Cost old, Cost cost) => items[items.IndexOf(old)] = cost;
    }

    private static TestApplication Show(Visual grid, double width = 520, double height = 300, bool isRightToLeft = false)
        => new(
            () => new Window("Test") { Width = width, Height = height, FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Content = grid },
            new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static bool Select(DataGrid<Cost, int> grid, int startKey, string startColumn, int endKey, string endColumn)
        => grid.SelectCells(new DataGridRange<int>(startKey, Find(grid, startColumn), endKey, Find(grid, endColumn)));

    private static DataGridColumn<Cost> Find(DataGrid<Cost, int> grid, string name) => grid.Columns.Single(column => column.Name == name);

    private static void AssertCells(DataGrid<Cost, int> grid, string expected)
        => Assert.AreEqual(expected, grid.SelectedCells is { } range ? $"{range.StartKey} {range.StartColumn.Name} : {range.EndKey} {range.EndColumn.Name}" : "none");

    private static Cost GetItem(DataGrid<Cost, int> grid, int row) => ((DataGridCells<Cost>)((DataGridRow)grid.Rows.Find(row)!).ScrolledPart).PeekItem();

    private static bool Paste<TKey>(TestApplication app, DataGrid<Cost, TKey> grid)
        where TKey : notnull
        => Wait(app, grid.PasteAsync());

    private static bool Wait(TestApplication app, Task<bool> task)
    {
        app.WaitUntil(() => task.IsCompleted);
        return task.Result;
    }

    private static PointF64 Center(DataGrid<Cost, int> grid, int row, string column)
    {
        var part = ((DataGridRow)grid.Rows.Find(row)!).GetPart(Find(grid, column))!;
        var (corner, place) = (part.GetPositionInWindow(), part.FindPlace(Find(grid, column)));
        return new PointF64(corner.X + place.Center.X, corner.Y + place.Center.Y);
    }

    private static void Press(TestApplication app, PointF64 position, KeyModifiers modifiers = KeyModifiers.None)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(position);
        Send(app, InputEventKind.PointerPressed, position, modifiers);
        Send(app, InputEventKind.PointerReleased, position, modifiers);
    }

    private static void PressRight(TestApplication app, PointF64 position)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(position);
        app.PointerDown(PointerButton.Right);
        app.PointerUp(PointerButton.Right);
    }

    private static void Drag(TestApplication app, PointF64 from, PointF64 to)
    {
        app.Advance(TimeSpan.FromSeconds(2));
        app.MovePointer(from);
        Send(app, InputEventKind.PointerPressed, from);
        for (var i = 1; i <= 4; i++)
        {
            Send(app, InputEventKind.PointerMoved, new PointF64(from.X + ((to.X - from.X) * i / 4), from.Y + ((to.Y - from.Y) * i / 4)));
        }

        Send(app, InputEventKind.PointerReleased, to);
    }

    private static void Send(TestApplication app, InputEventKind kind, PointF64 position, KeyModifiers modifiers = KeyModifiers.None)
    {
        app.Send(new InputEvent
        {
            Kind = kind,
            Position = position,
            Button = kind == InputEventKind.PointerMoved ? PointerButton.None : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? PointerButtons.None : PointerButtons.Left,
            Modifiers = modifiers,
        });
        app.Turn();
    }

    private sealed record Cost(int Key, string Name, string Group, double Amount, bool IsPaid, string Note);
}
