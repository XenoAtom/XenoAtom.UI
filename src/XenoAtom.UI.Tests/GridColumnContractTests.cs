// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a column of an app can do, and what a grid refuses.</summary>
[TestClass]
public sealed class GridColumnContractTests
{
    [TestMethod]
    public void AColumnOfTheApp_CanFilter()
    {
        var grid = Create(new LengthColumn());
        grid.ShowsFilters = true;
        using var app = TestApplication.Show(grid);
        app.Find(Role.TextBox, "Filter Length").Fill("4 L");
        app.Turn();
        Assert.AreEqual(1, grid.ItemCount);
        Assert.IsTrue(app.Exists(Role.Row, "4 letters"));

        app.Run(() => grid.Columns[0].CanFilter = false);
        Assert.IsFalse(app.Exists(Role.TextBox, "Filter Length"));
        Assert.AreEqual(3, grid.ItemCount);
    }

    [TestMethod]
    public void ASortByAColumnOfOtherItems_IsRefused()
    {
        var grid = Create(new LengthColumn());
        grid.Sorts.Add(new DataGridSort(new TextColumn<int>("Number", static number => $"{number}"), IsDescending: false));
        var error = Assert.Throws<InvalidOperationException>(() => TestApplication.Show(grid).Dispose());
        Assert.Contains("another type", error.Message);
    }

    [TestMethod]
    public void ADrawingInACell_GrowsWithTheTexts()
    {
        var column = new SquareColumn();
        var grid = Create(column);
        using var app = TestApplication.Show(grid);
        Assert.AreEqual(16, column.Side);
        app.Run(() => grid.Use(Theme.Nocturne with { TextScale = 2 }));
        Assert.AreEqual(32, column.Side);
    }

    private static DataGrid<string, string> Create(DataGridColumn<string> column)
        => new(new BindableList<string>(["Ada", "Adam", "Grace"]), static item => item) { Columns = { column } };

    private sealed class LengthColumn() : DataGridColumn<string>("Length")
    {
        protected internal override void Show(string item, in DataGridCell cell) => cell.Text(GetText(item));

        protected internal override string GetText(string item) => $"{item.Length} letters";
    }

    private sealed class SquareColumn() : DataGridColumn<string>("Square")
    {
        public double Side { get; private set; }

        protected internal override void Show(string item, in DataGridCell cell)
            => cell.Drawing(new SizeF64(cell.Sizes.Icon, cell.Sizes.Icon), this, static (context, place, column) => column.Side = place.Width);

        protected internal override string GetText(string item) => item;
    }
}
