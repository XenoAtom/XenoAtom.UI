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

/// <summary>A grid with items that come later, in a scroll viewer, and with a menu that belongs to a cell.</summary>
[TestClass]
public sealed class DataGridSourceTests
{
    [TestMethod]
    public void PagedItems_AreAskedInTheOrderOfTheColumns()
    {
        var server = PageServer.Create(1000);
        DataGrid<string, string>? grid = null;

        // The source reads the order of the grid, so another order asks again.
        var items = new PagedItems<string>(() =>
        {
            var isDescending = grid!.Sorts is [var sort, ..] && sort.IsDescending;
            return server.Ask(isDescending ? "n9" : "n");
        }) { PageSize = 10 };
        grid = new DataGrid<string, string>(items, static item => item)
        {
            Name = "Names",
            SelectionMode = SelectionMode.Several,
            Columns =
            {
                new TextColumn<string>("Name", static item => item) { Width = Track.Share(1) },
                new NumberColumn<string, int>("Length", static item => item.Length),
            },
        };
        using var app = Show(grid);
        Assert.IsNotEmpty(server.Waiting);
        server.AnswerAll(app);
        Assert.AreEqual(1000, grid.ItemCount);
        Assert.AreEqual("n0", GetName(grid, 0));

        // Rows that nobody has loaded wait, and nothing fails when somebody uses them.
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(0, 500 * 28), Motion.None));
        app.Turn();
        Assert.IsNotEmpty(server.Waiting);
        app.Run(() => grid.Focus());
        app.PressKey(Key.A, KeyModifiers.Control);
        app.PressKey(Key.C, KeyModifiers.Control);
        app.PressKey(Key.F2);
        app.PressKey(Key.Space);
        server.AnswerAll(app);

        app.Find(Role.ColumnHeader, "Name").Click();
        app.Find(Role.ColumnHeader, "Name").Click();
        server.AnswerAll(app);
        Assert.AreEqual("n9", server.Calls[^1].Question);
        Assert.AreEqual(111, grid.ItemCount);
        app.Run(() => grid.ScrollPart.ScrollTo(default, Motion.None));
        server.AnswerAll(app);
        Assert.AreEqual("n9", GetName(grid, 0));
    }

    [TestMethod]
    public void AllRows_AreSelectedAndCopied()
    {
        var items = GridSample.CreateItems(500);
        var grid = GridSample.Create(items);
        grid.SelectionMode = SelectionMode.Several;
        using var app = Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.IsTrue(grid.Selection.HasAll);
        app.PressKey(Key.C, KeyModifiers.Control);
        var lines = app.System.Clipboard.Text!.Split('\n');
        Assert.HasCount(500, lines);
        Assert.StartsWith("service 499\t", lines[^1]);
    }

    /// <summary>The menu of a field takes the keyboard, and the cell stays open. What the menu does goes into the field.</summary>
    [TestMethod]
    public void MenuOfTheEditor_LeavesTheCellOpen()
    {
        var items = GridSample.CreateItems(7);
        var written = new List<string>();
        var grid = GridSample.Create(items);
        grid.Columns.Add(new TextColumn<GridItem>("Note", static item => item.State) { Write = (_, text) => written.Add(text) });
        using var app = Show(grid);
        app.System.Clipboard.Text = "pasted";
        app.Run(() =>
        {
            grid.Focus();
            grid.GoTo(1);
            grid.CurrentColumn = grid.Columns[^1];
        });
        app.PressKey(Key.F2);
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.F10, KeyModifiers.Shift);
        Assert.IsTrue(app.Exists(Role.MenuItem, "Paste"), app.GetTree());

        // These keys are the ones of the menu.
        app.PressKey(Key.Down);
        app.PressKey(Key.Up);
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Escape);
        Assert.IsTrue(grid.IsEditing);
        Assert.IsFalse(app.Exists(Role.Menu));
        app.PressKey(Key.F10, KeyModifiers.Shift);
        app.Find(Role.MenuItem, "Paste").Click();
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Enter);
        Assert.IsFalse(grid.IsEditing);
        Assert.AreSequenceEqual(["pasted"], written);

        // Who goes from the menu to somewhere else has left the cell.
        app.PressKey(Key.F2);
        app.Type("other");
        app.PressKey(Key.F10, KeyModifiers.Shift);
        app.Run(() => grid.Focus());
        Assert.IsFalse(grid.IsEditing);
        Assert.AreSequenceEqual(["pasted", "other"], written);
    }

    /// <summary>The wheel moves the grid, and at its end what is around it. Without a height the grid shows all of its rows, and the one around scrolls them.</summary>
    [TestMethod]
    public void Grid_InAScrollViewer_CanBeUsed()
    {
        var grid = GridSample.Create(GridSample.CreateItems(60));
        grid.Height = 150;
        var around = new ScrollViewer(new VStack(grid, new Button("Below") { Height = 600 }));
        using var app = Show(around);
        app.MovePointer(new PointF64(100, 100));
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(100, 100), Scroll = new ScrollDelta(0, 1) { Source = ScrollSource.Wheel } });
        app.Turn();
        Assert.IsGreaterThan(0, grid.ScrollPart.Offset.Y);
        Assert.AreEqual(0, around.Offset.Y);

        // A row out of sight comes into view in both.
        app.Run(() => around.ScrollTo(new PointF64(0, 400), Motion.None));
        app.Turn();
        app.Run(() =>
        {
            grid.Focus();
            grid.GoTo(59);
        });
        app.PressKey(Key.Up);
        app.Turn();
        var bounds = app.FindAll(Role.Row).Single(static row => (row.States & SemanticStates.Selected) != 0).Bounds;
        Assert.IsTrue(bounds.Top >= 0 && bounds.Bottom <= 300, bounds.ToString());
    }

    private static string GetName(DataGrid<string, string> grid, int row) => ((DataGridCells<string>)((DataGridRow)grid.Rows.Find(row)!).ScrolledPart).PeekItem();

    private static TestApplication Show(Visual content)
        => new(() => new Window("Test") { Width = 560, Height = 300, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });
}
