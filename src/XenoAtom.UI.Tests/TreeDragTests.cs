// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.DragDrop;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The user moves the items of a tree, and drops something at a place in it.</summary>
[TestClass]
public sealed class TreeDragTests
{
    private const double Height = 24;

    // The arrows of two levels are so far from each other.
    private const double Indent = 18;

    private readonly List<string> _said = [];

    // The rows are: 0 a, 1 b, 2 c, 3 d, 4 e, 5 f. An item with brackets can have others in it.
    private const string Start = "a[b c[d]] e f[]";

    [TestMethod]
    [DataRow("e", 0.1, "e a[b c[d]] f[]", DisplayName = "Before the first one")]
    [DataRow("e", 0.5, "a[b c[d] e] f[]", DisplayName = "On an item it goes to its end")]
    [DataRow("e", 0.9, "a[e b c[d]] f[]", DisplayName = "Below an open item it is the first one in it")]
    [DataRow("e", 1.3, "a[e b c[d]] f[]", DisplayName = "An item that takes nothing has two halves")]
    [DataRow("e", 1.7, "a[b e c[d]] f[]")]
    [DataRow("e", 3.3, "a[b c[e d]] f[]")]
    [DataRow("e", 3.7, "a[b c[d e]] f[]")]
    [DataRow("e", 5.5, "a[b c[d]] f[e]", DisplayName = "Into an empty one")]
    [DataRow("d", 4.3, "a[b c[]] d e f[]", DisplayName = "To another level")]
    [DataRow("d", 9, "a[b c[]] e f[] d", DisplayName = "Below all rows")]
    [DataRow("a", 5.5, "e f[a[b c[d]]]", DisplayName = "With all that is in it")]
    [DataRow("a", 2.5, Start, DisplayName = "Not into itself")]
    [DataRow("a", 3.7, Start, DisplayName = "Not below something in itself")]
    [DataRow("b d", 4.7, "a[c[]] e b d f[]", DisplayName = "From several items")]
    [DataRow("c d", 5.5, "a[b] e f[c[d]]", DisplayName = "One in the other goes along with it")]
    [DataRow("b e", 3.7, "a[c[d b e]] f[]")]
    [DataRow("e f", 0.1, "e f[] a[b c[d]]")]
    public void Items_GoToAnotherPlace(string dragged, double to, string expected)
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        var keys = dragged.Split(' ');
        app.Run(() => tree.Selection.Add(keys));
        app.Turn();
        Drag(app, Place(tree, FindRow(tree, keys[0])), Place(tree, to));
        Assert.AreEqual(expected, Node.ToString(items));
        Assert.AreEqual(dragged, string.Join(' ', tree.Selection.Keys.Order()));
        Assert.IsNull(FindOverlay(app));
    }

    [TestMethod]
    [DataRow(2, "a[b c[d e]] f[]")]
    [DataRow(1, "a[b c[d] e] f[]")]
    [DataRow(0, "a[b c[d]] e f[]")]
    public void BelowTheLastItem_ThePointerSaysInWhichOne(int level, string expected)
    {
        foreach (var isRightToLeft in new[] { false, true })
        {
            var items = Node.Parse(Start);
            var tree = Create(items).CanMoveItems();
            using var app = Show(tree, isRightToLeft);
            Press(app, Place(tree, 4));
            var x = 12 + (Indent * level);
            var to = new PointF64(isRightToLeft ? GetOrigin(tree.Rows).X + tree.Rows.Size.Width - x : GetOrigin(tree.Rows).X + x, Place(tree, 3.8).Y);
            Move(app, to);

            // The line begins where the item will begin.
            var mark = FindOverlay(app)!.Mark!.Value;
            var start = isRightToLeft ? tree.Size.Width - mark.Right : mark.Left;
            Assert.AreEqual(level * Indent, start - GetStart(tree), 1, $"{mark}");
            Release(app, to);
            Assert.AreEqual(expected, Node.ToString(items));
        }

        static double GetStart(TreeView<Node, string> tree) => tree.Rows.Find(0)!.Position.X + Rendering.TreeShape.GetStart(0, 2, tree.Rows.Size.Width, tree.Scope!.Sizes);
    }

    [TestMethod]
    public void AnItemInAClosedOne_IsShown()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Remove("f"));
        Drag(app, Place(tree, 4), Place(tree, 5.5));
        Assert.AreEqual("a[b c[d]] f[e]", Node.ToString(items));
        Assert.IsTrue(tree.Expanded.Contains("f"));
        Assert.AreEqual(5, FindRow(tree, "e"));
        Assert.AreEqual(5, tree.CurrentIndex);
    }

    [TestMethod]
    public void AClosedItem_Opens_WhenSomebodyRestsAboveIt()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Remove("a"));
        app.Turn();
        Press(app, Place(tree, 1));
        Move(app, Place(tree, 0.5));
        app.Advance(TimeSpan.FromSeconds(2));
        Assert.IsTrue(tree.Expanded.Contains("a"));
        Release(app, Place(tree, 1.3));
        Assert.AreEqual("a[e b c[d]] f[]", Node.ToString(items));
    }

    [TestMethod]
    public void TheAppSays_WhereAnItemCanGo()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems((item, place) =>
        {
            _said.Add($"{item.Name} {(place.HasParent ? place.Parent.Name : "-")} {place.Index}");
            return !place.HasParent || place.Parent.Name != "c";
        });
        using var app = Show(tree);
        Press(app, Place(tree, 4));
        Move(app, Place(tree, 2.5));
        Assert.IsNull(FindOverlay(app)?.Target);
        Assert.AreEqual("e c 1", _said[^1]);
        Move(app, Place(tree, 5.5));
        Assert.AreEqual("e f 0", _said[^1]);
        Move(app, Place(tree, 0.1));
        Assert.AreEqual("e - 0", _said[^1]);
        Move(app, Place(tree, 2.5));
        Release(app, Place(tree, 2.5));
        Assert.AreEqual(Start, Node.ToString(items));
    }

    [TestMethod]
    [DataRow("b", 1, "a[c[d] b] e f[]")]
    [DataRow("c", -1, "a[c[d] b] e f[]")]
    [DataRow("b", -1, Start)]
    [DataRow("d", 1, Start)]
    [DataRow("e f", -1, "e f[] a[b c[d]]")]
    [DataRow("a f", 1, "e a[b c[d]] f[]")]
    [DataRow("b e", 1, Start, DisplayName = "Not beside each other")]
    public void AltAndTheArrows_MoveAnItemAmongItsNeighbors(string dragged, int step, string expected)
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        var keys = dragged.Split(' ');
        app.Run(() =>
        {
            tree.Focus();
            tree.GoTo(FindRow(tree, keys[^1]));
            tree.Selection.Add(keys);
        });
        app.PressKey(step > 0 ? Key.Down : Key.Up, KeyModifiers.Alt);
        Assert.AreEqual(expected, Node.ToString(items));
        Assert.AreEqual(keys[^1], tree.GetItem(tree.CurrentIndex).Name);
        Assert.AreEqual(dragged, string.Join(' ', tree.Selection.Keys.Order()));
    }

    [TestMethod]
    [DataRow("b", "f", "a[c[d]] e f[b]", DisplayName = "Into an item that can have others in it")]
    [DataRow("b", "e", "a[c[d]] e b f[]", DisplayName = "After another one")]
    [DataRow("a", "a", Start, DisplayName = "Nothing goes into itself")]
    [DataRow("a", "c", Start)]
    public void CutAndPaste_MoveAnItem(string cut, string to, string expected)
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        app.Run(() =>
        {
            tree.Focus();
            tree.GoTo(FindRow(tree, cut));
        });
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Run(() => tree.GoTo(FindRow(tree, to)));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(expected, Node.ToString(items));
    }

    [TestMethod]
    public void Paste_GoesNowhere_WhenTheItemDoesNotTakeIt()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems(static (_, place) => place.Parent?.Name != "f");
        using var app = Show(tree);
        Cut(app, tree, "b");
        app.Run(() => tree.GoTo(FindRow(tree, "f")));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(Start, Node.ToString(items), "Nobody has asked for the place beside it.");
    }

    [TestMethod]
    public void Paste_MovesAllThatWasCut_OrNothing()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        Cut(app, tree, "e", "d", "e");
        app.Run(() => tree.Expanded.Remove("c"));
        app.Run(() => tree.GoTo(FindRow(tree, "f")));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(Start, Node.ToString(items), "One of them is in a closed item.");
        app.Run(() => tree.Expanded.Add("c"));
        app.Run(() => tree.GoTo(FindRow(tree, "f")));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a[b c[]] f[d e]", Node.ToString(items));
    }

    [TestMethod]
    public void TheArrowAndTheCheckBox_DragNothing()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        tree.Checks = new TreeChecks<Node>(static _ => false, static (_, _) => { });
        using var app = Show(tree);
        var row = app.Find<TreeRow>(static row => row.Index == 0);
        Drag(app, new PointF64(row.Bounds.Left + row.Visual.ArrowPlace.Center.X, row.Bounds.Center.Y), Place(tree, 5));
        Assert.AreEqual(Start, Node.ToString(items));
        app.Run(() => tree.Expanded.Add("a"));
        var check = app.Find<TreeRow>(static row => row.Index == 1).Visual.CheckPart!;
        var place = GetOrigin(check);
        Drag(app, new PointF64(place.X + 8, place.Y + 14), Place(tree, 5));
        Assert.AreEqual(Start, Node.ToString(items));
    }

    [TestMethod]
    public void WhatWasCut_StaysCut_WhenNobodyTakesIt()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems(static (_, place) => place.Parent?.Name != "c");
        using var app = Show(tree);
        Cut(app, tree, "b");
        foreach (var place in (string[])["b", "c"])
        {
            app.Run(() => tree.GoTo(FindRow(tree, place)));
            app.PressKey(Key.V, KeyModifiers.Control);
            Assert.AreEqual(Start, Node.ToString(items));
        }

        app.Run(() => tree.GoTo(FindRow(tree, "f")));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a[c[d]] e f[b]", Node.ToString(items));
    }

    [TestMethod]
    [DataRow(4.1)]
    [DataRow(4.5)]
    [DataRow(4.9)]
    public void WhereNothingGoesBesideAnItem_ItTakesADropOnAllOfIt(double row)
    {
        var items = Node.Parse(Start);
        var log = new List<string>();
        var tree = Create(items);
        tree.ItemOrder = static (x, y) => string.CompareOrdinal(x.Name, y.Name);
        tree.DropOnItems<string>(static (e, _, _) => e.Effect = DropEffect.Copy, (_, item, text) => log.Add($"{text} on {item.Name}"));
        tree.DropInTree<string>(static (e, _, _) => e.Effect = DropEffect.Copy, (_, place, text) => log.Add($"{text} in {place.Parent?.Name}"));
        using var app = Show(tree);
        Drop(app, Place(tree, row));
        Assert.AreEqual("text on e", string.Join(' ', log));
    }

    [TestMethod]
    [DoNotParallelize]
    public void ADrag_AllocatesNothingMore_AfterOneOfItsItemsHasGone()
    {
        var items = Node.Parse("a b c d e f g h");
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        app.Run(() => tree.Selection.Add(["b", "d"]));
        Press(app, Place(tree, 1));
        var step = 0;
        Run();
        var before = app.Allocations(Step);
        app.Run(() => items.RemoveAt(3));
        Run();
        Assert.IsLessThanOrEqualTo(before, app.Allocations(Step));

        void Run()
        {
            for (var i = 0; i < 20; i++)
            {
                Step();
            }
        }

        void Step() => Move(app, Place(tree, ++step % 2 == 0 ? 2.8 : 4.8));
    }

    [TestMethod]
    public void WhileTheTreeIsSortedOrFiltered_NothingMoves()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        tree.ItemOrder = static (x, y) => string.CompareOrdinal(y.Name, x.Name);
        using var app = Show(tree);
        Drag(app, Place(tree, 0), Place(tree, 1.5));
        Assert.AreEqual(Start, Node.ToString(items));
        app.Run(() =>
        {
            tree.ItemOrder = null;
            tree.FilterMode = TreeFilterMode.WithParents;
            tree.ItemFilter = static item => item.Name == "d";
        });
        app.Turn();
        Drag(app, Place(tree, 2), Place(tree, 0.1));
        Assert.AreEqual(Start, Node.ToString(items));
        app.Run(() => tree.ItemFilter = null);
        app.Turn();
        Drag(app, Place(tree, 4), Place(tree, 0.1));
        Assert.AreEqual("e a[b c[d]] f[]", Node.ToString(items));
    }

    [TestMethod]
    public void SomethingFromOutside_GetsAPlace()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).DropInTree<string>(
            (e, place, _) => e.Effect = place.HasParent && place.Parent.Name == "c" ? DropEffect.None : e.Effect,
            (_, place, text) => (place.HasParent ? place.Parent.Items! : items).Insert(place.Index, new Node(text)));
        using var app = Show(tree);
        Drop(app, Place(tree, 1.8));
        Assert.AreEqual("a[b text c[d]] e f[]", Node.ToString(items));
        app.Run(() => items[0].Items!.RemoveAt(1));
        app.Turn();
        Drop(app, Place(tree, 2.5));
        Assert.AreEqual(Start, Node.ToString(items));
        Drop(app, Place(tree, 5.5));
        Assert.AreEqual("a[b c[d]] e f[text]", Node.ToString(items));
    }

    [TestMethod]
    public void WhereTheItemsAreSorted_SomethingGoesIntoAnItem_AndNotBesideOne()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).DropInTree<string>(static (_, _, _) => { }, (_, place, text) => _said.Add($"{text} {(place.HasParent ? place.Parent.Name : "-")} {place.Index}"));
        tree.ItemOrder = static (x, y) => string.CompareOrdinal(x.Name, y.Name);
        using var app = Show(tree);
        foreach (var row in new[] { 0.1, 0.9, 1.5, 2.5, 9 })
        {
            Drop(app, Place(tree, row));
        }

        Assert.AreEqual("text a 2\ntext a 2\ntext c 1", string.Join("\n", _said));
    }

    [TestMethod]
    public void WhatIsReadLater_TakesSomething_ButItsItemsDoNotMove()
    {
        var folder = new LazyItems<Node>(static _ => Task.FromResult<IReadOnlyList<Node>>([new Node("x"), new Node("y")]));
        var (root, other) = (new Node("folder") { Lazy = folder }, new Node("other"));
        var items = new BindableList<Node> { root, other };
        var tree = Create(items).CanMoveItems();
        using var app = Show(tree);
        Drag(app, Place(tree, 1), Place(tree, 0.5));
        Assert.HasCount(2, items);
        app.Run(() => tree.Expanded.Add("folder"));
        app.Turn();
        Assert.AreEqual(4, tree.RowCount);
        Drag(app, Place(tree, 1), Place(tree, 9));
        Assert.HasCount(2, folder.Items);
        Assert.HasCount(2, items);
    }

    [TestMethod]
    public void WhatIsInADraggedItem_LooksLiftedToo()
    {
        var tree = Create(Node.Parse(Start)).CanMoveItems();
        using var app = Show(tree);
        Press(app, Place(tree, 0));
        Move(app, Place(tree, 4.3));
        CollectionAssert.AreEqual(new[] { true, true, true, true, false, false }, Enumerable.Range(0, 6).Select(i => tree.IsLifted(i)).ToArray());
        app.PressKey(Key.Escape);
        Assert.IsFalse(tree.IsLifted(1));
    }

    [TestMethod]
    [DoNotParallelize]
    public void ADrag_AllocatesNoMoreThanInAList()
    {
        var items = Node.Parse(Start);
        var tree = Create(items).CanMoveItems();
        var list = new ListView<string, string>(new BindableList<string>(["a", "b", "c", "d", "e", "f"]), static item => item) { RowHeight = Height, Width = 200 }.CanMoveItems();
        Assert.IsLessThanOrEqualTo(Count(list), Count(tree));

        static long Count(ItemsView list)
        {
            using var app = Show(list);
            Press(app, Place(list, 4));
            var step = 0;
            for (var i = 0; i < 20; i++)
            {
                Step();
            }

            return app.Allocations(Step);

            void Step() => Move(app, Place(list, ++step % 2 == 0 ? 1.8 : 3.8));
        }
    }

    private static TreeView<Node, string> Create(BindableList<Node> items)
    {
        var tree = new TreeView<Node, string>(items, static item => item.Name, static item => item.Lazy is { } lazy ? lazy : item.Items)
        {
            ItemText = static item => item.Name,
            RowHeight = Height,
            SelectionMode = SelectionMode.Several,
            Width = 200,
            Height = 240,
        };
        tree.Expanded.Add(["a", "c", "f"]);
        return tree;
    }

    private static void Cut(TestApplication app, TreeView<Node, string> tree, string key, params string[] others)
    {
        app.Run(() =>
        {
            tree.Focus();
            tree.GoTo(FindRow(tree, key));
            tree.Selection.Add(others);
        });
        app.PressKey(Key.X, KeyModifiers.Control);
    }

    private static int FindRow(TreeView<Node, string> tree, string key) => Enumerable.Range(0, tree.RowCount).Single(i => tree.GetItem(i).Name == key);

    private static TestApplication Show(ItemsView list, bool isRightToLeft = false)
        => new(() => new Window("Test") { Width = 400, Height = 300, Content = new HStack(list) { Padding = new InsetsF64(20), FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight } }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private static PointF64 GetOrigin(Visual visual) => visual.GetPositionInWindow();

    /// <summary>Gets a place in the text of a row: 2.5 is the middle of the third one, and a whole number too.</summary>
    private static PointF64 Place(ItemsView list, double row)
    {
        var origin = GetOrigin(list.Rows);
        return new PointF64(origin.X + 90, origin.Y + list.Rows.Padding.Top + (Height * (row == Math.Floor(row) ? row + .5 : row)));
    }

    private static DragOverlay? FindOverlay(TestApplication app) => app.Window.Layers.Select(static layer => layer.Content).OfType<DragOverlay>().SingleOrDefault();

    private static void Drag(TestApplication app, PointF64 from, PointF64 to)
    {
        Press(app, from);
        Move(app, to);
        Release(app, to);

        // The next press is no double click.
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static void Drop(TestApplication app, PointF64 place)
    {
        app.System.Drag.MoveTo(app.FindWindow("Test"), place);
        app.System.Drag.Drop(new DropContent { Text = "text" });
        app.Turn();
    }

    private static void Press(TestApplication app, PointF64 place)
    {
        Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place });
        Send(app, new InputEvent { Kind = InputEventKind.PointerPressed, Position = place, Button = PointerButton.Left, HeldButtons = PointerButtons.Left });
    }

    private static void Move(TestApplication app, PointF64 place) => Send(app, new InputEvent { Kind = InputEventKind.PointerMoved, Position = place, HeldButtons = PointerButtons.Left });

    private static void Release(TestApplication app, PointF64 place) => Send(app, new InputEvent { Kind = InputEventKind.PointerReleased, Position = place, Button = PointerButton.Left });

    private static void Send(TestApplication app, in InputEvent input) => app.Send(app.Inspector.GetNode(app.Window), input);

    /// <summary>An item that is written as its name, and with brackets when others can be in it.</summary>
    private sealed class Node(string name)
    {
        public string Name => name;

        public BindableList<Node>? Items { get; init; }

        public LazyItems<Node>? Lazy { get; init; }

        public static BindableList<Node> Parse(string text)
        {
            var place = 0;
            return Read();

            BindableList<Node> Read()
            {
                var items = new BindableList<Node>();
                for (; place < text.Length && text[place] != ']'; place++)
                {
                    if (text[place] == ' ')
                    {
                        continue;
                    }

                    var name = text[place].ToString();
                    var hasItems = place + 1 < text.Length && text[place + 1] == '[';
                    place += hasItems ? 2 : 0;
                    items.Add(new Node(name) { Items = hasItems ? Read() : null });
                }

                return items;
            }
        }

        public static string ToString(IEnumerable<Node> items) => string.Join(' ', items.Select(static item => item.Items is { } inside ? $"{item.Name}[{ToString(inside)}]" : item.Name));
    }
}
