// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A search in a tree. After each random change the rows are those that a walk over the items finds, and what somebody has opened and closed stays so.</summary>
[TestClass]
public sealed class TreeSearchTests
{
    private const int ActionsPerLife = 60;

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;
            return Enumerable.Range(first * 10_000, Math.Max(30, actions / ActionsPerLife / 4)).Select(static seed => new object[] { seed });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomChanges_ShowWhatAWalkFinds(int seed)
    {
        var random = new Random(seed);
        var next = 0;
        var roots = new BindableList<Item>();
        for (var i = 0; i < 6; i++)
        {
            roots.Add(Make(0));
        }

        var tree = new TreeView<Item, int>(roots, static item => item.Key, static item => item.Children) { Name = "Tree", ItemText = static item => $"Item {item.Key}", RowHeight = 4, FilterMode = TreeFilterMode.WithParents };
        int? search = null;
        var (open, parents) = (new HashSet<int>(), new HashSet<int>());
        var done = new StringBuilder();
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = tree });
        for (var i = 0; i < ActionsPerLife; i++)
        {
            app.Run(Act);
            Verify($"Seed {seed}, after action {i}:\n{done}");
        }

        void Act()
        {
            var lists = All(roots).Select(static item => item.Children).Append(roots).ToList();
            var list = lists[random.Next(lists.Count)];
            var index = random.Next(list.Count + 1);
            switch (random.Next(10))
            {
                case 0 or 1:
                    search = random.Next(3) == 0 ? null : random.Next(7);
                    done.AppendLine($"look for {search}");
                    var wanted = search;
                    tree.ItemFilter = wanted is null ? null : item => item.Value == wanted;
                    (open, parents) = ([], []);
                    break;
                case 2 or 3 when index < list.Count:
                    done.AppendLine($"remove {list[index].Key}");
                    list.RemoveAt(index);
                    break;
                case 4 or 5 when index < list.Count:
                    list[index] = list[index] with { Value = random.Next(7) };
                    done.AppendLine($"{list[index].Key} gets {list[index].Value}");
                    break;
                case 6 or 7 when tree.ItemCount > 0:
                    var row = random.Next(tree.ItemCount);
                    var item = tree.GetItem(row);
                    var keys = search is null ? tree.Expanded.Keys.ToHashSet() : open;
                    var opens = !keys.Contains(item.Key);
                    if (item.Children.Count > 0 && tree.Rows.Find(row) is { } shown)
                    {
                        done.AppendLine($"{(opens ? "open" : "close")} {item.Key}");
                        Assert.IsTrue(((ITree)tree).Open(shown, opens));
                        if (search is not null)
                        {
                            _ = opens ? open.Add(item.Key) : open.Remove(item.Key);
                        }
                    }

                    break;
                default:
                    var made = Make(3);
                    done.AppendLine($"add {made.Key}");
                    list.Insert(index, made);
                    break;
            }
        }

        void Verify(string when)
        {
            var now = new HashSet<int>();
            _ = FindParents(roots, now);
            if (search is not null)
            {
                open.UnionWith(now.Except(parents));
                parents = now;
            }

            var expected = new List<int>();
            Walk(roots, isInMatch: false, expected);
            app.Run(() => Assert.AreEqual(string.Join(",", expected), string.Join(",", Enumerable.Range(0, tree.ItemCount).Select(tree.GetKey)), when));
            app.Turn();
        }

        bool FindParents(IEnumerable<Item> items, HashSet<int> found)
        {
            var hasAny = false;
            foreach (var item in items)
            {
                var hasInside = FindParents(item.Children, found);
                if (hasInside)
                {
                    found.Add(item.Key);
                }

                hasAny |= hasInside || item.Value == search;
            }

            return hasAny;
        }

        void Walk(IEnumerable<Item> items, bool isInMatch, List<int> rows)
        {
            foreach (var item in items)
            {
                var isMatch = isInMatch || search is null || item.Value == search;
                if (isMatch || parents.Contains(item.Key))
                {
                    rows.Add(item.Key);
                    if (search is null ? tree.Expanded.Contains(item.Key) : open.Contains(item.Key))
                    {
                        Walk(item.Children, isMatch, rows);
                    }
                }
            }
        }

        Item Make(int level)
        {
            var item = new Item(next++, random.Next(7), []);
            for (var i = random.Next(4); i > 0 && level < 4; i--)
            {
                item.Children.Add(Make(level + 1));
            }

            return item;
        }
    }

    private static IEnumerable<Item> All(IEnumerable<Item> items) => items.SelectMany(static item => All(item.Children).Prepend(item));

    internal sealed record Item(int Key, int Value, BindableList<Item> Children);
}
