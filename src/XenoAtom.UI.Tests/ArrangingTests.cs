// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Very many items that are sorted, filtered and grouped in parts, while the window goes on.</summary>
[TestClass]
public sealed class ArrangingTests
{
    private sealed record Item(int Number, int Value, int Group)
    {
        public string Name { get; } = string.Create(CultureInfo.InvariantCulture, $"{(char)('a' + (Value * 7 % 26))}{Value:0000}");
    }

    public static IEnumerable<object[]> Seeds => Enumerable.Range(RandomTests.Settings.Seed * 1000, 60).Select(static seed => new object[] { seed });

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void ChangesWhileItWorks_AreInTheResult(int seed)
    {
        var random = new Random(seed);
        var next = 0;
        using var app = TestApplication.Show(new TextBlock("Nothing"));
        var items = new BindableList<Item>(Enumerable.Range(0, 200).Select(_ => Create()));
        var view = new ViewedItems<Item>(new ListItems<Item>(items)) { Application = app.Application, AtOnce = seed % 3 == 0 ? 150 : 0 };
        var position = 0L;
        for (var turn = 0; turn < 30; turn++)
        {
            // With keys another thread sorts, and with an order of the app this one.
            var (isDescending, hasKeys, hasGroups) = (random.Next(2) == 0, random.Next(3) > 0, random.Next(3) == 0);
            Comparison<Item> order = isDescending ? static (a, b) => b.Value.CompareTo(a.Value) : static (a, b) => a.Value.CompareTo(b.Value);
            Func<Item, bool>? filter = random.Next(3) == 0 ? null : static item => item.Group != 1;
            view.Set(new ItemsQuery<Item>(filter, order, hasGroups ? static item => $"g{item.Group}" : null, null, CultureInfo.InvariantCulture, turn, hasKeys ? () => [new ValueKeys<Item, int>(static item => item.Value, null, isDescending)] : null), closed: null);
            for (var step = random.Next(5); step > 0; step--)
            {
                _ = view.TryGetChanges(ref position, out _);
                Read();
                for (var i = random.Next(4); i > 0; i--)
                {
                    Change();
                }

                if (random.Next(2) == 0)
                {
                    // A part of the work, which can be all of it.
                    app.Turn();
                }
            }

            app.WaitUntil(() =>
            {
                _ = view.TryGetChanges(ref position, out _);
                Read();
                return !view.IsArranging;
            });
            var expected = items.Where(item => filter?.Invoke(item) != false);
            expected = isDescending ? expected.OrderByDescending(static item => item.Value) : expected.OrderBy(static item => item.Value);
            expected = hasGroups ? expected.GroupBy(static item => item.Group).OrderBy(static group => group.Key).SelectMany(static group => group) : expected;
            Assert.AreSequenceEqual(expected, Enumerable.Range(0, view.ItemCount).Select(view.GetItem), $"turn {turn}");
        }

        // Each row that the list can ask for is there at any time.
        void Read()
        {
            for (var i = 0; i < view.Count; i++)
            {
                if (!view.IsHeader(i))
                {
                    Assert.IsNotNull(view[i]);
                }
            }
        }

        Item Create() => new(next++, random.Next(40), random.Next(3));

        void Change()
        {
            var count = Math.Min(1 + random.Next(random.Next(4) == 0 ? 120 : 4), items.Count);
            var index = items.Count == 0 ? 0 : random.Next(items.Count - count + 1);
            switch (random.Next(5))
            {
                case 0 when items.Count > 0:
                    items.RemoveRange(index, count);
                    break;
                case 1 when items.Count > 0:
                    items.Move(index, random.Next(items.Count));
                    break;
                case 2 when items.Count > 0:
                    items[index] = Create();
                    break;
                default:
                    for (var (i, place) = (random.Next(60), random.Next(items.Count + 1)); i >= 0; i--)
                    {
                        items.Insert(place, Create());
                    }

                    break;
            }
        }
    }

    [TestMethod]
    public void AGrid_ShowsItsFormerRows_UntilTheNewOrderIsThere()
    {
        var items = new BindableList<Item>(Enumerable.Range(0, 20_000).Select(static i => new Item(i, i * 7919 % 20_011, i % 3)));
        var grid = CreateGrid(items);
        using var app = TestApplication.Show(grid);
        Assert.IsFalse(grid.IsArranging);
        Assert.AreEqual(0, grid.GetItem(0).Number);

        // In this frame nothing has moved yet.
        grid.Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: true));
        grid.GoTo(0);
        Assert.IsTrue(grid.IsArranging);
        Assert.AreEqual(20_000, grid.RowCount);
        Assert.AreEqual(0, grid.GetItem(0).Number);
        app.WaitUntil(() => !grid.IsArranging);
        Assert.AreEqual(20_010, grid.GetItem(0).Value);

        // The current item has its place in the new order.
        Assert.IsTrue(grid.TryGetCurrent(out var current));
        Assert.AreEqual(0, current.Number);
        Assert.AreEqual(19_999, grid.CurrentIndex);

        // Changes of a few are there in the next frame.
        app.Run(() => items[0] = items[0] with { Value = 30_000 });
        Assert.IsFalse(grid.IsArranging);
        Assert.AreEqual(0, grid.GetItem(0).Number);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheRowsThatAreSeen_AreFoundWithoutTheKeysOfAllItems(bool isHidden)
    {
        var asked = 0;
        var items = new BindableList<Item>(Enumerable.Range(0, 20_000).Select(static i => new Item(i, i * 7919 % 20_011, i % 3)));
        var grid = new DataGrid<Item, int>(items, item =>
        {
            asked++;
            return item.Number;
        })
        {
            Columns = { new NumberColumn<Item, int>("Value", static item => item.Value) },
        };
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.GoTo(3));
        asked = 0;
        app.Run(() =>
        {
            // The current item and others on the screen stay, or go with the filter.
            grid.ItemFilter = isHidden ? static item => item.Group == 1 : static item => item.Group == 0;
            grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: true));
        });
        app.WaitUntil(() => !grid.IsArranging);
        Assert.IsLessThan(2000, asked);
        Assert.AreEqual(!isHidden, grid.TryGetCurrent(out var current) && current.Number == 3);
    }

    [TestMethod]
    public void AnotherFilter_GivesUpTheFormerOne()
    {
        var asked = 0;
        var items = new BindableList<Item>(Enumerable.Range(0, 20_000).Select(static i => new Item(i, i, i % 3)));
        var grid = CreateGrid(items);
        using var app = TestApplication.Show(grid);
        grid.ItemFilter = item => ++asked > 0 && item.Group == 1;
        grid.GoTo(0);
        Assert.IsTrue(grid.IsArranging);
        grid.ItemFilter = static item => item.Value >= 19_990;
        grid.GoTo(0);
        var last = asked;
        app.WaitUntil(() => !grid.IsArranging);
        Assert.AreEqual(last, asked);
        Assert.AreEqual(10, grid.ItemCount);

        // Without a filter all are there at once.
        grid.ItemFilter = null;
        app.Turn();
        Assert.IsFalse(grid.IsArranging);
        Assert.AreEqual(20_000, grid.ItemCount);
    }

    [TestMethod]
    public void AListThatHasShownNothingYet_IsNotEmpty()
    {
        var items = new BindableList<Item>(Enumerable.Range(0, 20_000).Select(static i => new Item(i, i * 7919 % 20_011, i % 3)));
        var grid = CreateGrid(items);
        var emptyCount = 0;
        grid.EmptyContent = () =>
        {
            emptyCount++;
            return new TextBlock("Nothing");
        };
        grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: false));
        using var app = TestApplication.Show(grid);
        app.WaitUntil(() => !grid.IsArranging);
        Assert.AreEqual(0, emptyCount);
        Assert.AreSequenceEqual(items.Select(static item => item.Name).Order(StringComparer.InvariantCultureIgnoreCase).Take(50), Enumerable.Range(0, 50).Select(i => grid.GetItem(i).Name));
    }

    [TestMethod]
    public void AList_MakesItsEmptyContentOnlyWhenItIsEmpty()
    {
        var items = new BindableList<string>(["One"]);
        var emptyCount = 0;
        var list = new ListView<string, string>(items, static item => item)
        {
            EmptyContent = () =>
            {
                emptyCount++;
                return new TextBlock("Nothing");
            },
        };
        using var app = TestApplication.Show(list);
        Assert.AreEqual(0, emptyCount);
        app.Run(items.Clear);
        Assert.AreEqual(1, emptyCount);
        Assert.IsNotNull(app.Find(Role.Text, "Nothing"));
    }

    [TestMethod]
    public void TheTitleAndTheList_SayThatTheOrderIsNotThereYet()
    {
        var items = new BindableList<Item>(Enumerable.Range(0, 20_000).Select(static i => new Item(i, i * 7919 % 20_011, i % 3)));
        var grid = CreateGrid(items);
        using var app = TestApplication.Show(grid);
        var titles = app.FindAll<DataGridTitle>();
        app.Run(() => grid.Sorts.Add(new DataGridSort(grid.Columns[1], IsDescending: false)));
        app.WaitUntil(() =>
        {
            Assert.IsFalse(titles[0].Visual.IsArranging);
            Assert.AreEqual(grid.IsArranging, titles[1].Visual.IsArranging);
            return !grid.IsArranging;
        });
        grid.Sorts.Clear();
        grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: false));
        grid.GoTo(0);
        Assert.IsTrue(grid.IsArranging && titles[0].Visual.IsArranging);
        app.WaitUntil(() => !grid.IsArranging);
        Assert.IsFalse(titles[0].Visual.IsArranging);
    }

    [TestMethod]
    public void TheTotalOfVeryManyItems_IsReadInParts()
    {
        var asked = 0;
        var items = new BindableList<Item>(Enumerable.Range(0, 300_000).Select(static i => new Item(i, 1, 0)));
        var grid = new DataGrid<Item, int>(items, static item => item.Number)
        {
            ShowsFooter = true,
        };
        grid.Columns.Add(new NumberColumn<Item, int>("Value", item =>
        {
            asked++;
            return item.Value;
        })
        {
            Summary = NumberSummary.Sum,
        });
        using var app = TestApplication.Show(grid);
        app.WaitUntil(() => GetText() is "Value: 300000");

        // A change reads only what is beside it.
        asked = 0;
        app.Run(() => items[150_000] = new Item(-1, 3, 0));
        app.WaitUntil(() => GetText() is "Value: 300002");
        Assert.IsLessThan(3000, asked);

        string GetText()
        {
            var semantics = new Semantics();
            grid.FooterPart!.Describe(ref semantics);
            return semantics.Name!;
        }
    }

    [TestMethod]
    public void AnError_ComesWhereItAlwaysCame()
    {
        var items = new BindableList<Item>(Enumerable.Range(0, 20_000).Select(static i => new Item(i, i, 0)));
        var grid = CreateGrid(items);
        using var app = TestApplication.Show(grid);
        grid.ItemFilter = static item => item.Number == 15_000 ? throw new NotSupportedException("No") : true;
        Assert.ThrowsExactly<NotSupportedException>(() => app.WaitUntil(() => !grid.IsArranging));
    }

    [TestMethod]
    public void ASortInParts_IsTheSameAsInOnePiece()
    {
        var random = new Random(5);
        for (var count = 0; count < 300; count += 1 + (count / 9))
        {
            var values = Enumerable.Range(0, count).Select(_ => random.Next(20)).ToArray();
            var comparer = new ByValue(values);
            using var sort = new PartialSort<ByValue>(count);
            sort.Begin();
            for (var i = 0; i < count; i++)
            {
                sort.Numbers[i] = i;
            }

            var parts = 0;
            while (!sort.TryRun(ref comparer, WorkLimit.After(TimeSpan.Zero)))
            {
                parts++;
            }

            Assert.IsTrue(count < 200 || parts > 1);
            Assert.AreSequenceEqual(Enumerable.Range(0, count).OrderBy(i => values[i]), sort.Numbers.ToArray());
        }
    }

    private static DataGrid<Item, int> CreateGrid(BindableList<Item> items) => new(items, static item => item.Number)
    {
        Name = "Items",
        Width = 300,
        Height = 300,
        Columns =
        {
            new TextColumn<Item>("Name", static item => item.Name),
            new NumberColumn<Item, int>("Value", static item => item.Value),
        },
    };

    private readonly struct ByValue(int[] values) : IComparer<int>
    {
        public int Compare(int a, int b) => values[a].CompareTo(values[b]);
    }
}
