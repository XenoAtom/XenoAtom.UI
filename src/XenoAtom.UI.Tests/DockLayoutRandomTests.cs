// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Docking;

namespace XenoAtom.UI.Tests;

/// <summary>Changes a layout at random, and looks after each change whether everything is true that <see cref="DockLayout"/> promises. The variable <c>XAUI_RANDOM</c> makes the run longer.</summary>
[TestClass]
public sealed class DockLayoutRandomTests
{
    [TestMethod]
    public void Changes_KeepWhatIsAlwaysTrue()
    {
        var (actions, seed) = Environment.GetEnvironmentVariable("XAUI_RANDOM") is null ? (100_000, 20) : RandomTests.Settings;
        var random = new Random(seed);
        var layout = DockLayout.Empty;

        // What each pane must be, kept beside the layout: whether it is open.
        var expected = new Dictionary<DockKey, bool>();
        var history = new List<(DockLayout Layout, string Text)>();
        for (var i = 0; i < actions; i++)
        {
            var before = layout;
            string action;
            try
            {
                (action, layout) = Change(random, layout, expected);
            }
            catch (Exception exception)
            {
                throw new AssertFailedException($"Action {i} threw with\n{before}", exception);
            }

            if (Check(layout, expected) is { } problem)
            {
                Assert.Fail($"Action {i}, {action}: {problem}\nBefore:\n{before}\nAfter:\n{layout}");
            }

            // Undo needs that an earlier layout is what it was.
            if (i % 500 == 0)
            {
                history.Add((layout, layout.ToJson()));
            }
        }

        foreach (var (earlier, text) in history)
        {
            Assert.AreEqual(text, earlier.ToJson());
        }
    }

    internal static (string Action, DockLayout Layout) Change(Random random, DockLayout layout, Dictionary<DockKey, bool> expected)
    {
        var key = new DockKey($"pane{random.Next(24)}", random.Next(8) == 0 ? 1 : 0);
        var (name, place) = GetPlace(random);
        var isKnown = expected.ContainsKey(key);
        switch (random.Next(19))
        {
            case 0 or 1 or 2:
                var item = new DockItem(key) { IsPreview = random.Next(3) == 0, IsPinned = random.Next(6) == 0 };
                var shown = layout.Show(item, place);
                Assert.AreEqual(key, shown.GroupOf(key)!.Selected);
                Assert.AreEqual(key, shown.Recent[0]);
                ForgetPreview(shown);
                expected[key] = true;
                return ($"show {item} {name}", shown);

            case 3:
                var added = layout.Add(new DockItem(key) { IsClosed = random.Next(4) == 0 }, place);
                expected.TryAdd(key, !added.Find(key)!.Value.IsClosed);
                return ($"add {key} {name}", added);

            case 4 or 5 or 6 or 7 or 8:
                if (isKnown)
                {
                    expected[key] = true;
                }

                var moved = layout.Move(key, place);
                Assert.IsTrue(!isKnown || moved.GroupOf(key)!.Selected == key);
                return ($"move {key} {name}", moved);

            case 9 or 10:
                return ($"move the group of {key} {name}", layout.MoveGroup(key, place));

            case 11:
                if (isKnown)
                {
                    expected[key] = false;
                }

                return ($"close {key}", layout.Close(key));

            case 12 or 13:
                expected.Remove(key);
                return ($"remove {key}", layout.Remove(key));

            case 14:
                return ($"activate {key}", layout.Activate(key));

            case 15:
                var isFolded = random.Next(2) == 0;
                return ($"fold {key} {isFolded}", random.Next(2) == 0 ? layout.Fold(key, isFolded) : layout.Fold((DockSide)random.Next(4), isFolded));

            case 16:
                return ($"maximize {key}", layout.Maximize(random.Next(3) == 0 ? default(DockKey?) : key));

            case 17:
                var known = layout.Find(key);
                return ($"pin {key}", known is { } found ? layout.WithItem(found with { IsPinned = !found.IsPinned }) : layout);

            default:
                // As while a seam is dragged, also far beyond what makes sense.
                var split = FindSplit(layout);
                return ("shares", split is null ? layout : layout.WithShares(split, [.. split.Children.Select(_ => random.Next(20) == 0 ? 0 : random.NextDouble())]));
        }

        // A new preview takes the place of the last one, which is gone then.
        void ForgetPreview(DockLayout next)
        {
            foreach (var gone in expected.Keys.Where(other => next.GroupOf(other) is null).ToList())
            {
                Assert.IsTrue(layout.Find(gone)!.Value.IsPreview, $"{gone} is gone and was no preview.");
                expected.Remove(gone);
            }
        }
    }

    private static DockSplit? FindSplit(DockLayout layout)
    {
        foreach (var root in new[] { layout.Documents, layout[DockSide.Left]?.Content, layout[DockSide.Bottom]?.Content })
        {
            if (root is DockSplit split)
            {
                return split.Children.OfType<DockSplit>().FirstOrDefault() ?? split;
            }
        }

        return null;
    }

    private static (string Name, DockPlace Place) GetPlace(Random random)
    {
        var other = new DockKey($"pane{random.Next(24)}");
        var side = (DockSide)random.Next(4);
        return random.Next(10) switch
        {
            0 => ("to the documents", DockPlace.Documents),
            1 or 2 => ($"with {other}", DockPlace.With(other)),
            3 => ($"before {other}", DockPlace.Before(other)),
            4 or 5 => ($"{side} of {other}", DockPlace.Beside(other, side)),
            6 => ($"to the tools {side}", DockPlace.Tools(side)),
            7 => ($"to the edge {side}", DockPlace.Edge(side, 50 + random.Next(300)) with { IsInner = random.Next(2) == 0 }),
            8 => ($"to the edge {side} of the documents", DockPlace.DocumentsEdge(side)),
            _ => ("to a window", random.Next(2) == 0 ? DockPlace.Window(new SizeF64(300, 200)) : DockPlace.Floating(RectF64.FromSize(random.Next(100), random.Next(100), 300, 200))),
        };
    }

    private static string? Check(DockLayout layout, Dictionary<DockKey, bool> expected)
    {
        var items = layout.Items.ToList();
        if (items.Count != expected.Count || items.Any(item => !expected.TryGetValue(item.Key, out var isOpen) || isOpen == item.IsClosed))
        {
            return $"other panes than {string.Join(", ", expected)}";
        }

        if (CheckNode(layout.Documents, isRoot: true, canFold: false) is { } inDocuments)
        {
            return inDocuments;
        }

        for (var side = DockSide.Left; side <= DockSide.Bottom; side++)
        {
            if (layout[side] is { } tools && (CheckNode(tools.Content, isRoot: false, canFold: true) ?? (tools.Length is > 0 and < double.PositiveInfinity ? null : $"length {tools.Length}")) is { } inTools)
            {
                return inTools;
            }
        }

        foreach (var window in layout.Windows)
        {
            if (CheckNode(window.Content, isRoot: false, canFold: false) is { } inWindow)
            {
                return inWindow;
            }
        }

        if (layout.Windows.Select(window => window.Id).Distinct().Count() != layout.Windows.Length || layout.Windows.Any(window => window.Id.Length == 0))
        {
            return "a name of a window is missing or there twice";
        }

        if (layout.Groups.Select(group => group.Id).Distinct().Count() != layout.Groups.Count() || layout.Groups.Any(group => group.Id == 0))
        {
            return "a number of a group is missing or there twice";
        }

        if (layout.Recent.Distinct().Count() != layout.Recent.Length || layout.Recent.Any(key => !expected.GetValueOrDefault(key)))
        {
            return $"recent {string.Join(", ", layout.Recent)}";
        }

        if (layout.Maximized is { } large && (!expected.GetValueOrDefault(large) || layout.WindowOf(large) is not null || layout.GroupOf(large)!.IsFolded))
        {
            return $"{large} is large";
        }

        // The layout finds each pane where it is.
        (DockNode Node, DockSide? Side, DockWindow? Window)[] roots =
        [
            (layout.Documents, null, null),
            .. Enum.GetValues<DockSide>().Where(side => layout[side] is not null).Select(side => (layout[side]!.Content, (DockSide?)side, (DockWindow?)null)),
            .. layout.Windows.Select(window => (window.Content, (DockSide?)null, (DockWindow?)window)),
        ];
        foreach (var (node, side, window) in roots)
        {
            foreach (var group in DockLayout.GroupsOf(node))
            {
                for (var i = 0; i < group.Items.Length; i++)
                {
                    var item = group.Items[i];
                    if (!ReferenceEquals(layout.GroupOf(item.Key), group) || layout.Find(item.Key) != item || layout.IndexIn(group, item.Key) != i || layout.SideOf(item.Key) != side || !ReferenceEquals(layout.WindowOf(item.Key), window))
                    {
                        return $"{item.Key} is found somewhere else";
                    }
                }
            }
        }

        if (layout.GroupOf("nobody") is not null || layout.SideOf("nobody") is not null || layout.WindowOf("nobody") is not null)
        {
            return "a pane is found that nobody has";
        }

        // What is right stays the same object, and the file says the same.
        var again = layout.WithCorners(layout.Corners);
        if (!ReferenceEquals(again.Documents, layout.Documents) || again.Windows.Where((window, i) => !ReferenceEquals(window, layout.Windows[i])).Any() || !ReferenceEquals(again[DockSide.Left], layout[DockSide.Left]))
        {
            return "the rules change a layout that is right";
        }

        return DockLayout.Parse(layout.ToJson()).Equals(layout) ? null : $"other JSON\n{layout.ToJson()}";
    }

    private static string? CheckNode(DockNode node, bool isRoot, bool canFold)
    {
        if (node is DockGroup group)
        {
            var open = group.Items.Where(item => !item.IsClosed).Select(item => item.Key).ToList();
            return group.Items.Length == 0 && !isRoot ? "an empty group"
                : group.IsFolded && !canFold ? "a folded group that is not at a side"
                : (group.Selected is { } selected ? !open.Contains(selected) : open.Count > 0) ? $"{group.Selected} is selected"
                : group.Items.Count(item => item.IsPreview) > 1 ? "two previews"
                : group.Items.SkipWhile(item => item.IsPinned).Any(item => item.IsPinned) ? "a pinned pane behind another one"
                : null;
        }

        var split = (DockSplit)node;
        return split.Children.Length < 2 ? "a split with a single part"
            : split.Children.OfType<DockSplit>().Any(child => child.IsVertical == split.IsVertical) ? "a split in another one of its direction"
            : split.Shares.Length != split.Children.Length || Math.Abs(split.Shares.Sum() - 1) > 1e-9 || split.Shares.Any(share => !(share > 0)) ? $"shares {string.Join(", ", split.Shares)}"
            : split.Children.Select(child => CheckNode(child, isRoot: false, canFold)).FirstOrDefault(problem => problem is not null);
    }
}
