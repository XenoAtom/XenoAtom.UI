// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Scenes;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The totals of a grid, its order and its columns after changes that nobody tells it, or that come at a bad moment.</summary>
[TestClass]
public sealed class GridStateTests
{
    private sealed class Entry(int number, int value)
    {
        public int Number => number;

        public int Value { get; set; } = value;

        public bool IsDone { get; set; }
    }

    [TestMethod]
    public void Refresh_ReadsTheTotalsAgain()
    {
        var items = new BindableList<Entry>([new(0, 1), new(1, 2), new(2, 3)]);
        var least = 0;
        var grid = Create(items, static () => { });
        grid.Filter(entry => entry.Value > least);
        using var app = Show(grid);
        Assert.Contains("6", GetFooter(grid));
        items[0].Value = 10;
        app.Run(grid.Refresh);
        app.Turn();
        Assert.Contains("15", GetFooter(grid));

        // What the filter reads is another one too.
        least = 2;
        app.Run(grid.Refresh);
        app.Turn();
        Assert.Contains("13", GetFooter(grid));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnEdit_ReadsOnlyTheItemsNearIt(bool replaces)
    {
        var asked = 0;
        var items = new BindableList<Entry>(Enumerable.Range(0, 50_000).Select(static i => new Entry(i, 1)));
        var grid = Create(items, () => asked++, replaces);
        using var app = Show(grid);
        app.WaitUntil(() => GetFooter(grid).Contains("50000", StringComparison.Ordinal));

        // Others come before it in the same turn, before anybody has counted again.
        app.Run(() => grid.GoTo(30_000));
        asked = 0;
        app.Run(() =>
        {
            items.Insert(0, new Entry(-1, 1));
            Assert.IsTrue(grid.BeginEdit());
        });
        app.Find(Role.NumberBox).Fill("101");
        app.PressKey(Key.Enter);
        app.Turn();
        Assert.Contains("50101", GetFooter(grid));
        Assert.IsLessThan(8_000, asked);
        Assert.AreEqual(101, items[30_001].Value);

        asked = 0;
        app.Run(() => grid.GoTo(40_000));
        grid.CurrentColumn = grid.Columns[1];
        app.PressKey(Key.Space);
        app.Turn();
        Assert.IsTrue(items[40_000].IsDone);
        Assert.Contains("50101", GetFooter(grid));
        Assert.IsLessThan(8_000, asked);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnOrderThatIsReady_WhenNobodyHasToWaitAnyMore_IsShown(bool hasGone)
    {
        using var app = TestApplication.Show(new TextBlock("Nothing"));
        var items = new BindableList<Entry>(Enumerable.Range(0, 2_000).Select(static i => new Entry(i, i * 7919 % 2_003)));
        var view = new ViewedItems<Entry>(new ListItems<Entry>(items)) { Application = app.Application, AtOnce = 1_000 };
        var position = 0L;
        view.Set(CreateQuery(0), closed: null);
        app.Run(() => view.TryGetChanges(ref position, out _));
        app.WaitUntil(() => view.HasResult);

        // It is there, and something else is wanted before anybody has looked.
        app.Run(() =>
        {
            view.Set(CreateQuery(1), closed: null);
            if (hasGone)
            {
                items.RemoveRange(500, 1_500);
            }
            else
            {
                view.Application = null;
            }

            _ = view.TryGetChanges(ref position, out _);
            Assert.IsFalse(view.IsArranging);
            Assert.AreSequenceEqual(items.OrderBy(static item => item.Value), Enumerable.Range(0, view.Count).Select(i => view[i]));
        });

        static ItemsQuery<Entry> CreateQuery(int version) => new(null, static (a, b) => a.Value.CompareTo(b.Value), null, null, CultureInfo.InvariantCulture, version);
    }

    [TestMethod]
    public void AGridThatGoes_WhileItSorts_IsInOrder_WhenItComesBack()
    {
        var items = new BindableList<Entry>(Enumerable.Range(0, 20_000).Select(static i => new Entry(i, i * 7919 % 20_011)));
        var grid = Create(items, static () => { });
        using var app = Show(grid);
        app.Run(() =>
        {
            grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: true));
            grid.GoTo(0);
            Assert.IsTrue(grid.IsArranging);
            app.Window.Content = null;
        });
        app.Turn();
        app.Run(() => app.Window.Content = grid);
        app.WaitUntil(() => !grid.IsArranging);
        Assert.AreEqual(20_010, grid.GetItem(0).Value);
        Assert.AreEqual(0, grid.GetItem(19_999).Value);
    }

    [TestMethod]
    public void AWideColumnAtTheEnd_DoesNotHoldTheOthersBack()
    {
        var items = new BindableList<Entry>(Enumerable.Range(0, 100).Select(static i => new Entry(i, i)));
        var grid = new DataGrid<Entry, int>(items, static entry => entry.Number) { FrozenColumnsAtEnd = 1 };
        for (var i = 0; i < 60; i++)
        {
            grid.Columns.Add(new NumberColumn<Entry, int>($"C{i}", static entry => entry.Value) { Width = Track.Fixed(i == 59 ? 250 : 60) });
        }

        using var app = Show(grid, width: 420);
        var viewer = grid.ScrollPart;
        for (var x = 1_000; x < 1_700; x += 10)
        {
            viewer.ScrollTo(new PointF64(x, 0), Motion.None);
            app.Turn();
            Assert.AreEqual(viewer.Offset, ScrollPlaces.ShowMade(viewer.Offset, viewer.MadeRows, viewer.MadeColumns, viewer.Viewport.Size), $"{x}");
        }
    }

    private static DataGrid<Entry, int> Create(BindableList<Entry> items, Action read, bool replaces = false) => new(items, static entry => entry.Number)
    {
        ShowsFooter = true,
        Columns =
        {
            new NumberColumn<Entry, int>("Value", entry =>
            {
                read();
                return entry.Value;
            })
            {
                Summary = NumberSummary.Sum,
                Write = (entry, value) =>
                {
                    if (replaces)
                    {
                        items[items.IndexOf(entry)] = new Entry(entry.Number, value);
                    }
                    else
                    {
                        entry.Value = value;
                    }
                },
            },
            new CheckColumn<Entry>("Done", static entry => entry.IsDone) { Write = static (entry, isDone) => entry.IsDone = isDone },
        },
    };

    private static string GetFooter(DataGrid<Entry, int> grid)
    {
        var semantics = new Semantics();
        grid.FooterPart!.Describe(ref semantics);
        return semantics.Name!;
    }

    private static TestApplication Show(Visual grid, double width = 520)
        => new(
            () => new Window("Test") { Width = width, Height = 300, Content = grid },
            new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });
}
