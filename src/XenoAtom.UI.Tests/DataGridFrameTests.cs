// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What the frames of a grid cost: nothing is allocated, and only what has changed is drawn again.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DataGridFrameTests
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Visual, BindableList<LiveItem>> s_items = [];

    [TestMethod]
    [DataRow(0, 3, DisplayName = "Up and down")]
    [DataRow(3, 0, DisplayName = "To the side")]
    public void Scroll_AllocatesNothing(int x, int y)
    {
        var grid = Create(100_000, columns: 40);
        grid.FrozenColumns = 1;
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 600, Content = grid }, new TestOptions { Threads = TestThreads.Two, Culture = CultureInfo.InvariantCulture });
        var step = 0;

        // Each row, title and text of the way has been there once.
        for (var i = 0; i < 100; i++)
        {
            Scroll();
        }

        // On its way the grid can have the rows and cells of two places, and how often this is so depends on the two threads. A larger window has needed more than that.
        app.Resize(new SizeF64(1000, 800));
        app.Resize(new SizeF64(700, 600));
        app.Allocations(Scroll);
        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0, 0), (bytes.UIThread, bytes.WindowThread));

        void Scroll()
        {
            var sign = ++step % 40 < 20 ? 1 : -1;
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(200, 200), Scroll = new ScrollDelta(x * sign, y * sign) });
            app.FinishMotion();
        }
    }

    [TestMethod]
    public void PagesToTheSide_MakeNoCellsAndNoTitles()
    {
        // All titles and cells of a page are those of other columns than before.
        var grid = Create(100_000, columns: 80);
        grid.FrozenColumns = 1;
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 600, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        var page = 0;
        Action scroll = () => grid.ScrollPart.ScrollTo(new PointF64(++page % 6 * 900, 0), Motion.None);
        Action act = () =>
        {
            for (var i = 0; i < 6; i++)
            {
                app.Run(scroll);
                app.Turn();
            }
        };

        // Each cell and title has had the longest text of its places then.
        for (var i = 0; i < 25; i++)
        {
            act();
        }

        // The pictures of six pages have other sizes, so now and then the memory of one grows. The titles alone would be ten times as much.
        Assert.IsLessThan(16 * 1024, app.Allocations(act));
    }

    [TestMethod]
    public void LiveValue_DrawsOnlyItsRowAgain()
    {
        var grid = Create(100_000, columns: 8);
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 600, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        app.Turn();
        var work = app.CountWork(() => app.Run(() => Items(grid)[3].Value.Value++));
        Assert.AreEqual((1, 0), (work.RecordedGroups, work.Arranged), work.ToString());

        // One that nobody sees draws nothing.
        work = app.CountWork(() => app.Run(() => Items(grid)[5_000].Value.Value++));
        Assert.AreEqual(0, work.RecordedGroups, work.ToString());

        var item = Items(grid)[3];
        Action change = () => item.Value.Value = item.Value.Value == 1 ? 2 : 1;
        Action act = () => app.Run(change);
        act();
        Assert.AreEqual(0, app.Allocations(act));
    }

    [TestMethod]
    public void ManyColumns_HaveCellsOnlyNearTheViewport()
    {
        var shown = 0;
        var items = CreateItems(1_000);
        var grid = new DataGrid<LiveItem, int>(items, static item => item.Key);
        grid.Columns.AddRange(Enumerable.Range(0, 1_000).Select(i => new NumberColumn<LiveItem, int>($"C{i}", item =>
        {
            shown++;
            return item.Key + i;
        }) { Width = Track.Fixed(80) }));
        using var app = new TestApplication(() => new Window("Test") { Width = 800, Height = 600, Content = grid }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        app.Turn();
        var rows = grid.Rows.Rows.Length;
        Assert.IsLessThanOrEqualTo(rows * 60, shown);
        Assert.IsLessThanOrEqualTo(25, app.FindAll(Role.ColumnHeader).Count);
        shown = 0;
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(80 * 500, 0), Motion.None));
        app.Turn();
        Assert.IsLessThanOrEqualTo(rows * 70, shown);
        Assert.IsTrue(app.Exists(Role.ColumnHeader, "C500"));

        // Some steps to the side draw no cell again.
        var work = app.CountWork(() => app.Run(() => grid.ScrollPart.ScrollTo(new PointF64((80 * 500) + 60, 0), Motion.None)));
        Assert.IsLessThanOrEqualTo(2, work.RecordedGroups, work.ToString());
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void OnItsWayToTheSide_TheTitlesAndTheCellsMoveTogether(FlowDirection direction)
    {
        var grid = Create(50, columns: 12);
        grid.FrozenColumns = 2;
        using var app = new TestApplication(() => new Window("Test") { Width = 500, Height = 300, FlowDirection = direction, Content = grid }, new TestOptions { HasMotion = true, Culture = CultureInfo.InvariantCulture });
        app.Turn();
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(300, 140), Motion.Eighth));
        for (var i = 0; i < 4; i++)
        {
            app.Advance(TimeSpan.FromMilliseconds(17));
        }

        var seen = grid.ScrollPart.Scroller!.GetOffsetOnWay();
        Assert.IsTrue(seen.X is > 0 and < 300 && seen.Y is > 0 and < 140, seen.ToString());

        // Who presses below the title gets a cell of its column.
        var title = app.Find(Role.ColumnHeader, "C4").Bounds;

        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = new PointF64(title.Left + 1, 150), Button = PointerButton.Left });
        Assert.AreEqual("C4", grid.CurrentColumn?.Name);
    }

    private static BindableList<LiveItem> Items(DataGrid<LiveItem, int> grid) => s_items.TryGetValue(grid, out var items) ? items : throw new ArgumentException("It is not from here.", nameof(grid));

    private static BindableList<LiveItem> CreateItems(int count) => new(Enumerable.Range(0, count).Select(static i => new LiveItem(i, new State<int>(i % 100))));

    private static DataGrid<LiveItem, int> Create(int count, int columns)
    {
        var items = CreateItems(count);
        var grid = new DataGrid<LiveItem, int>(items, static item => item.Key);
        s_items.Add(grid, items);
        grid.Columns.Add(new NumberColumn<LiveItem, int>("Key", static item => item.Key) { Width = Track.Fixed(80) });
        grid.Columns.AddRange(Enumerable.Range(0, columns).Select(static i => new NumberColumn<LiveItem, int>($"C{i}", item => i == 1 ? item.Value.Value : item.Key % (i + 20)) { Width = Track.Fixed(70) }));
        return grid;
    }

    private sealed record LiveItem(int Key, State<int> Value);
}
