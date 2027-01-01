// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

/// <summary>What a list shows of its items with a filter and an order: the same as a new list would show, after whatever has changed.</summary>
[TestClass]
public sealed class ViewedItemsTests
{
    public static IEnumerable<object[]> Seeds => Enumerable.Range(RandomTests.Settings.Seed * 1000, 200).Select(static seed => new object[] { seed });

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomChanges_ShowWhatANewViewShows(int seed)
    {
        var random = new Random(seed);
        var next = 0;
        var hasGroups = seed % 2 == 1;
        var closed = seed % 4 == 3 ? new ItemSelection<string>() : null;
        var items = new BindableList<Item>(Enumerable.Range(0, random.Next(40)).Select(_ => Create()));
        var view = new ViewedItems<Item>(new ListItems<Item>(items));
        var followed = new List<Item>();
        var position = 0L;
        var query = default(ItemsQuery<Item>);
        for (var turn = 0; turn < 40; turn++)
        {
            if (turn == 0 || random.Next(12) == 0)
            {
                query = new ItemsQuery<Item>(random.Next(3) == 0 ? null : static item => item.Group != 1, random.Next(3) == 0 ? null : static (a, b) => a.Value.CompareTo(b.Value), hasGroups ? static item => $"g{item.Value / 4}" : null, null, CultureInfo.InvariantCulture, turn);
                view.Set(query, closed);
            }

            for (var i = random.Next(3); closed is not null && i > 0; i--)
            {
                Turn(closed);
            }

            for (var i = random.Next(4); i > 0; i--)
            {
                Change();
            }

            var last = position;
            if (view.TryGetChanges(ref position, out var changes))
            {
                // The header of a closed group can have another number of items, and no row comes or goes.
                Assert.IsTrue(changes.Length > 0 ? position != last : position == last || closed is not null);
                foreach (var change in changes)
                {
                    // The list follows the changes with what is there after the last one, as the rows do.
                    Follow(followed, change);
                }

                Assert.HasCount(view.Count, followed);
                for (var i = 0; i < followed.Count; i++)
                {
                    Assert.IsTrue(followed[i] is null || followed[i] == Get(i) || (followed[i].Number < 0 && view.IsHeader(i) && followed[i].Value == Get(i).Value), $"{i} in turn {turn}");
                }
            }

            var expected = items.Where(item => query.Filter?.Invoke(item) != false);
            expected = query.Order is null ? expected : expected.OrderBy(static item => item.Value);
            if (query.Group is not null)
            {
                // Ten is before two for the names.
                expected = expected.GroupBy(static item => $"g{item.Value / 4}").OrderBy(static group => group.Key, StringComparer.Ordinal).SelectMany(group => (closed?.Contains(group.Key) == true ? [] : group.AsEnumerable()).Prepend(new Item(-group.Count(), group.First().Value / 4, 0)));
            }

            followed = [.. Enumerable.Range(0, view.Count).Select(Get)];
            Assert.AreSequenceEqual(expected, followed, $"turn {turn}");
            for (var (i, before) = (0, 0); i < view.Count; i++)
            {
                Assert.AreEqual(before, view.GetItemsBefore(i));
                if (!view.IsHeader(i))
                {
                    Assert.AreEqual(i, view.GetRow(before++));
                }
                else if (view.FindGroup(i) is ({ IsClosed: true } group, _, _))
                {
                    // An item without a row is at the header.
                    Assert.AreEqual(i, view.FindHeader(group.Name));
                    for (var item = 0; item < group.Count; item++)
                    {
                        Assert.AreEqual(i, view.GetRow(before));
                        Assert.AreEqual(group.Name, $"g{view.GetItem(before++).Value / 4}");
                    }
                }
            }

            Assert.AreEqual(items.Count(item => query.Filter?.Invoke(item) != false), view.ItemCount);
        }

        void Turn(ItemSelection<string> groups)
        {
            var name = $"g{random.Next(5)}";
            switch (random.Next(8))
            {
                case 0:
                    groups.SetAll();
                    break;
                case 1:
                    groups.Clear();
                    break;
                case var _ when !groups.Remove(name):
                    groups.Add(name);
                    break;
            }
        }

        // A header stands for the number of its items.
        Item Get(int index) => view.IsHeader(index) && view.FindGroup(index) is var (group, _, _) ? new Item(-group.Count, int.Parse(group.Name[1..], CultureInfo.InvariantCulture), 0) : view[index];

        Item Create() => new(next++, random.Next(20), random.Next(3));

        void Change()
        {
            var count = Math.Min(1 + random.Next(random.Next(4) == 0 ? 90 : 4), items.Count);
            var index = items.Count == 0 ? 0 : random.Next(items.Count - count + 1);
            switch (random.Next(6))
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
                case 3 when items.Count > 0:
                    (items[index], items[^1]) = (items[^1], items[index]);
                    break;
                case 4:
                    items.AddRange(Enumerable.Range(0, 1 + random.Next(5)).Select(_ => Create()));
                    break;
                default:
                    items.Insert(random.Next(items.Count + 1), Create());
                    break;
            }
        }
    }

    [TestMethod]
    public void AChangeOfOneItem_LooksOnlyAtThisOne()
    {
        var asked = 0;
        var items = new BindableList<Item>(Enumerable.Range(0, 1000).Select(static i => new Item(i, i, 0)));
        var view = new ViewedItems<Item>(new ListItems<Item>(items));
        view.Set(new ItemsQuery<Item>(_ => ++asked > 0, static (a, b) => a.Value.CompareTo(b.Value), null, null, null, 0), closed: null);
        var position = 0L;
        Assert.IsFalse(view.TryGetChanges(ref position, out _));
        Assert.AreEqual(1000, asked);
        items[10] = new Item(10, 500, 0);
        Assert.IsTrue(view.TryGetChanges(ref position, out var changes));
        Assert.AreEqual(1001, asked);
        Assert.AreEqual(new ListChange(ListChangeKind.Move, 499, 1, 10), changes[0]);
        items.Add(new Item(1000, 2, 0));
        Assert.IsTrue(view.TryGetChanges(ref position, out changes));
        Assert.AreEqual(1002, asked);
        Assert.AreSequenceEqual([new ListChange(ListChangeKind.Insert, 3, 1, 0)], changes.ToArray());
    }

    /// <summary>Follows a change. What is new is not known.</summary>
    private static void Follow(List<Item> items, in ListChange change)
    {
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                items.InsertRange(change.Index, new Item[change.Count]);
                break;
            case ListChangeKind.Remove:
                items.RemoveRange(change.Index, change.Count);
                break;
            case ListChangeKind.Move:
                var moved = items[change.OldIndex];
                items.RemoveAt(change.OldIndex);
                items.Insert(change.Index, moved);
                break;
            default:
                for (var i = 0; i < change.Count; i++)
                {
                    items[change.Index + i] = null!;
                }

                break;
        }
    }

    private sealed record Item(int Number, int Value, int Group);
}
