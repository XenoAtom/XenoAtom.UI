// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Trees whose items have the same key for a moment, or whose pages come back with other items.</summary>
[TestClass]
public sealed class TreeSafetyTests
{
    private sealed record Node(string Key, BindableList<Node>? Nodes = null);

    [TestMethod]
    public void APageThatComesBack_ClosesAllItemsThatHaveGone()
    {
        string[] names = ["k1", "k2", "k3"];
        var lists = new Dictionary<string, BindableList<Node>>();
        var items = new PagedItems<Node>((request, _) => Task.FromResult(new Page<Node>(
            [.. Enumerable.Range(request.Start, Math.Min(request.Count, 300 - request.Start)).Select(i => i < 3 ? new Node(names[i], names[i][0] == 'k' ? GetNodes(names[i]) : null) : new Node($"n{i}"))], 300))) { PageSize = 10, KeptPages = 1 };
        var tree = new TreeView<Node, string>(items, static node => node.Key, static node => node.Nodes) { Name = "Tree", ItemText = static node => node.Key };
        using var app = Show(tree);
        app.WaitUntil(() => tree.ItemCount == 300);
        app.Run(() => tree.Expanded.Add(["k1", "k2", "k3"]));
        app.Turn();
        Assert.AreEqual(303, tree.ItemCount);

        // All the way to the end, until the first page has gone. Then the server has others there.
        foreach (var row in (int[])[100, 200, 300])
        {
            app.Run(() => tree.ScrollTo(row, Motion.None));
            app.Turn();
        }

        Assert.AreEqual(303, tree.ItemCount);
        names = ["x1", "x2", "k3"];
        app.Run(() => tree.ScrollTo(0, Motion.None));
        app.WaitUntil(() => GetNames(app)[0] == "x1");
        Assert.AreEqual(301, tree.ItemCount);
        Assert.AreSequenceEqual(["x1", "x2", "k3", "k3/in", "n3"], GetNames(app)[..5]);

        BindableList<Node> GetNodes(string name)
        {
            if (!lists.TryGetValue(name, out var list))
            {
                lists.Add(name, list = [new Node(name + "/in")]);
            }

            return list;
        }
    }

    [TestMethod]
    public void TwoItemsWithTheSameKey_DoNotKeepOthersClosed()
    {
        BindableList<Node> roots = [new("dup", [new("a")]), new("dup", [new("b")]), new("other", [new("c")])];
        var tree = CreateTree(roots);
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("dup"));
        app.Turn();
        Assert.AreSequenceEqual(["dup", "a", "dup", "b", "other"], GetNames(app));
        app.Run(() => tree.Expanded.Add("other"));
        app.Turn();
        Assert.AreSequenceEqual(["dup", "a", "dup", "b", "other", "c"], GetNames(app));

        // One of them goes, and an item that comes later opens too.
        app.Run(() => roots.RemoveAt(1));
        app.Run(() => tree.Expanded.Add("late"));
        app.Turn();
        app.Run(() => roots.Insert(1, new Node("late", [new("d")])));
        app.Turn();
        Assert.AreSequenceEqual(["dup", "a", "late", "d", "other", "c"], GetNames(app));
    }

    [TestMethod]
    public void TwoItemsWithTheSameKey_GoWithAllThatIsInThem()
    {
        BindableList<Node> first = [new("a")];
        BindableList<Node> roots = [new("dup", first), new("dup", [new("b")]), new("leaf")];
        var tree = CreateTree(roots);
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("dup"));
        app.Turn();

        // More changes than a list tells one after the other, so the tree begins again.
        app.Run(() =>
        {
            roots.RemoveAt(0);
            roots.RemoveAt(0);
            for (var i = 0; i < 100; i++)
            {
                roots.Add(new Node($"n{i}"));
                roots.RemoveAt(roots.Count - 1);
            }
        });
        app.Turn();
        Assert.AreSequenceEqual(["leaf"], GetNames(app));
        app.Run(() => first.Add(new Node("nobody sees it")));
        app.Turn();
        Assert.AreSequenceEqual(["leaf"], GetNames(app));
        Assert.AreEqual(1, tree.ItemCount);
    }

    [TestMethod]
    public void AnItemWhosePageHasGone_IsNotSelectedAnyMore_WhenTheOneAroundItCloses()
    {
        var inner = new BindableList<Node>([new("in")]);
        var pages = new PagedItems<Node>((request, _) => Task.FromResult(new Page<Node>([.. Enumerable.Range(request.Start, Math.Min(request.Count, 300 - request.Start)).Select(i => new Node($"n{i}", i == 1 ? inner : null))], 300))) { PageSize = 10, KeptPages = 1 };
        BindableList<Node> roots = [new("all")];
        var tree = new TreeView<Node, string>(roots, static node => node.Key, node => node.Key == "all" ? pages : node.Nodes) { Name = "Tree", ItemText = static node => node.Key, SelectionMode = SelectionMode.Several };
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add(["all", "n1"]));
        app.WaitUntil(() => tree.ItemCount == 302);
        app.Run(() => tree.Selection.Add(["n1", "in"]));
        foreach (var row in (int[])[100, 200, 300])
        {
            app.Run(() => tree.ScrollTo(row, Motion.None));
            app.Turn();
        }

        app.Run(() => tree.Expanded.Remove("all"));
        app.Turn();
        Assert.IsTrue(tree.Selection.IsEmpty, string.Join(", ", tree.Selection.Keys));
    }

    [TestMethod]
    public void AStepOfAPath_HasNoPlaceBeforeTheFirst()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new TreeStep<string>("k", -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => new TreeStep<string>("k") with { Place = -250 });
        Assert.AreEqual(7, new TreeStep<string>("k", 7).Place);
        Assert.IsNull(new TreeStep<string>("k").Place);
    }

    private static TreeView<Node, string> CreateTree(BindableList<Node> roots) => new(roots, static node => node.Key, static node => node.Nodes) { Name = "Tree", ItemText = static node => node.Key };

    private static TestApplication Show(Visual tree) => new(() => new Window("Test") { Width = 300, Height = 300, Content = tree });

    private static string[] GetNames(TestApplication app) => [.. app.FindAll(Role.TreeItem).Select(static row => row.Node.Name!)];
}
