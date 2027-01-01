// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A tree in which the children of an item come page by page.</summary>
[TestClass]
public sealed class TreePagesTests
{
    [TestMethod]
    public void AMillionChildren_ComePageByPage()
    {
        var server = new TreeServer(static path => path == "a" ? 1_000_000 : 0);
        var tree = CreateTree(server, "a", "b");
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("a"));
        app.Turn();
        Assert.AreSequenceEqual(["a", "b"], GetNames(app));
        Assert.AreSequenceEqual(["a 0"], server.Waiting);
        server.AnswerAll(app);
        Assert.AreEqual(1_000_002, tree.ItemCount);
        Assert.AreSequenceEqual(["a", "a/0", "a/1"], GetNames(app)[..3]);

        var asked = server.Calls;
        app.Run(() => tree.ScrollTo(700_001, Motion.None));
        app.Turn();
        Assert.Contains("Loading", GetNames(app));
        server.AnswerAll(app);
        Assert.Contains("a/700000", GetNames(app));
        Assert.DoesNotContain("Loading", GetNames(app));
        Assert.IsLessThanOrEqualTo(6, server.Calls - asked);
        app.Run(() => Assert.AreEqual("b", tree.GetKey(1_000_001)));

        // With its list closed nobody asks any more, and what comes too late is thrown away.
        app.Run(() => tree.ScrollTo(300_000, Motion.None));
        app.Turn();
        app.Run(tree.Expanded.Clear);
        app.Turn();
        Assert.IsEmpty(server.Waiting);
        Assert.AreSequenceEqual(["a", "b"], GetNames(app));

        // The first page is still here, so it opens at once.
        app.Run(() => tree.Expanded.Add("a"));
        app.Turn();
        Assert.AreSequenceEqual(["a", "a/0", "a/1"], GetNames(app)[..3]);
    }

    [TestMethod]
    public void WhatIsOpen_StaysOpen_WhenItsPageHasGone()
    {
        var server = new TreeServer(static path => path.Length < 8 ? 5000 : 0) { KeptPages = 1 };
        var tree = CreateTree(server, "a");
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("a"));
        server.AnswerAll(app);
        app.Run(() => tree.Expanded.Add("a/3"));
        server.AnswerAll(app);
        Assert.AreEqual(10_001, tree.ItemCount);
        app.Run(() => tree.GoTo(6));
        app.Run(() => Assert.AreEqual("a/3/1", tree.GetKey(tree.CurrentIndex)));
        foreach (var row in (ReadOnlySpan<int>)[2000, 4000, 9000])
        {
            app.Run(() => tree.ScrollTo(row, Motion.None));
            server.AnswerAll(app);
        }

        // The page of a/3 has gone. Its rows are still there, and the item after them is the right one.
        Assert.AreEqual(10_001, tree.ItemCount);
        Assert.Contains($"a/{9000 - 5001}", GetNames(app));
        Assert.AreEqual(6, tree.CurrentIndex);

        // Something opens before the current item, whose page is not here.
        app.Run(() => tree.Expanded.Add("a/0"));
        app.Run(() => tree.ScrollTo(0, Motion.None));
        server.AnswerAll(app);
        Assert.AreEqual(15_001, tree.ItemCount);
        Assert.AreEqual(5006, tree.CurrentIndex);
        app.Run(() => tree.ScrollTo(5006, Motion.None));
        server.AnswerAll(app);
        app.Run(() => Assert.AreEqual("a/3/1", tree.GetKey(tree.CurrentIndex)));
        Assert.AreSequenceEqual(["a/3", "a/3/0", "a/3/1"], [.. GetNames(app).SkipWhile(static name => name != "a/3").Take(3)]);
    }

    [TestMethod]
    public void RevealAtAsync_LoadsTheRightPage_AndNeverTakesAnotherItem()
    {
        var server = new TreeServer(static path => path.Length < 12 ? 1_000_000 : 0);
        var tree = CreateTree(server, "a");
        using var app = Show(tree);
        Assert.IsTrue(Reveal(new("a"), new("a/812345", 812_345), new("a/812345/77", 77)));
        app.Run(() => Assert.AreEqual("a/812345/77", tree.GetKey(tree.CurrentIndex)));
        Assert.Contains("a/812345/77", GetNames(app));
        Assert.IsLessThanOrEqualTo(10, server.Calls);

        // Somewhere else on the same page it is still found, and another item is never taken for it.
        Assert.IsTrue(Reveal(new("a"), new("a/500003", 500_001)));
        app.Run(() => Assert.AreEqual("a/500003", tree.GetKey(tree.CurrentIndex)));
        Assert.IsFalse(Reveal(new("a"), new("a/500003x", 500_003)));
        Assert.IsFalse(Reveal(new("a"), new("a/20", 2_000_000)));
        app.Run(() => Assert.AreEqual("a/500003", tree.GetKey(tree.CurrentIndex)));

        // Without a place only the first page is looked through.
        Assert.IsTrue(Reveal(new("a"), new("a/5")));
        Assert.IsFalse(Reveal(new("a"), new("a/900000")));

        server.Fails = true;
        Assert.IsFalse(Reveal(new("a"), new("a/600000", 600_000)));
        server.Fails = false;
        Assert.IsTrue(Reveal(new("a"), new("a/600000", 600_000)));

        bool Reveal(params TreeStep<string>[] path)
        {
            Task<bool>? task = null;
            app.Run(() => task = tree.RevealAtAsync(path));
            server.AnswerAll(app);
            Assert.IsTrue(task!.IsCompleted);
            app.Turn();
            server.AnswerAll(app);
            return task.Result;
        }
    }

    [TestMethod]
    public void AFailure_SaysSo_AndIsTriedAgain()
    {
        var server = new TreeServer(static path => path.Length < 2 ? 5000 : 0) { Fails = true };
        var tree = CreateTree(server, "a", "b");
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("a"));
        server.AnswerAll(app);
        Assert.AreSequenceEqual(["a", "No server", "b"], GetNames(app));
        server.Fails = false;
        app.Find(Role.Button, "Try again")!.Click();
        server.AnswerAll(app);
        Assert.AreEqual(5002, tree.ItemCount);
        Assert.AreSequenceEqual(["a", "a/0", "a/1"], GetNames(app)[..3]);

        // Only one page.
        server.Fails = true;
        app.Run(() => tree.ScrollTo(3000, Motion.None));
        server.AnswerAll(app);
        Assert.Contains("No server", GetNames(app));
        Assert.AreEqual(5002, tree.ItemCount);
        server.Fails = false;
        app.FindAll(Role.Button, "Try again")[0].Click();
        server.AnswerAll(app);
        Assert.Contains("a/2999", GetNames(app));
        Assert.DoesNotContain("No server", GetNames(app));
    }

    [TestMethod]
    public void Keys_GoThroughItemsThatAreOnTheirWay()
    {
        var server = new TreeServer(static path => path.Length < 2 ? 5000 : 0);
        var tree = CreateTree(server, "a", "b");
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("a"));
        server.AnswerAll(app);
        app.Run(() => tree.Focus());
        app.Run(() => tree.ScrollTo(2000, Motion.None));
        app.Run(() => tree.GoTo(2000));
        app.Turn();
        Assert.AreEqual("Loading", GetNames(app).First(static name => name == "Loading"));
        app.PressKey(Key.Left);
        Assert.AreEqual(0, tree.CurrentIndex);

        // All, also those that nobody has seen.
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.IsTrue(tree.Selection.HasAll);
        server.AnswerAll(app);
        app.PressKey(Key.End);
        server.AnswerAll(app);
        Assert.AreEqual(5001, tree.CurrentIndex);
        Assert.IsFalse(tree.Selection.HasAll);
        Assert.AreSequenceEqual(["b"], [.. tree.Selection.Keys]);

        // From the end up into what was never read.
        app.PressKey(Key.PageUp, KeyModifiers.Shift);
        server.AnswerAll(app);
        Assert.AreEqual(5001 - tree.CurrentIndex + 1, tree.Selection.Keys.Count);
        Assert.IsTrue(tree.Selection.Contains("a/4999"));
    }

    [TestMethod]
    public void Roots_CanComeInPagesToo()
    {
        var server = new TreeServer(static path => path.Length < 5 ? 3000 : 0);
        var tree = new TreeView<string, string>(server.GetItems("")!, static item => item, item => server.GetItems(item)) { ItemText = static item => item };
        using var app = Show(tree);
        Assert.IsNotNull(app.Find(Role.ProgressBar));
        server.AnswerAll(app);
        Assert.AreEqual(3000, tree.ItemCount);
        app.Run(() => tree.Expanded.Add("/2"));
        server.AnswerAll(app);
        Assert.AreEqual(6000, tree.ItemCount);
        Assert.AreSequenceEqual(["/0", "/1", "/2", "/2/0"], GetNames(app)[..4]);
    }

    [TestMethod]
    public void ExpandTo_OpensWhatIsHere()
    {
        var items = new BindableList<TreeAgreementTests.Item>([new(0), new(1), new(4)]);
        items[0].Children!.AddRange([new(10), new(11)]);
        items[0].Children![0].Children!.Add(new(20));
        var tree = new TreeView<TreeAgreementTests.Item, int>(items, static item => item.Key, static item => item.Children);
        using var app = Show(tree);
        app.Run(() => tree.ExpandTo(0));
        app.Turn();
        Assert.AreEqual(3, tree.ItemCount);
        app.Run(() => tree.ExpandTo(1));
        app.Turn();
        Assert.AreEqual(5, tree.ItemCount);
        app.Run(() => tree.ExpandTo(7));
        app.Turn();
        Assert.AreEqual(6, tree.ItemCount);
        app.Run(() => Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => tree.ExpandTo(-1)));
    }

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            var (actions, first) = RandomTests.Settings;
            return Enumerable.Range(first * 10_000, Math.Max(40, actions / 400)).Select(static seed => new object[] { seed });
        }
    }

    /// <summary>Scrolls, opens, closes and reloads, with answers that come in any order, and looks whether each row has the item that the server has at this place.</summary>
    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomActions_ShowWhatTheServerHas(int seed)
    {
        var random = new Random(seed);
        var server = new TreeServer(path => path.Count(static c => c == '/') < 3 ? (path.GetHashCode(StringComparison.Ordinal) & 0xff) * (path.Length % 3) : 0) { KeptPages = random.Next(4) };
        server.Seed(seed);
        var tree = CreateTree(server, "a", "b", "c");
        using var app = Show(tree, height: 90);
        var done = new List<string>();
        for (var i = 0; i < 60; i++)
        {
            done.Add(Act());
            app.Turn();
            Verify(isSettled: false);
            if (random.Next(5) == 0)
            {
                server.AnswerAll(app);
                done.Add("answer all");
                Verify(isSettled: true);
            }
        }

        string Act()
        {
            var row = tree.ItemCount == 0 ? -1 : random.Next(tree.ItemCount);
            switch (random.Next(8))
            {
                case 0 or 1 when row >= 0:
                    app.Run(() => tree.ScrollTo(Math.Min(row, tree.ItemCount - 1), Motion.None));
                    return $"scroll to {row}";
                case 2 or 3:
                    var names = GetNames(app);
                    var name = names[random.Next(names.Length)];
                    if (name is "Loading")
                    {
                        return "nothing";
                    }

                    app.Run(() => _ = tree.Expanded.Remove(name) || tree.Expanded.Add(name));
                    return $"open or close {name}";
                case 4 when row >= 0:
                    app.Run(() => tree.GoTo(Math.Min(row, tree.ItemCount - 1)));
                    return $"go to {row}";
                case 5:
                    return server.Change(app, random);
                default:
                    return server.AnswerOne(app, random);
            }
        }

        void Verify(bool isSettled)
        {
            var when = $"Seed {seed}, after:\n{string.Join('\n', done)}\nRows: {string.Join(", ", GetNames(app))}";

            // The current item has a row also when nobody sees it.
            var rows = app.FindAll(Role.TreeItem).Where(static row => row.Bounds is { Bottom: > 0, Top: < 90 }).Select(static row => row.Node).ToArray();
            string? before = null;
            foreach (var row in rows)
            {
                var name = row.Name!;
                Assert.IsTrue(!isSettled || name != "Loading", when);
                if (name == "Loading")
                {
                    before = null;
                    continue;
                }

                Assert.AreEqual(name.Count(static c => c == '/'), row.Level, when);
                if (isSettled && name.Contains('/', StringComparison.Ordinal))
                {
                    var (parent, list) = (name[..name.LastIndexOf('/')], server.GetNames(name[..name.LastIndexOf('/')]));
                    Assert.AreEqual(new SemanticPosition(list.IndexOf(name), list.Count), row.Position, $"{name}. {when}");
                    Assert.IsTrue(tree.Expanded.Contains(parent), when);
                }

                if (isSettled && before is not null)
                {
                    Assert.AreEqual(server.GetNext(before, tree.Expanded), name, $"After {before}. {when}");
                }

                before = name;
            }
        }
    }

    private static TreeView<string, string> CreateTree(TreeServer server, params string[] roots)
        => new(new BindableList<string>(roots), static item => item, item => server.GetItems(item)) { Name = "Tree", ItemText = static item => item, SelectionMode = SelectionMode.Several };

    private static TestApplication Show(Visual tree, double height = 300) => new(() => new Window("Test") { Width = 300, Height = height, Content = tree });

    private static string[] GetNames(TestApplication app) => [.. app.FindAll(Role.TreeItem).Select(static row => row.Node.Name!)];

    /// <summary>Plays a server with the children of each path. They are there when a test says so.</summary>
    private sealed class TreeServer(Func<string, int> getCount)
    {
        private readonly Dictionary<string, PagedItems<string>?> _items = [];
        private readonly Dictionary<string, List<string>> _names = [];
        private readonly List<(string Path, PageRequest Request, TaskCompletionSource<Page<string>> Answer)> _waiting = [];
        private int _next;

        public int KeptPages { get; init; } = 50;

        public bool Fails { get; set; }

        public int Calls { get; private set; }

        public string[] Waiting => [.. _waiting.Where(static call => !call.Answer.Task.IsCompleted).Select(static call => $"{call.Path} {call.Request.Start}")];

        public void Seed(int seed) => _next = 1_000_000 + seed;

        public List<string> GetNames(string path)
        {
            if (!_names.TryGetValue(path, out var names))
            {
                _names[path] = names = [.. Enumerable.Range(0, getCount(path)).Select(i => $"{path}/{i}")];
            }

            return names;
        }

        /// <summary>Gets the same object each time, as the tree wants it.</summary>
        public PagedItems<string>? GetItems(string path)
        {
            if (!_items.TryGetValue(path, out var items))
            {
                _items[path] = items = GetNames(path).Count == 0 ? null : new PagedItems<string>((request, token) =>
                {
                    Calls++;
                    var answer = new TaskCompletionSource<Page<string>>();
                    token.Register(() => answer.TrySetCanceled(token));
                    _waiting.Add((path, request, answer));
                    return answer.Task;
                }) { PageSize = 20, KeptPages = KeptPages };
            }

            return items;
        }

        /// <summary>Gets what comes after an item when all is there.</summary>
        public string? GetNext(string path, ItemSelection<string> expanded)
        {
            if (expanded.Contains(path) && GetItems(path) is not null && GetNames(path) is { Count: > 0 } below)
            {
                return below[0];
            }

            while (path.LastIndexOf('/') is > 0 and var end)
            {
                var (parent, list) = (path[..end], GetNames(path[..end]));
                if (list.IndexOf(path) is var place && place + 1 < list.Count)
                {
                    return list[place + 1];
                }

                path = parent;
            }

            return path switch { "a" => "b", "b" => "c", _ => null };
        }

        public void AnswerAll(TestApplication app)
        {
            for (var i = 0; i < 300; i++)
            {
                app.Turn();
                _waiting.RemoveAll(static call => call.Answer.Task.IsCompleted);
                if (_waiting.Count == 0)
                {
                    return;
                }

                Answer(app, 0);
            }

            throw new InvalidOperationException($"The tree asks again and again: {string.Join(", ", Waiting)}.");
        }

        public string AnswerOne(TestApplication app, Random random)
        {
            _waiting.RemoveAll(static call => call.Answer.Task.IsCompleted);
            if (_waiting.Count == 0)
            {
                return "nothing to answer";
            }

            var index = random.Next(_waiting.Count);
            var name = Waiting[index];
            Answer(app, index);
            return $"answer {name}";
        }

        /// <summary>Something else is on the server, and the app asks again.</summary>
        public string Change(TestApplication app, Random random)
        {
            var asked = _items.Where(static pair => pair.Value is not null).ToArray();
            if (asked.Length == 0)
            {
                return "nothing to change";
            }

            var (path, items) = asked[random.Next(asked.Length)];
            var names = GetNames(path);
            var at = random.Next(names.Count + 1);
            var what = $"remove from {at} in {path}";
            if (random.Next(2) == 0 || names.Count < 3)
            {
                names.InsertRange(at, Enumerable.Range(0, random.Next(1, 30)).Select(_ => $"{path}/{_next++}"));
                what = $"insert at {at} in {path}";
            }
            else
            {
                names.RemoveRange(Math.Min(at, names.Count - 2), 1);
            }

            app.Run(items!.Reload);
            return what;
        }

        private void Answer(TestApplication app, int index)
        {
            var (path, request, answer) = _waiting[index];
            app.Run(() =>
            {
                if (Fails)
                {
                    answer.TrySetException(new IOException("No server"));
                    return;
                }

                var names = GetNames(path);
                answer.TrySetResult(new Page<string>([.. names.Skip(request.Start).Take(request.Count)], names.Count));
            });
            app.Turn();
        }
    }
}
