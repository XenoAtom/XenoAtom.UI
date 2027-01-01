// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Benchmarks;

/// <summary>What a tree with 100,000 rows on 50 levels costs in a window of 1920 x 1080, beside a list with as many rows that show the same.</summary>
internal static class Trees
{
    private const int Levels = 50;
    private const int PerLevel = 2000;
    private const double RowHeight = 28;
    private static readonly SizeF64 s_size = new(1920, 1080);

    public static void Run()
    {
        Console.WriteLine("| Change | Update, median | p99 | Frame, median | All, median | p99 | Allocated | Times |");
        Console.WriteLine("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var isTree in new[] { false, true })
        {
            RunScroll(isTree, "one row further", RowHeight);
            RunScroll(isTree, "a page further, so all rows are other ones", 1080);
            RunScroll(isTree, "somewhere else", 777_777);
        }

        Benchmark.Run("List: an item comes in the middle and goes again", 500, s_size, static () =>
        {
            var (view, items) = CreateList();
            var isThere = false;
            return (view, _ => Change(items, items.Count / 2, ref isThere));
        });
        Benchmark.Run("Tree: an item comes on level 25 and goes again", 500, s_size, static () =>
        {
            var (tree, levels) = CreateTree();
            var isThere = false;
            return (tree, _ => Change(levels[25].Children!, 0, ref isThere));
        });
        Benchmark.Run("Tree: an item with 2,000 others closes and opens", 200, s_size, static () =>
        {
            var (tree, levels) = CreateTree();
            var key = levels[^1].Key;
            return (tree, _ =>
            {
                if (!tree.Expanded.Remove(key))
                {
                    tree.Expanded.Add(key);
                }
            });
        });
        Benchmark.Run("Tree: the first item closes and opens, with all 100,000", 20, s_size, static () =>
        {
            var (tree, levels) = CreateTree();
            var key = levels[0].Key;
            return (tree, _ =>
            {
                if (!tree.Expanded.Remove(key))
                {
                    tree.Expanded.Add(key);
                }
            });
        });
    }

    private static void Change(BindableList<Entry> items, int index, ref bool isThere)
    {
        isThere = !isThere;
        if (isThere)
        {
            items.Insert(index, new Entry(-1, null));
        }
        else
        {
            items.RemoveAt(index);
        }
    }

    private static void RunScroll(bool isTree, string name, double step) => Benchmark.Run($"{(isTree ? "Tree" : "List")}: {name}", 1000, s_size, () =>
    {
        ItemsView<Entry, int> view = isTree ? CreateTree().Tree : CreateList().List;
        var offset = 0.0;
        return (view, _ =>
        {
            offset = (offset + step) % ((Levels * PerLevel * RowHeight) - 2000);
            view.ScrollPart.ScrollTo(new PointF64(0, offset), Motion.None);
        });
    });

    private static (ListView<Entry, int> List, BindableList<Entry> Items) CreateList()
    {
        var items = new BindableList<Entry>(Enumerable.Range(0, Levels * PerLevel).Select(static key => new Entry(key, null)));
        return (new ListView<Entry, int>(items, static entry => entry.Key) { ItemContent = static (item, _) => new TextBlock(() => item.Value.Name), RowHeight = RowHeight }, items);
    }

    private static (TreeView<Entry, int> Tree, List<Entry> Levels) CreateTree()
    {
        // In the middle of each level is the item with the next one.
        var levels = new List<Entry>();
        var roots = new BindableList<Entry>();
        var children = roots;
        for (var level = 0; level < Levels; level++)
        {
            var next = new BindableList<Entry>();
            children.AddRange(Enumerable.Range(level * PerLevel, PerLevel).Select(key => new Entry(key, key % PerLevel == PerLevel / 2 && level < Levels - 1 ? next : null)));
            if (level < Levels - 1)
            {
                levels.Add(children[PerLevel / 2]);
            }

            children = next;
        }

        var tree = new TreeView<Entry, int>(roots, static entry => entry.Key, static entry => entry.Children) { ItemContent = static (item, _) => new TextBlock(() => item.Value.Name), RowHeight = RowHeight };
        tree.Expanded.SetAll();
        return (tree, levels);
    }

    private sealed record Entry(int Key, BindableList<Entry>? Children)
    {
        public string Name { get; } = string.Create(CultureInfo.InvariantCulture, $"item {Key}");
    }
}
