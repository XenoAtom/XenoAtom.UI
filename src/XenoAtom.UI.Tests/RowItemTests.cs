// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>A row gets other items while the app changes them. What somebody does is about the item that was seen.</summary>
[TestClass]
public sealed class RowItemTests
{
    private readonly List<string> _log = [];

    [TestMethod]
    [DataRow(PointerKind.Mouse, "b", "", DisplayName = "A mouse selects before the button comes up, and then the item has gone")]
    [DataRow(PointerKind.Mouse, "c", "", DisplayName = "Mouse, the last one")]
    [DataRow(PointerKind.Touch, "b", "b", DisplayName = "Finger, with an item behind it")]
    [DataRow(PointerKind.Touch, "c", "c", DisplayName = "Finger, the last one")]
    public void OneClick_NeverUsesAnotherItem_WhenTheAppTakesTheOneOut(PointerKind kind, string name, string expected)
    {
        var items = new BindableList<string> { "a", "b", "c" };
        var list = new ListView<string, string>(items, static item => item)
        {
            ItemText = static item => item, ActivatesOnClick = true, SelectionMode = SelectionMode.One, Width = 200, Height = 200,
        }.OnActivated(e => _log.Add(e.Value));
        list.OnSelectionChanged(_ => items.Remove(name));
        using var app = Show(list);
        var place = app.Find(Role.ListItem, name).Bounds.Center;
        Click(app, kind, place);
        Assert.AreEqual(expected, string.Join(' ', _log));
        Assert.HasCount(2, items);
    }

    [TestMethod]
    [DataRow(300, DisplayName = "Where the buttons of the row are")]
    [DataRow(90, DisplayName = "In a narrow row")]
    public void WhatHasNoRoom_CannotBeUsed(int width)
    {
        var tree = new TreeView<string, string>(new BindableList<string> { "a long name", "b" }, static item => item, static _ => TreeItems<string>.None)
        {
            ItemText = static item => item,
            EndContent = (item, _) => new Button("Hidden").Click(() => _log.Add(item.Value)),
            Width = width,
            Height = 200,
        };
        if (width == 300)
        {
            tree.ItemActions = [new("Star", Icons.Star, static _ => { })];
        }

        using var app = Show(tree);
        tree.Focus();
        app.PressKey(Key.Down);
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Tab);
            Assert.IsFalse(app.Exists(Role.Button, "Hidden") && app.Find(Role.Button, "Hidden").IsFocused);
            app.PressKey(Key.Space);
        }

        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void AnActionThatRuns_IsOffForItsItem_InTheMenuAndInEachRow()
    {
        var done = new TaskCompletionSource();
        var items = new BindableList<string>(Enumerable.Range(0, 200).Select(static i => $"{i}"));
        var list = new ListView<string, string>(items, static item => item)
        {
            ItemText = static item => item, RowHeight = 30, Width = 200, Height = 200,
            ItemActions = [new("Send", Icons.Play, item => { _log.Add(item); return done.Task; })],
            ItemMenu = new(static _ => new Menu(new MenuItem("Other"))),
        };
        using var app = Show(list);
        app.Find(Role.ListItem, "2").Hover();
        FindSend().Click();
        Assert.IsFalse(FindSend().IsEnabled);

        // The menu is another way to the same action.
        app.Find(Role.ListItem, "2").RightClick();
        Assert.IsFalse(app.Find(Role.MenuItem, "Send").IsEnabled);
        app.PressKey(Key.Escape);

        // The same row can show another item, whose action does not run.
        app.Find(Role.ListItem, "3").Hover();
        Assert.IsTrue(FindSend().IsEnabled);
        for (var index = 40; index <= 160; index += 20)
        {
            app.Run(() => list.ScrollTo(index, Motion.None));
            app.Find(Role.ListItem, $"{index}").Hover();
            Assert.IsTrue(FindSend().IsEnabled, $"{index}");
        }

        app.Run(() => list.ScrollTo(0, Motion.None));
        app.Find(Role.ListItem, "2").Hover();
        Assert.IsFalse(FindSend().IsEnabled);
        Assert.AreEqual("2", string.Join(' ', _log));

        app.Run(done.SetResult);
        app.WaitUntil(() => FindSend().IsEnabled);

        // The current row can show its buttons too.
        TestNode FindSend()
        {
            var pointed = app.Find<ListRow>(static row => row.IsHovered).Bounds;
            return app.FindAll(Role.Button, "Send").Single(button => pointed.Contains(button.Bounds.Center));
        }
    }

    [TestMethod]
    [DataRow(PointerKind.Mouse)]
    [DataRow(PointerKind.Touch)]
    public void AClickOnTheArrow_DoesNotUseTheItem(PointerKind kind)
    {
        var tree = CreateTree();
        tree.ActivatesOnClick = true;
        tree.OnActivated(e => _log.Add(e.Value.Name));
        using var app = Show(tree);
        var row = app.Find<TreeRow>(static row => row.Index == 0);
        Click(app, kind, new PointF64(row.Bounds.Left + row.Visual.ArrowPlace.Center.X, row.Bounds.Center.Y));
        Assert.AreEqual(2, tree.RowCount, "It is closed.");
        Assert.IsEmpty(_log);
        Click(app, kind, row.Bounds.Center);
        Assert.AreEqual("a", string.Join(' ', _log));
    }

    [TestMethod]
    public void AClickOnAButtonThatIsOff_DoesNothing()
    {
        var tree = CreateTree();
        tree.ActivatesOnClick = true;
        tree.ItemActions = [new("Send", Icons.Play, item => _log.Add($"send {item.Name}")) { CanExecute = static _ => false }];
        tree.OnActivated(e => _log.Add(e.Value.Name));
        using var app = Show(tree);
        app.Find(Role.TreeItem, "c").Hover();
        Click(app, PointerKind.Mouse, app.Find(Role.Button, "Send").Bounds.Center);
        Assert.IsEmpty(_log);
        Assert.IsEmpty(tree.Selection.Keys);
    }

    [TestMethod]
    public void AMenu_Closes_WhenOneOfItsItemsGoes()
    {
        var items = CreateItems();
        var tree = CreateTree(items);
        tree.SelectionMode = SelectionMode.Several;
        tree.ItemMenu = new(static items => new Menu(new MenuItem($"Delete {items.Count}")));
        using var app = Show(tree);
        app.Run(() => tree.Selection.Add(["a", "c"]));
        app.Find(Role.TreeItem, "a").RightClick();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Delete 2"));
        app.Run(() => items.RemoveAt(1));
        app.Turn();
        Assert.IsFalse(app.Exists(Role.MenuItem));
    }

    [TestMethod]
    public void AnActionThatTheAppTakesAway_IsOffInAnOpenMenu()
    {
        var actions = new BindableList<ItemAction<Thing>> { new("Old", Icons.Star, item => _log.Add(item.Name)), new("Other", Icons.Play, item => _log.Add(item.Name)) };
        var tree = CreateTree();
        tree.ItemActions = actions;
        using var app = Show(tree);
        app.Find(Role.TreeItem, "a").RightClick();
        var old = app.Find(Role.MenuItem, "Old");
        app.Run(() => actions[0] = new ItemAction<Thing>("New", Icons.Star, item => _log.Add($"new {item.Name}")));
        Assert.IsFalse(app.Find(Role.MenuItem, "Old").IsEnabled);
        app.PressKey(Key.Escape);

        // The buttons are the new ones, without another row under the pointer.
        app.Find(Role.TreeItem, "a").Hover();
        Assert.IsFalse(app.Exists(Role.Button, "Old"));
        app.Find(Role.Button, "New").Click();
        Assert.AreEqual("new a", string.Join(' ', _log));
    }

    [TestMethod]
    public void WithoutActions_TheRowsKeepNothingOfThem()
    {
        var tree = CreateTree();
        tree.ItemActions = [new("Star", Icons.Star, static _ => { })];
        using var app = Show(tree);
        app.Find(Role.TreeItem, "a").Hover();
        Assert.IsNotNull(app.Find<TreeRow>(static row => row.Index == 0).Visual.ActionsPart);
        app.Run(() => tree.ItemActions = []);
        Assert.IsNull(app.Find<TreeRow>(static row => row.Index == 0).Visual.ActionsPart);
        Assert.IsNull(tree.Input?.Find(Visual.ContextRequestedEvent), "A screen reader would say that there is a menu.");
    }

    [TestMethod]
    public void ARowWhoseActionsAreAllHidden_KeepsItsEnd()
    {
        var tree = CreateTree();
        tree.ItemEnd = static _ => "now";
        tree.ItemActions = [new("Star", Icons.Star, static _ => { }) { ShownWhen = static item => item.Name != "c" }];
        using var app = Show(tree);
        app.Find(Role.TreeItem, "c").Hover();
        Assert.IsGreaterThan(0, app.Find<TreeRow>(static row => row.Index == 2).Visual.EndPart!.Size.Width);
        app.Find(Role.TreeItem, "a").Hover();
        Assert.AreEqual(0, app.Find<TreeRow>(static row => row.Index == 0).Visual.EndPart!.Size.Width);
    }

    [TestMethod]
    public void ActionsWithoutRoom_AreInTheMenu_AlsoWithoutOneOfTheApp()
    {
        var tree = CreateTree();
        tree.Width = 150;
        tree.ItemActions = [.. Enumerable.Range(1, 6).Select(i => new ItemAction<Thing>($"Do {i}", Icons.Star, _ => _log.Add($"{i}")))];
        tree.ItemMenu = new(static _ => new Menu(new MenuItem("Own"))) { ShownWhen = static _ => false };
        using var app = Show(tree);
        app.Find(Role.TreeItem, "a").Hover();
        app.Find(Role.Button, "More").Click();
        app.Find(Role.MenuItem, "Do 6").Click();
        Assert.AreEqual("6", string.Join(' ', _log));
    }

    [TestMethod]
    public void AnActionForOneItem_IsInNoMenuForSeveral()
    {
        var tree = CreateTree();
        tree.SelectionMode = SelectionMode.Several;
        tree.ItemActions = [new("Star", Icons.Star, static _ => { })];
        using var app = Show(tree);
        app.Run(() => tree.Selection.Add(["a", "c"]));
        app.Find(Role.TreeItem, "a").RightClick();
        Assert.IsFalse(app.Exists(Role.MenuItem));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ARow_IsAsHighAsItsParts(bool isEnd)
    {
        var tree = CreateTree();
        Func<State<Thing>, TreeRow, Visual> create = static (_, _) => new Button("High") { Height = 60 };
        _ = isEnd ? tree.EndContent = create : tree.BadgeContent = create;
        tree.ItemDetail = static item => item.Name == "a" ? "a second line" : null;
        using var app = Show(tree);
        foreach (var row in app.FindAll<TreeRow>())
        {
            var (bounds, part) = (row.Bounds, (isEnd ? row.Visual.EndPart : row.Visual.BadgePart)!);
            var top = part.GetPositionInWindow().Y;
            Assert.IsGreaterThanOrEqualTo(bounds.Top, top, $"{row}");
            Assert.IsLessThanOrEqualTo(bounds.Bottom, top + 60, $"{row}");
        }
    }

    [TestMethod]
    public void TheEndAndTheBadge_HaveTheSmallText()
    {
        var tree = CreateTree();
        tree.ItemEnd = static _ => "12 min";
        tree.BadgeContent = static (_, _) => new TextBlock("12 min");
        var caption = new TextBlock("12 min") { Kind = TextKind.Caption };
        using var app = Show(new VStack(tree, new HStack(caption)));
        var row = app.FindAll<TreeRow>()[0].Visual;
        Assert.AreEqual(caption.Bounds.Width, row.EndPart!.Bounds.Width, 0.01);
        Assert.AreEqual(caption.Bounds.Width, row.BadgePart!.Bounds.Width, 0.01);
    }

    [TestMethod]
    public void LargerText_LeavesAsManyLetters()
    {
        Assert.AreEqual(2 * TreeShape.GetLetters(Theme.Nocturne.Sizes), TreeShape.GetLetters((Theme.Nocturne with { TextScale = 2 }).Sizes), 1);
    }

    [TestMethod]
    [DoNotParallelize]
    public void AScroll_WithMarkedLetters_AllocatesNothing()
    {
        string[] names = ["January", "a day in January", "the last January", "May", "more of January and January"];
        var items = new BindableList<Thing>(Enumerable.Range(0, 2000).Select(i => new Thing($"{i}", names[i % names.Length])));
        var tree = CreateTree(items);
        (tree.MarkedText, tree.RowHeight) = ("jan", 28);
        using var app = Show(tree);
        var row = 0;
        for (var i = 0; i < 60; i++)
        {
            Step();
        }

        var plain = Measure(marks: false);
        Assert.AreEqual(plain, Measure(marks: true));

        long Measure(bool marks)
        {
            app.Run(() => tree.MarkedText = marks ? "jan" : null);
            for (var i = 0; i < 60; i++)
            {
                Step();
            }

            return app.Allocations(Step);
        }

        void Step() => app.Run(() => tree.ScrollTo(++row * 3, Motion.None));
    }

    private static void Click(TestApplication app, PointerKind kind, PointF64 place)
    {
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, PointerKind = kind, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, PointerKind = kind, Position = place, Button = PointerButton.Left });
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static BindableList<Thing> CreateItems() => [new("a") { Things = [new("b")] }, new("c")];

    /// <summary>Makes a tree with an open item, and another one behind it: a, b in it, and c.</summary>
    private static TreeView<Thing, string> CreateTree(BindableList<Thing>? items = null)
    {
        var tree = new TreeView<Thing, string>(items ?? CreateItems(), static item => item.Key, static item => item.Things) { ItemText = static item => item.Name, Width = 300, Height = 240 };
        tree.Expanded.Add("a");
        return tree;
    }

    private static TestApplication Show(Visual visual) => TestApplication.Show(visual, new TestOptions { HasMotion = false });

    private sealed class Thing(string key, string? name = null)
    {
        public string Key => key;

        public string Name => name ?? key;

        public BindableList<Thing>? Things { get; init; }
    }
}
