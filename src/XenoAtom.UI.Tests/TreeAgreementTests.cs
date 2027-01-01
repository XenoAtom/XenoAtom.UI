// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>
/// Changes a tree at random, and compares its rows after each change with those that a simple walk through the items gives: the same items in the same order, on the same level, in the same place among
/// those beside them. The rows of a frame before are used again, so an error in the counts shows at once.
/// </summary>
[TestClass]
public sealed class TreeAgreementTests
{
    private const int ActionsPerLife = 80;

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;
            return Enumerable.Range(first * 10_000, Math.Max(40, actions / ActionsPerLife / 4)).Select(static seed => new object[] { seed });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomChanges_ShowWhatAWalkFinds(int seed)
    {
        var stage = new Stage(seed);
        var done = new StringBuilder();
        using var app = new TestApplication(() => new Window("Test") { Width = 300, Height = 400, Content = stage.Tree });
        stage.Verify(app, "At the start");
        for (var i = 0; i < ActionsPerLife; i++)
        {
            var name = "";
            app.Run(() => name = stage.Act());
            done.AppendLine(name);
            stage.Verify(app, $"Seed {seed}, after action {i}:\n{done}");
        }
    }

    internal sealed class Item(int key)
    {
        public int Key { get; } = key;

        public BindableList<Item>? Children { get; set; } = key % 5 == 4 ? null : [];

        public override string ToString() => $"Item {Key}";
    }

    private sealed class Stage
    {
        private readonly Random _random;
        private readonly BindableList<Item> _roots = [];
        private readonly State<int> _filter = new(0);
        private readonly State<bool> _isSorted = new(false);
        private int _next;

        public Stage(int seed)
        {
            _random = new Random(seed);
            for (var i = 0; i < 6; i++)
            {
                _roots.Add(Make(0));
            }

            Tree = new TreeView<Item, int>(_roots, static item => item.Key, static item => item.Children) { Name = "Tree", ItemText = static item => $"Item {item.Key}", RowHeight = 4, SelectionMode = SelectionMode.Several };
            Tree.Bind.ItemFilter.BindTo(new Computed<Func<Item, bool>?>(() => _filter.Value is > 0 and var rest ? item => item.Key % 7 != rest : null));
            Tree.Bind.ItemOrder.BindTo(new Computed<Comparison<Item>?>(() => _isSorted.Value ? static (a, b) => b.Key.CompareTo(a.Key) : null));
        }

        public TreeView<Item, int> Tree { get; }

        public string Act()
        {
            var changes = _random.Next(4) == 0 ? _random.Next(2, 5) : 1;
            return string.Join(" + ", Enumerable.Range(0, changes).Select(_ => ActOnce()));
        }

        public void Verify(TestApplication app, string when)
        {
            var expected = new List<(Item Item, int Level, int Place, int Count, bool IsOpen)>();
            Walk(_roots, 0);
            app.Run(() =>
            {
                Assert.AreEqual(expected.Count, Tree.ItemCount, when);
                Assert.AreEqual(string.Join(",", expected.Select(static e => e.Item.Key)), string.Join(",", Enumerable.Range(0, Tree.ItemCount).Select(Tree.GetKey)), when);
            });
            foreach (var row in app.FindAll(Role.TreeItem))
            {
                var node = row.Node;
                var found = expected.Find(e => $"Item {e.Item.Key}" == node.Name);
                Assert.IsNotNull(found.Item, $"{node.Name} is no item. {when}");
                Assert.AreEqual(found.Level, node.Level, $"{node.Name}. {when}");
                Assert.AreEqual(new SemanticPosition(found.Place, found.Count), node.Position, $"{node.Name}. {when}");
                Assert.AreEqual(found.IsOpen, (node.States & SemanticStates.Expanded) != 0, $"{node.Name}. {when}");
                Assert.AreEqual(!found.IsOpen && found.Item.Children is { Count: > 0 }, (node.States & SemanticStates.Collapsed) != 0, $"{node.Name}. {when}");
            }

            void Walk(IEnumerable<Item> items, int level)
            {
                if (_filter.Value is > 0 and var rest)
                {
                    items = items.Where(item => item.Key % 7 != rest);
                }

                if (_isSorted.Value)
                {
                    items = items.OrderByDescending(static item => item.Key);
                }

                var list = items.ToList();
                for (var i = 0; i < list.Count; i++)
                {
                    var isOpen = list[i].Children is not null && Tree.Expanded.Contains(list[i].Key);
                    expected.Add((list[i], level, i, list.Count, isOpen && list[i].Children!.Count > 0));
                    if (isOpen)
                    {
                        Walk(list[i].Children!, level + 1);
                    }
                }
            }
        }

        private Item Make(int level)
        {
            var item = new Item(_next++);
            for (var i = _random.Next(4); i > 0 && level < 4 && item.Children is { } children; i--)
            {
                children.Add(Make(level + 1));
            }

            return item;
        }

        private string ActOnce()
        {
            var lists = new List<BindableList<Item>> { _roots };
            var items = new List<Item>();
            Collect(_roots);
            var list = lists[_random.Next(lists.Count)];
            var any = items.Count == 0 ? null : items[_random.Next(items.Count)];
            var at = _random.Next(list.Count + 1);
            var has = at < list.Count;
            switch (_random.Next(15))
            {
                case 0 or 1:
                    list.Insert(at, Make(2));
                    return $"insert at {at}";
                case 2 or 3 when has:
                    var gone = list[at].Key;
                    list.RemoveAt(at);
                    return $"remove {gone}";
                case 4 when has:
                    var to = _random.Next(list.Count);
                    list.Move(at, to);
                    return $"move {at} to {to}";
                case 5 when has:
                    // Another object that is the same item, with the same list.
                    var old = list[at];
                    list[at] = new Item(old.Key) { Children = old.Children };
                    return $"replace {old.Key}";
                case 6 when has:
                    var other = list[at];
                    list[at] = new Item(other.Key) { Children = _random.Next(3) == 0 ? null : new BindableList<Item>([Make(3), Make(3)]) };
                    return $"replace {other.Key} with other children";
                case 7 when list.Count > 1:
                    var turned = list.Reverse().ToList();
                    list.Clear();
                    list.AddRange(turned);
                    return "turn a list around";
                case 8:
                    _filter.Value = _random.Next(3);
                    return $"filter {_filter.Value}";
                case 9:
                    _isSorted.Value = !_isSorted.Value;
                    return "sort";
                case 10 when _random.Next(4) == 0:
                    if (_random.Next(2) == 0)
                    {
                        Tree.Expanded.SetAll();
                        return "open all";
                    }

                    Tree.Expanded.Clear();
                    return "close all";
                case 11 when Tree.ItemCount > 0:
                    try
                    {
                        Tree.GoTo(_random.Next(Tree.ItemCount));
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        // The number is the one of the last frame, and the changes before this one can have taken the row away.
                    }

                    return "go";
                default:
                    if (any is null)
                    {
                        return "nothing";
                    }

                    if (!Tree.Expanded.Remove(any.Key))
                    {
                        Tree.Expanded.Add(any.Key);
                    }

                    return $"open or close {any.Key}";
            }

            void Collect(BindableList<Item> from)
            {
                foreach (var item in from)
                {
                    items.Add(item);
                    if (item.Children is { } children)
                    {
                        lists.Add(children);
                        Collect(children);
                    }
                }
            }
        }
    }
}
