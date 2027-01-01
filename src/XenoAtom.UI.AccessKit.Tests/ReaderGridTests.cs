// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Reactive;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.Interop.accesskit;

namespace XenoAtom.UI.AccessKit.Tests;

/// <summary>A grid is a table for a reader, with rows only for what can be seen. <see cref="ModelBridge"/> checks each update against the rules of AccessKit.</summary>
[TestClass]
public class ReaderGridTests
{
    [TestMethod]
    public void TheGrid_IsATable_AndItsRowOfTheKeysHasTheKeyboard()
    {
        var (bridge, app, items) = Create();
        using (app)
        {
            app.PressKey(Key.Tab);
            app.Turn();
            if (bridge.Window.Model.Focus != bridge.Window.Model.Find("Numbers").Id)
            {
                app.PressKey(Key.Tab);
                app.Turn();
            }

            var grid = bridge.Window.Model.Find("Numbers");
            Assert.AreEqual(grid.Id, bridge.Window.Model.Focus);
            Assert.AreEqual((accesskit_role.ACCESSKIT_ROLE_GRID, 100_000, 3, null), (grid.Role, grid.RowCount, grid.ColumnCount, grid.SizeOfSet));
            AssertActive(bridge, 0);
            app.PressKey(Key.Down);
            app.Turn();
            AssertActive(bridge, 1);
            app.PressKey(Key.End, KeyModifiers.Control);
            app.Turn();
            AssertActive(bridge, 99_999);

            // Another order: the row is the one of the same item, at another place.
            app.Run(() =>
            {
                var numbers = app.Find<DataGrid<int, int>>().Visual;
                numbers.Sorts.Add(new DataGridSort(numbers.Columns[0], IsDescending: true));
            });
            app.WaitUntil(() => !app.Find<DataGrid<int, int>>().Visual.IsArranging);
            AssertActive(bridge, 0, "99999");
            app.Run(items.Clear);
            app.Turn();
            grid = bridge.Window.Model.Find("Numbers");
            Assert.AreEqual((0, null), (grid.RowCount, grid.ActiveDescendant));
        }
    }

    [TestMethod]
    public void TheTitles_AreHeadersOfColumns()
    {
        var (bridge, app, _) = Create();
        using (app)
        {
            var titles = bridge.Window.Model.Nodes.Where(static node => node.Role == accesskit_role.ACCESSKIT_ROLE_COLUMN_HEADER).OrderBy(static node => node.ColumnIndex).ToArray();
            CollectionAssert.AreEqual(new[] { "Number", "Half", "Even" }, titles.Select(static node => node.Label).ToArray());
            CollectionAssert.AreEqual(new int?[] { 0, 1, 2 }, titles.Select(static node => node.ColumnIndex).ToArray());
        }
    }

    [TestMethod]
    public void TheCellWithTheKeys_IsReadInAGridOfCells()
    {
        var bridge = new ModelBridge();
        var grid = new CellGrid(CellSource.Create(1_000_000, 1_000, static cell => string.Create(CultureInfo.InvariantCulture, $"{cell.Row} and {cell.Column}"))) { Name = "Sheet" };
        using var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 300, Content = grid }, new TestOptions { ScreenReaders = bridge });
        app.PressKey(Key.Tab);
        AssertCell("A1", "0 and 0", 0, 0);
        app.PressKey(Key.Right);
        app.PressKey(Key.End, KeyModifiers.Control);
        AssertCell("ALL1000000", "999999 and 999", 999_999, 999);

        void AssertCell(string name, string value, int row, int column)
        {
            app.Turn();
            var model = bridge.Window.Model;
            var sheet = model.Find("Sheet");
            Assert.AreEqual(sheet.Id, model.Focus);
            Assert.AreEqual((accesskit_role.ACCESSKIT_ROLE_GRID, 1_000_000), (sheet.Role, sheet.RowCount));
            var cell = model[sheet.ActiveDescendant!.Value];
            Assert.AreEqual((name, value, column), (cell.Label, cell.Value, cell.ColumnIndex));
            Assert.IsTrue(model.Nodes.Any(other => other.Role == accesskit_role.ACCESSKIT_ROLE_ROW && other.RowIndex == row));
        }
    }

    private static void AssertActive(ModelBridge bridge, int index, string? name = null)
    {
        var model = bridge.Window.Model;
        var row = model[model.Find("Numbers").ActiveDescendant!.Value];
        Assert.AreEqual((accesskit_role.ACCESSKIT_ROLE_ROW, index, null), (row.Role, row.RowIndex, row.PositionInSet));
        StringAssert.Contains(row.Label, name ?? index.ToString(CultureInfo.InvariantCulture));
    }

    private static (ModelBridge Bridge, TestApplication App, BindableList<int> Items) Create()
    {
        var items = new BindableList<int>(Enumerable.Range(0, 100_000));
        var bridge = new ModelBridge();
        var app = new TestApplication(
            () => new Window("Test")
            {
                Content = new DataGrid<int, int>(items, static item => item)
                {
                    Name = "Numbers",
                    Width = 400,
                    Height = 200,
                    Columns =
                    {
                        new NumberColumn<int, int>("Number", static item => item) { Format = "0" },
                        new NumberColumn<int, int>("Half", static item => item / 2) { Format = "0" },
                        new CheckColumn<int>("Even", static item => item % 2 == 0),
                    },
                },
            },
            new TestOptions { Culture = CultureInfo.InvariantCulture, ScreenReaders = bridge });
        app.Turn();
        return (bridge, app, items);
    }
}
