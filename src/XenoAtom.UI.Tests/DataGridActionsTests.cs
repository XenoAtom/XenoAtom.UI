// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The buttons of a row in a data grid, whose cells are scrolled to the side below them.</summary>
[TestClass]
public sealed class DataGridActionsTests
{
    private readonly List<string> _log = [];

    private TestApplication Show(DataGrid<string, string> grid, FlowDirection flow = FlowDirection.LeftToRight)
        => new(() => new Window("Test") { Width = 320, Height = 200, Content = grid, FlowDirection = flow });

    private DataGrid<string, string> Create()
    {
        var grid = new DataGrid<string, string>(["one", "two", "three"], static item => item)
        {
            Name = "Numbers",
            FrozenColumns = 1,
            ItemActions = [new ItemAction<string>("Write", Icons.File, item => _log.Add($"write {item}"))],
        };
        for (var i = 0; i < 12; i++)
        {
            var column = i;
            grid.Columns.Add(new TextColumn<string>($"Column {i}", item => $"{item} {column}") { Width = Track.Fixed(100) });
        }

        return grid;
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void Buttons_StayAtTheEndOfTheView_WhileTheColumnsAreScrolled(FlowDirection flow)
    {
        var grid = Create();
        using var app = Show(grid, flow);
        app.Find(Role.Row, static row => row.Name?.StartsWith("two", StringComparison.Ordinal) == true).Hover();
        var (row, place) = (app.Find(Role.Row, static row => row.Name?.StartsWith("two", StringComparison.Ordinal) == true).Bounds, app.Find(Role.Button, "Write").Bounds);
        Assert.IsGreaterThan(0, place.Width);
        Assert.IsTrue(flow == FlowDirection.LeftToRight ? row.Right - place.Right is >= 0 and < 12 : place.Left - row.Left is >= 0 and < 12, $"{place} in {row}");

        app.Run(() => grid.ScrollPart.Offset = new PointF64(420, 0));
        app.FinishMotion();
        Assert.AreEqual(place, app.Find(Role.Button, "Write").Bounds);
        app.Find(Role.Button, "Write").Click();
        CollectionAssert.AreEqual(new[] { "write two" }, _log);
        Assert.IsEmpty(grid.Selection.Keys);
    }

    [TestMethod]
    public void Buttons_AreGone_WhileACellIsEdited()
    {
        var grid = Create();
        grid.Columns.Add(new TextColumn<string>("Note", static item => item) { Write = static (_, _) => { } });
        using var app = Show(grid);
        app.Run(() => grid.ScrollPart.Offset = new PointF64(1000, 0));
        var row = app.Find(Role.Row, static row => row.Name?.StartsWith("two", StringComparison.Ordinal) == true);
        row.Click();
        Assert.IsTrue(app.Exists(Role.Button, "Write"));
        app.Run(() => Assert.IsTrue(grid.BeginEdit()));
        Assert.IsFalse(app.Exists(Role.Button, "Write"));
        app.PressKey(Key.Escape);
        Assert.IsTrue(app.Exists(Role.Button, "Write"));
    }

    [TestMethod]
    public void Buttons_AreInThePicture()
    {
        foreach (var skin in new Skin[] { Skin.Default, new DraftSkin() })
        {
            var grid = Create();
            using var app = Show(grid);
            app.Run(() => app.Window.Use(skin));
            app.Find(Role.Row, static row => row.Name?.StartsWith("two", StringComparison.Ordinal) == true).Hover();
            app.FinishMotion();
            var place = app.Find(Role.Button, "Write").Bounds;
            var with = app.Capture(place).Pixels.ToArray();
            app.Run(() => grid.ItemActions = []);
            app.FinishMotion();
            Assert.IsFalse(with.SequenceEqual(app.Capture(place).Pixels), $"{skin}");
        }
    }
}
