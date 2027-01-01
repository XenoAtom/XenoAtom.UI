// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// A list with rows of different heights that stands at its end. With a scale of 1.5 the places of the rows are thirds of a unit, so a number that was calculated in two ways can differ by a very
/// small part of a pixel. Each test tries many heights, because only some of them give such a number.
/// </summary>
[TestClass]
public sealed class ListEndTests
{
    /// <summary>All items go and others come in one turn, while the list rests at its end. It does not go to the new end, which is far away.</summary>
    [TestMethod]
    public void OtherItems_HaveRowsWhereTheListIs()
    {
        for (var count = 20; count < 60; count++)
        {
            var (app, list, items) = Create(count);
            using (app)
            {
                app.Run(() =>
                {
                    items.Clear();
                    items.AddRange(Enumerable.Range(1000 + count, 150));
                });
                app.Turn();
                VerifyRows(list, $"{count} items");
                Assert.IsLessThan(list.ScrollPart.MaxOffset.Y - 1000, GetSeen(list), $"{count} items");
            }
        }
    }

    /// <summary>Items come before and after what the user sees. The row that was seen first keeps its place, because the list was not on its way to the end.</summary>
    [TestMethod]
    public void ItemsAroundTheLastOnes_LeaveThemWhereTheyAre()
    {
        for (var count = 20; count < 60; count++)
        {
            var (app, list, items) = Create(count);
            using (app)
            {
                var last = items[^1];
                var before = list.Rows.GetPlace(items.Count - 1).Top - GetSeen(list);
                app.Run(() =>
                {
                    for (var i = 0; i < 30; i++)
                    {
                        items.Insert(i, 1000 + count + i);
                    }

                    items.AddRange(Enumerable.Range(2000 + count, 30));
                });
                app.Turn();
                VerifyRows(list, $"{count} items");
                Assert.AreEqual(before, list.Rows.GetPlace(list.IndexOf(last)).Top - GetSeen(list), .01, $"{count} items");
            }
        }
    }

    /// <summary>Makes a list that has gone to its end, and whose offsets have counted from several places since then.</summary>
    private static (TestApplication App, ListView<int, int> List, BindableList<int> Items) Create(int count)
    {
        var items = new BindableList<int>(Enumerable.Range(0, count));
        var list = new ListView<int, int>(items, static item => item) { ItemContent = static (item, _) => new TextBlock(() => $"{item.Value}").Height(() => (42 + (item.Value * 5 % 7 * 8)) / 1.5), Width = 160, Height = 200 };
        var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 300, Content = list }, 1.5);
        app.Run(() => list.ScrollTo(count - 1, Motion.None));
        app.Turn();
        for (var i = 0; i < 3; i++)
        {
            app.Run(() => items.Insert(0, 100 + (count * (i + 1))));
            app.Turn();
        }

        app.Run(() => list.ScrollPart.Offset = list.ScrollPart.MaxOffset);
        app.Turn();
        app.FinishMotion();
        VerifyRows(list, $"{count} items at first");
        return (app, list, items);
    }

    /// <summary>Checks that there is a row at each place that is seen.</summary>
    private static void VerifyRows(ListView<int, int> list, string message)
    {
        var (seen, viewport, rows) = (GetSeen(list), list.ScrollPart.Viewport.Height, list.Rows);
        var last = rows.FindIndex(seen + viewport - 1);
        for (var index = rows.FindIndex(seen + 1); index <= last; index++)
        {
            Assert.IsNotNull(rows.Find(index), $"{message}: item {index} of {rows.Count} has no row. Seen from {seen} on, offset {list.ScrollPart.Offset.Y} of {list.ScrollPart.MaxOffset.Y}.");
        }
    }

    private static double GetSeen(ListView<int, int> list) => list.ScrollPart.Scroller!.GetOffsetOnWay().Y;
}
