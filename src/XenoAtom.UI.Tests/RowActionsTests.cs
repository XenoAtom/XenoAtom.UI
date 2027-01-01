// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Hosting;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>The buttons at the end of a row, and its menu: who sees them, what they do, and that the others have none.</summary>
[TestClass]
public sealed partial class RowActionsTests
{
    private readonly List<string> _log = [];

    private readonly BindableList<Note> _notes = [new("one"), new("two"), new("three"), new("four")];

    [TestMethod]
    public void Buttons_AreAtThePointedRow_AndHaveItsItem()
    {
        using var app = Show(CreateTree());
        Assert.IsFalse(app.Exists(Role.Button));

        app.Find(Role.TreeItem, "two").Hover();
        Assert.HasCount(1, app.FindAll(Role.ToggleButton, "Star"));
        app.Find(Role.ToggleButton, "Star").Click();
        Assert.IsTrue(_notes[1].IsStarred);
        Assert.IsTrue(app.Find(Role.ToggleButton, "Star").IsChecked);

        // The same buttons are not made for the next row, but it has the same ones.
        app.Find(Role.TreeItem, "three").Hover();
        var star = app.Find(Role.ToggleButton, "Star");
        Assert.IsFalse(star.IsChecked);
        star.Click();
        Assert.IsTrue(_notes[2].IsStarred);

        app.LeavePointer();
        Assert.IsFalse(app.Exists(Role.ToggleButton));
    }

    [TestMethod]
    public void Press_OfAButton_DoesNotSelectOrActivate()
    {
        var tree = CreateTree();
        tree.ActivatesOnClick = true;
        tree.OnActivated(e => _log.Add($"activated {e.Value.Name}"));
        using var app = Show(tree);
        app.Find(Role.TreeItem, "two").Hover();
        app.Find(Role.ToggleButton, "Star").Click();
        app.Find(Role.ToggleButton, "Star").DoubleClick();
        Assert.IsEmpty(tree.Selection.Keys);
        Assert.IsEmpty(_log);
    }

    [TestMethod]
    public void Row_KeepsItsHeightAndItsText_WhileTheButtonsCome()
    {
        var tree = CreateTree();
        tree.ItemDetail = static note => note.Name == "two" ? "a second line" : null;
        tree.ItemEnd = static _ => "yesterday";
        using var app = Show(tree);
        var before = app.FindAll(Role.TreeItem).Select(static row => row.Bounds).ToArray();
        var name = app.Find(Role.TreeItem, "two").Bounds;
        app.Find(Role.TreeItem, "two").Hover();
        CollectionAssert.AreEqual(before, app.FindAll(Role.TreeItem).Select(static row => row.Bounds).ToArray());
        Assert.AreEqual(name, app.Find(Role.TreeItem, "two").Bounds);
        var star = app.Find(Role.ToggleButton, "Star").Bounds;
        Assert.IsGreaterThanOrEqualTo(name.Top, star.Top);
        Assert.IsLessThanOrEqualTo(name.Top + 30, star.Bottom, "The buttons are beside the first line.");
    }

    [TestMethod]
    public void Keys_ReachTheButtons_AndEscapeComesBack()
    {
        var tree = CreateTree();
        using var app = Show(tree);
        tree.Focus();
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        Assert.AreEqual(1, tree.CurrentIndex);
        Assert.HasCount(1, app.FindAll(Role.ToggleButton, "Star"));

        app.PressKey(Key.Tab);
        Assert.IsTrue(app.Find(Role.ToggleButton, "Star").IsFocused);
        app.PressKey(Key.Space);
        Assert.IsTrue(_notes[1].IsStarred);
        app.PressKey(Key.Right);
        Assert.IsTrue(app.Find(Role.Button, "More").IsFocused);
        Assert.AreEqual(1, tree.CurrentIndex);

        app.PressKey(Key.Escape);
        Assert.IsTrue(tree.IsFocused);
        app.PressKey(Key.Down);
        Assert.AreEqual(2, tree.CurrentIndex);
    }

    [TestMethod]
    [DataRow("button")]
    [DataRow("right")]
    [DataRow("key")]
    [DataRow("tool")]
    [DataRow("finger")]
    public void EachWay_OpensTheSameMenu(string way)
    {
        var tree = CreateTree();
        using var app = Show(tree);
        var row = app.Find(Role.TreeItem, "two");
        switch (way)
        {
            case "button":
                row.Hover();
                app.Find(Role.Button, "More").Click();
                break;
            case "right":
                row.RightClick();
                break;
            case "key":
                tree.Focus();
                app.PressKey(Key.Down);
                app.PressKey(Key.Down);
                app.PressKey(Key.F10, KeyModifiers.Shift);
                break;
            case "tool":
                row.ShowMenu();
                break;
            default:
                var touch = new InputEvent { PointerKind = PointerKind.Touch, PointerId = 7, Position = row.Bounds.Center, HeldButtons = PointerButtons.Left };
                app.Send(touch with { Kind = InputEventKind.PointerPressed, Button = PointerButton.Left });
                app.Advance(TimeSpan.FromSeconds(1));
                app.Send(touch with { Kind = InputEventKind.PointerReleased, Button = PointerButton.Left, HeldButtons = PointerButtons.None });
                break;
        }

        CollectionAssert.AreEqual(new[] { "Star", "Delete two" }, app.FindAll(Role.MenuItem).Select(static item => item.Name).ToArray());
        app.Find(Role.MenuItem, "Delete two").Click();
        CollectionAssert.AreEqual(new[] { "one", "three", "four" }, _notes.Select(static note => note.Name).ToArray());
        Assert.IsFalse(app.Exists(Role.MenuItem));
    }

    [TestMethod]
    public void Menu_IsForAllSelectedItems_WhenTheRowIsOneOfThem()
    {
        var tree = CreateTree();
        tree.Selection.Add(["one", "three"]);
        using var app = Show(tree);
        app.Find(Role.TreeItem, "three").RightClick();

        // An action is for one item, so it is not there.
        CollectionAssert.AreEqual(new[] { "Delete 2 notes" }, app.FindAll(Role.MenuItem).Select(static item => item.Name).ToArray());
        app.PressKey(Key.Escape);
        Assert.HasCount(2, tree.Selection.Keys);

        // Another row is selected first.
        app.Find(Role.TreeItem, "two").RightClick();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Delete two"));
        CollectionAssert.AreEqual(new[] { "two" }, tree.Selection.Keys.ToArray());
        app.PressKey(Key.Escape);

        tree.Selection.Add(["one", "three"]);
        app.Find(Role.TreeItem, "one").RightClick();
        app.Find(Role.MenuItem, "Delete 3 notes").Click();
        CollectionAssert.AreEqual(new[] { "four" }, _notes.Select(static note => note.Name).ToArray());
    }

    [TestMethod]
    public void Row_KeepsItsButtons_WhileItsMenuIsOpen()
    {
        using var app = Show(CreateTree());
        app.Find(Role.TreeItem, "two").Hover();
        app.Find(Role.Button, "More").Click();
        app.Find(Role.MenuItem, "Delete two").Hover();
        Assert.IsTrue(app.Exists(Role.ToggleButton, "Star"));
        Assert.IsTrue(app.Find<TreeRow>(static row => row.ShowsActions).Visual.IsMenuOpen);
        app.PressKey(Key.Escape);
        app.LeavePointer();
        Assert.IsFalse(app.Exists(Role.ToggleButton));
        Assert.IsFalse(app.FindAll<TreeRow>().Any(static row => row.Visual.IsMenuOpen));
    }

    [TestMethod]
    public void Menu_Closes_WhenItsItemGoes()
    {
        using var app = Show(CreateTree());
        app.Find(Role.TreeItem, "two").RightClick();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Delete two"));
        app.Run(() => _notes.RemoveAt(1));
        app.FinishMotion();
        Assert.IsFalse(app.Exists(Role.MenuItem));
    }

    [TestMethod]
    public void ShownWhen_LeavesButtonsOut()
    {
        var tree = CreateTree();
        tree.ItemActions = [new("Star", Icons.Star, static _ => { }) { ShownWhen = static note => note.Name != "one" }];
        tree.ItemMenu = null;
        using var app = Show(tree);
        app.Find(Role.TreeItem, "one").Hover();
        Assert.IsFalse(app.Exists(Role.Button));
        app.Find(Role.TreeItem, "one").RightClick();
        Assert.IsFalse(app.Exists(Role.MenuItem));
        app.Find(Role.TreeItem, "two").Hover();
        Assert.IsTrue(app.Exists(Role.Button, "Star"));

        // Without a menu of the app, the actions are one. Nobody needs a button for it while all have room.
        Assert.IsFalse(app.Exists(Role.Button, "More"));
        app.Find(Role.TreeItem, "two").RightClick();
        Assert.IsTrue(app.Exists(Role.MenuItem, "Star"));
    }

    [TestMethod]
    public void NarrowRow_PutsButtonsIntoTheMenu()
    {
        var tree = CreateTree();
        tree.ItemMenu = null;
        tree.ItemActions = [.. Enumerable.Range(1, 6).Select(i => new ItemAction<Note>($"Action {i}", Icons.Star, note => _log.Add($"{i} {note.Name}")))];
        tree.Width = 150;
        using var app = Show(tree);
        app.Find(Role.TreeItem, "two").Hover();
        Assert.IsLessThan(6, app.FindAll(Role.Button, static node => node.Name!.StartsWith("Action", StringComparison.Ordinal)).Count);
        app.Find(Role.Button, "More").Click();
        app.Find(Role.MenuItem, "Action 6").Click();
        CollectionAssert.AreEqual(new[] { "6 two" }, _log);
    }

    [TestMethod]
    public void AMenuOfTheAppForTheWholeList_Stays()
    {
        var tree = CreateTree();
        tree.ContextMenu(new Menu(new MenuItem("Own", () => { })));
        using var app = Show(tree);
        app.Find(Role.TreeItem, "two").RightClick();
        CollectionAssert.AreEqual(new[] { "Own" }, app.FindAll(Role.MenuItem).Select(static item => item.Name).ToArray());
    }

    [TestMethod]
    public void AsyncAction_IsOffWhileItRuns()
    {
        var done = new TaskCompletionSource();
        var tree = CreateTree();
        tree.ItemActions = [new("Send", Icons.Play, _ => done.Task)];
        using var app = Show(tree);
        app.Find(Role.TreeItem, "two").Hover();
        app.Find(Role.Button, "Send").Click();
        Assert.IsFalse(app.Find(Role.Button, "Send").IsEnabled);
        app.Run(done.SetResult);
        app.WaitUntil(() => app.Find(Role.Button, "Send").IsEnabled);
    }

    [TestMethod]
    public void Buttons_LeaveWhileSomebodyWritesAName()
    {
        var tree = CreateTree();
        tree.Rename = new TreeRename<Note>(static note => note.Name, static (note, name) => note.Name = name);
        using var app = Show(tree);
        app.Find(Role.TreeItem, "two").Click();
        Assert.IsTrue(app.Exists(Role.Button, "More"));
        app.PressKey(Key.F2);
        Assert.IsFalse(app.Exists(Role.Button, "More"));
        app.Type("new");
        app.PressKey(Key.Enter);
        Assert.AreEqual("new", _notes[1].Name);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Buttons_AreAtTheEndOfEachKindOfRow(bool isRightToLeft)
    {
        Visual[] lists =
        [
            new ListView<Note, string>(_notes, static note => note.Key) { ItemText = static note => note.Name, ItemActions = CreateActions() },
            new SelectionList<Note, string>(_notes, static note => note.Key) { ItemText = static note => note.Name, ItemActions = CreateActions() },
            new TileView<Note, string>(_notes, static note => note.Key) { ItemText = static note => note.Name, ItemActions = CreateActions(), TileWidth = 200 },
            new TreeView<Note, string>(_notes, static note => note.Key, static _ => TreeItems<Note>.None) { ItemText = static note => note.Name, ItemActions = CreateActions() },
        ];
        foreach (var list in lists)
        {
            list.Width = 300;
            list.Height = 300;
            if (isRightToLeft)
            {
                list.FlowDirection = FlowDirection.RightToLeft;
            }

            using var app = Show(list);
            var row = app.Find<ItemRow>(static row => row.Index == 1);
            row.Hover();
            var (place, star) = (app.Find<ItemRow>(static row => row.Index == 1).Bounds, app.Find(Role.ToggleButton, "Star").Bounds);
            Assert.IsInRange(0, 12, isRightToLeft ? star.Left - place.Left : place.Right - star.Right, $"{list}");
            Assert.IsGreaterThanOrEqualTo(place.Top, star.Top, $"{list}");
            app.Find(Role.ToggleButton, "Star").Click();
            Assert.IsTrue(_notes[1].IsStarred, $"{list}");
            _notes[1].IsStarred = false;
        }
    }

    [TestMethod]
    public void RowsWithoutRoomForThem_SaySo()
    {
        var log = new LogView(new LogDocument()) { ItemActions = [new("Star", Icons.Star, static _ => { })], Width = 200, Height = 100 };
        Assert.ThrowsExactly<InvalidOperationException>(() => Show(log).Dispose());
    }

    [TestMethod]
    public void OneClick_Activates_AndArrowsDoNot()
    {
        var tree = CreateTree();
        tree.ActivatesOnClick = true;
        tree.OnActivated(e => _log.Add(e.Value.Name));
        using var app = Show(tree);
        app.Find(Role.TreeItem, "two").Click();
        CollectionAssert.AreEqual(new[] { "two" }, _log);
        app.Find(Role.TreeItem, "three").DoubleClick();
        CollectionAssert.AreEqual(new[] { "two", "three" }, _log);
        app.PressKey(Key.Down);
        app.Find(Role.TreeItem, "one").RightClick();
        app.PressKey(Key.Escape);
        Assert.HasCount(2, _log);
        app.PressKey(Key.Enter);
        Assert.HasCount(3, _log);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Pointer_OverTheRows_AllocatesNothing()
    {
        var notes = new BindableList<Note>(Enumerable.Range(0, 1000).Select(static i => new Note($"{i}")));
        var tree = new TreeView<Note, string>(notes, static note => note.Key, static _ => TreeItems<Note>.None)
        {
            ItemText = static note => note.Name, ItemEnd = static _ => "now", ItemActions = CreateActions(), Width = 300, Height = 300, RowHeight = 28,
        };
        using var app = Show(tree);
        for (var round = 0; round < 3; round++)
        {
            Move();
        }

        Assert.AreEqual(0, app.Allocations(Move));

        void Move()
        {
            for (var y = 10; y < 290; y += 7)
            {
                app.MovePointer(new PointF64(100, y));
            }
        }
    }

    [TestMethod]
    public void RowsThatNobodyPointsAt_HaveNoButtons()
    {
        using var app = Show(CreateTree());
        app.Find(Role.TreeItem, "two").Hover();
        Assert.AreEqual(1, app.FindAll<TreeRow>().Count(static row => row.Visual.Strip is not null));
    }

    private static ItemAction<Note>[] CreateActions() => [new("Star", Icons.Star, static note => note.IsStarred ^= true) { CheckedWhen = static note => note.IsStarred }];

    private static TestApplication Show(Visual visual) => TestApplication.Show(visual, new TestOptions { HasMotion = false });

    private TreeView<Note, string> CreateTree() => new(_notes, static note => note.Key, static _ => TreeItems<Note>.None)
    {
        Name = "Notes",
        ItemText = static note => note.Name,
        ItemActions = CreateActions(),
        ItemMenu = new(items => new Menu(new MenuItem(items is [var note] ? $"Delete {note.Name}" : $"Delete {items.Count} notes", () => Delete(items)))),
        SelectionMode = SelectionMode.Several,
        Width = 300,
        Height = 240,
    };

    private void Delete(IReadOnlyList<Note> notes)
    {
        foreach (var note in notes)
        {
            _notes.Remove(note);
        }
    }

    private sealed partial class Note(string name)
    {
        public string Key { get; } = name;

        [Bindable]
        public partial string Name { get; set; } = name;

        [Bindable]
        public partial bool IsStarred { get; set; }
    }
}
