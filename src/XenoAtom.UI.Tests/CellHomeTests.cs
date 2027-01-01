// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Home and Ctrl+Home in a grid with rows and columns that stay in view.</summary>
[TestClass]
public sealed class CellHomeTests
{
    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(2, 1)]
    public void Home_ShowsTheStart_AlsoWhenTheFirstCellNeverLeavesTheView(int rows, int columns)
    {
        var source = CellSource.Create(1000, 100, static cell => $"{cell.Row}.{cell.Column}");

        // The first line that is scrolled can be hidden.
        source.Rows.Hide(rows, 1);
        var grid = new CellGrid(source) { Frozen = new CellPanes(Rows: rows, Columns: columns) };
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.GoTo(new CellPosition(500, 50)));
        app.PressKey(Key.Tab);
        var (row, column) = (grid.GetView().First.Row, grid.GetView().First.Column);
        Assert.IsGreaterThan(400, row);
        Assert.IsGreaterThan(30, column);

        app.PressKey(Key.Home);
        Assert.AreEqual(new CellPosition(500, 0), grid.Selection.Active);
        Assert.AreEqual(new CellPosition(row, columns), grid.GetView().First);

        app.PressKey(Key.Home, KeyModifiers.Control);
        Assert.AreEqual(new CellPosition(rows == 0 ? 1 : 0, 0), grid.Selection.Active);
        Assert.AreEqual(new CellPosition(rows + 1, columns), grid.GetView().First);
    }
}
