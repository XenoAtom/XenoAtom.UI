// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A grid whose rows are things of their own, such as files: they have an icon, open with Enter, get another name with F2, and the app sorts them.</summary>
[TestClass]
public sealed class DataGridItemTests
{
    private sealed record Item(int Id, string Name, bool HasIcon = true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WithoutEditsWithEnter_EnterAndADoubleClickAreForTheItem(bool editsWithEnter)
    {
        var (grid, items) = Create();
        grid.EditsWithEnter = editsWithEnter;
        var activated = new List<string>();
        grid.OnActivated(e => activated.Add(e.Value.Name));
        using var app = Show(grid);
        Row(app, "beta.txt").Click();
        app.PressKey(Key.Enter);
        Assert.AreEqual(editsWithEnter, grid.IsEditing);
        app.PressKey(Key.Escape);
        app.Advance(TimeSpan.FromSeconds(1));
        Row(app, "beta.txt").DoubleClick();
        Assert.AreEqual(editsWithEnter, grid.IsEditing);
        Assert.HasCount(editsWithEnter ? 0 : 2, activated);

        app.PressKey(Key.Escape);
        app.PressKey(Key.F2);
        Assert.IsTrue(grid.IsEditing);
        Assert.HasCount(3, items);
    }

    [TestMethod]
    public void GetSelected_SelectsAPartOfTheText()
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        Row(app, "beta.txt").Click();
        app.PressKey(Key.F2);
        app.Type("gamma");
        app.PressKey(Key.Enter);
        Assert.AreEqual("gamma.txt", items[1].Name);
    }

    [TestMethod]
    public void SortsItems_LeavesTheOrderToTheApp()
    {
        var (grid, items) = Create();
        grid.SortsItems = false;
        using var app = Show(grid);
        app.Find(Role.ColumnHeader, "Name").Click();
        app.Find(Role.ColumnHeader, "Name").Click();
        Assert.AreEqual("Sorted descending", app.Find(Role.ColumnHeader, "Name").Value);
        Assert.IsTrue(grid.Sorts.Single().IsDescending);
        CollectionAssert.AreEqual(new[] { "alpha.txt", "beta.txt", "none" }, Names(grid));

        app.Run(() => items.Move(2, 0));
        CollectionAssert.AreEqual(new[] { "none", "alpha.txt", "beta.txt" }, Names(grid));
        app.Run(() => grid.SortsItems = true);
        CollectionAssert.AreEqual(new[] { "none", "beta.txt", "alpha.txt" }, Names(grid));
    }

    /// <summary>The text of an item with an icon begins after it, the one of an item without one at the start. Both are mirrored from right to left.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Icon_StandsBeforeTheText(bool isRightToLeft)
    {
        var (grid, items) = Create();
        using var app = Show(grid);
        app.Run(() => app.Window.FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
        var (with, second) = (CaptureStart("alpha.txt"), CaptureStart("beta.txt"));
        app.Run(() => items[0] = items[0] with { HasIcon = false });

        // The same icon stands before both texts, at the side where they begin.
        Assert.IsTrue(BitmapComparison.Compare(with, second).IsEqual);
        Assert.IsFalse(BitmapComparison.Compare(with, CaptureStart("alpha.txt")).IsEqual);

        Bitmap CaptureStart(string name)
        {
            var row = Row(app, name).Bounds;
            return app.Capture(RectF64.FromSize(isRightToLeft ? row.Right - 32 : row.Left, row.Top, 32, row.Height));
        }
    }

    [TestMethod]
    public void ContentWidth_CountsTheIcon()
    {
        Assert.IsGreaterThan(GetWidth(hasIcons: false) + 15, GetWidth(hasIcons: true));

        static double GetWidth(bool hasIcons)
        {
            using var app = Show(Create(Track.Auto, hasIcons).Grid);
            return app.Find(Role.ColumnHeader, "Name").Bounds.Width;
        }
    }

    private static (DataGrid<Item, int> Grid, BindableList<Item> Items) Create(Track? width = null, bool hasIcons = true)
    {
        var items = new BindableList<Item> { new(1, "alpha.txt", hasIcons), new(2, "beta.txt", hasIcons), new(3, "none", HasIcon: false) };
        var grid = new DataGrid<Item, int>(items, static item => item.Id)
        {
            Name = "Files",
            Columns =
            {
                new TextColumn<Item>("Name", static item => item.Name)
                {
                    Width = width ?? Track.Share(1),
                    Icon = static item => item.HasIcon ? Icons.File : null,
                    Write = (item, name) => items[items.IndexOf(item)] = item with { Name = name },
                    GetSelected = static (_, name) => Path.GetFileNameWithoutExtension(name).Length,
                },
            },
        };
        return (grid, items);
    }

    private static TestApplication Show(Visual grid) => new(() => new Window("Test") { Width = 360, Height = 240, Content = new EdgeLayout().Center(grid) });

    private static TestNode Row(TestApplication app, string name) => app.Find(Role.Row, name);

    private static string[] Names(DataGrid<Item, int> grid)
        => [.. grid.Rows.Rows.ToArray().Where(static row => row.Index >= 0).OrderBy(static row => row.Index).Select(static row => ((DataGridCells<Item>)((DataGridRow)row).ScrolledPart).PeekItem().Name)];
}
