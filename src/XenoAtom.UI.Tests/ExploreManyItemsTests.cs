// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Layout;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Random actions with so many items that another thread sorts them: each run has to go the same way.</summary>
[TestClass]
public sealed class ExploreManyItemsTests
{
    private const int Count = 60_000;

    [TestMethod]
    public void ATurnOfRandomActions_EndsWithTheOrder_OfAnotherThread()
    {
        var grid = CreateGrid();
        using var app = new TestApplication(() => new Window("Numbers") { Content = grid }) { WaitsForOtherWork = true };
        for (var i = 0; i < 4; i++)
        {
            app.Application.Dispatcher.Post(() =>
            {
                grid.Sorts.Clear();
                grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: i % 2 == 0));
            });
            app.Turn();
            Assert.IsFalse(grid.IsArranging);
            Assert.AreEqual(0, app.Application.Loop.OtherWork);
        }

        Assert.Contains("Row \"Number 0, 0\"", app.GetTree());
    }

    [TestMethod]
    public void AFooterThatIsNotShown_ReadsNoItem()
    {
        var reads = 0;
        var grid = CreateGrid(() => reads++);
        using var app = TestApplication.Show(grid);
        app.GetTree();
        var before = reads;
        Assert.IsLessThan(Count / 10, before);

        app.Run(() => grid.ShowsFooter = true);
        Assert.Contains("Value: ", app.GetTree());
        Assert.IsGreaterThanOrEqualTo(Count, reads - before);

        app.Run(() => grid.ShowsFooter = false);
        Assert.DoesNotContain("Value: ", app.GetTree());
    }

    private static DataGrid<int, int> CreateGrid(Action? onRead = null) => new(new BindableList<int>(Enumerable.Range(1, Count)), static number => number)
    {
        Name = "Numbers",
        Columns =
        {
            new TextColumn<int>("Name", static number => $"Number {number * 7919L % Count}") { Width = Track.Share(1) },
            new NumberColumn<int, int>("Value", number =>
            {
                onRead?.Invoke();
                return number * 31 % 1000;
            }) { Summary = NumberSummary.Sum },
        },
    };
}
