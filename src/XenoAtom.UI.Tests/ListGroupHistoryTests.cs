// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.Drawing;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A list with groups that has been through many changes shows the same picture as a new one.</summary>
[TestClass]
public sealed class ListGroupHistoryTests
{
    private readonly record struct Item(int Key, int Value);

    private sealed record Look(Func<Item, bool>? Filter, Comparison<Item>? Order, Func<Item, string>? Group, Comparison<string>? GroupOrder);

    public static IEnumerable<object[]> Seeds => Enumerable.Range(0, 24).Select(static seed => new object[] { seed });

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void AListWithAHistory_LooksLikeANewOne(int seed)
    {
        var random = new Random(seed);
        var next = 0;
        var items = new BindableList<Item>(Enumerable.Range(0, random.Next(60)).Select(_ => NewItem()));
        var look = NewLook();
        var hasHeight = random.Next(2) == 0;
        var threads = random.Next(2) == 0 ? TestThreads.One : TestThreads.Two;
        var list = Create(items, look, hasHeight);
        var steps = new List<string>();
        using var app = new TestApplication(() => new Window("Test") { Width = 260, Height = 200, Content = list }, new TestOptions { Threads = threads });
        for (var turn = 0; turn < 25; turn++)
        {
            Item? current = list.TryGetCurrent(out var before) ? before : null;
            app.Run(() =>
            {
                for (var i = random.Next(1, 4); i > 0; i--)
                {
                    Act();
                }
            });
            app.FinishMotion();
            var log = $"seed {seed}: {string.Join(", ", steps)}";

            // What is current stays it, as long as it is there.
            if (current is { } item && !steps.Contains("go now") && list.CurrentIndex >= 0 && items.Any(other => other.Key == item.Key) && (look.Filter?.Invoke(items.First(other => other.Key == item.Key)) ?? true))
            {
                Assert.IsTrue(list.TryGetCurrent(out var after) && after.Key == item.Key, $"{item} is current, then {after} at {list.CurrentIndex}. {log}");
            }

            var expected = ShowNew([.. items], look, hasHeight, list.CurrentIndex, [.. list.Selection.Keys], list.ScrollPart.Offset);
            Assert.AreEqual(expected.RowCount, list.RowCount, log);
            Assert.AreEqual(expected.Offset, list.ScrollPart.Offset, log);
            Assert.AreEqual(expected.Tree, Describe(app), log);
            var difference = BitmapComparison.Compare(expected.Picture, app.Capture());
            Assert.IsTrue(difference.IsEqual, $"{difference} Offset {list.ScrollPart.Offset}. {log}");
            steps.RemoveAll(static step => step == "go now");
            steps.Add("|");
        }

        void Act()
        {
            var at = random.Next(items.Count + 1);
            switch (random.Next(11))
            {
                case 0 or 1:
                    steps.Add($"insert {at}");
                    items.Insert(at, NewItem());
                    break;
                case 2 or 3 when at < items.Count:
                    steps.Add($"remove {at}");
                    items.RemoveAt(at);
                    break;
                case 4 when at < items.Count:
                    steps.Add($"value {at}");
                    items[at] = items[at] with { Value = random.Next(100) };
                    break;
                case 5 when at < items.Count:
                    var to = random.Next(items.Count);
                    steps.Add($"move {at} to {to}");
                    items.Move(at, to);
                    break;
                case 6:
                    look = NewLook();
                    steps.Add($"look {look.Filter is not null} {look.Order is not null} {look.Group is not null} {look.GroupOrder is not null}");
                    list.ItemFilter = look.Filter;
                    list.ItemOrder = look.Order;
                    list.ItemGroup = look.Group;
                    list.GroupOrder = look.GroupOrder;
                    break;
                case 7 when list.RowCount > 0:
                    // This makes the list take the changes before.
                    list.IndexOf(-1);
                    var row = random.Next(Math.Max(1, list.RowCount));
                    steps.Add("go now");
                    steps.Add($"go to {row}");
                    if (list.RowCount > 0)
                    {
                        list.GoTo(row);
                    }

                    break;
                case 8 when items.Count > 40:
                    steps.Add("clear");
                    items.Clear();
                    break;
                default:
                    var offset = random.Next(60) * 28;
                    steps.Add($"scroll {offset}");
                    list.ScrollPart.Offset = new PointF64(0, offset);
                    break;
            }
        }

        Item NewItem() => new(next++, random.Next(100));

        Look NewLook() => new(
            random.Next(3) == 0 ? static item => item.Value % 3 != 0 : null,
            random.Next(2) == 0 ? static (a, b) => a.Value.CompareTo(b.Value) : null,
            random.Next(4) != 0 ? static item => $"G{item.Value / 12}" : null,
            random.Next(3) == 0 ? static (a, b) => string.CompareOrdinal(b, a) : null);
    }

    // A thread can run one application at a time, so the new list has a thread of its own.
    private static (int RowCount, PointF64 Offset, string Tree, Bitmap Picture) ShowNew(Item[] items, Look look, bool hasHeight, int current, int[] selected, PointF64 offset)
    {
        (int, PointF64, string, Bitmap) result = default;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var list = Create(new BindableList<Item>(items), look, hasHeight);
                using var app = new TestApplication(() => new Window("Test") { Width = 260, Height = 200, Content = list });
                app.Run(() =>
                {
                    if (current >= 0)
                    {
                        list.GoTo(current);
                    }

                    list.Selection.Clear();
                    list.Selection.Add(selected);
                });
                app.Run(() => list.ScrollPart.Offset = offset);
                app.FinishMotion();
                result = (list.RowCount, list.ScrollPart.Offset, Describe(app), app.Capture());
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });
        thread.Start();
        thread.Join();
        return error is null ? result : throw new InvalidOperationException("The new list has failed.", error);
    }

    private static string Describe(TestApplication app)
        => string.Join('\n', app.Inspector.Capture(default).Nodes.Where(static node => node.Role is Accessibility.Role.List or Accessibility.Role.ListItem or Accessibility.Role.Heading && node.IsVisible).Select(static node => $"{node.Role} {node.Name} {node.Position} {node.ItemCount} {node.States} {node.Bounds}"));

    private static ListView<Item, int> Create(BindableList<Item> items, Look look, bool hasHeight)
        => new(items, static item => item.Key)
        {
            ItemContent = static (item, _) => new TextBlock(() => $"{item.Value.Key}: {item.Value.Value}"),
            ItemFilter = look.Filter,
            ItemOrder = look.Order,
            ItemGroup = look.Group,
            GroupOrder = look.GroupOrder,
            RowMotion = Motion.None,
            RowHeight = hasHeight ? 28 : double.NaN,
        };
}
