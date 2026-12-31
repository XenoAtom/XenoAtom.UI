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

/// <summary>A tree: what opens and closes its items, where the keys go, what is read later, and names that somebody writes.</summary>
[TestClass]
public sealed class TreeViewTests
{
    private readonly BindableList<Entry> _disk =
    [
        new("Projects", new("Melody", new("apps", new Entry("player.cs")), new("drivers"), new("readme.md") { Children = null }), new("Drawing", new Entry("fonts.md") { Children = null })),
        new("Music", new Entry("Songs", new Entry("one.flac") { Children = null })),
        new("notes.txt") { Children = null },
    ];

    [TestMethod]
    public void Tree_KeepsTheContract()
        => ControlContract.Verify(static probe => new TreeViewTests().Create("Projects").OnSelectionChanged(probe.Acted), new ContractOptions
        {
            Change = static control =>
            {
                var tree = (TreeView<Entry, string>)control;
                tree.Selection.Set(tree.Selection.Contains("Melody") ? "Music" : "Melody");
            },
        });

    [TestMethod]
    public void Tree_LooksLikeTimbre() => StateSheet.Capture(static () => new TreeViewTests().Create("Projects", "Melody").With(static tree => tree.Width = 200), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("Hovered", static (app, _) => app.Find(Role.TreeItem, "Drawing").Hover()),
            new("With the keyboard", static (app, tree) =>
            {
                tree.Focus();
                app.PressKey(Key.Down);
                app.PressKey(Key.Down);
            }),
            new("Another name", static (app, _) =>
            {
                app.Find(Role.TreeItem, "apps").Click();
                app.PressKey(Key.F2);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void WhatIsReadLater_LooksLikeTimbre() => StateSheet.Capture(static () =>
    {
        var never = new TaskCompletionSource<IReadOnlyList<Node>>();
        var tree = new TreeView<Node, string>(
        [
            new("Slow", new LazyItems<Node>(_ => never.Task)),
            new("Broken", new LazyItems<Node>(static _ => Task.FromException<IReadOnlyList<Node>>(new IOException("The server does not answer")))),
            new("Trash", null),
        ], static node => node.Name, static node => node.Children) { Name = "Tree", ItemText = static node => node.Name, ItemIcon = static _ => Icons.Folder, Width = 300, Height = 190 };
        tree.Expanded.Add(["Slow", "Broken"]);
        return tree;
    }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            new("After a moment", static (app, _) =>
            {
                app.WaitUntil(() => app.Exists(Role.Button, "Try again"));
                app.Advance(TimeSpan.FromSeconds(1.2));
            }),
            new("With the keyboard", static (app, tree) =>
            {
                app.WaitUntil(() => app.Exists(Role.Button, "Try again"));
                tree.Focus();
                app.PressKey(Key.Home);
                app.PressKey(Key.Down);
                app.PressKey(Key.Down);
            }),
            new("From right to left", static (app, _) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                app.WaitUntil(() => app.Exists(Role.Button, "Try again"));
            }),
        ],
    }).Verify();

    [TestMethod]
    public void Arrow_OpensAndCloses_WithoutSelecting()
    {
        var tree = Create();
        using var app = Show(tree);
        AssertRows(app, "0 Projects", "0 Music", "0 notes.txt");
        var row = app.Find(Role.TreeItem, "Projects").Bounds;
        Click(app, new PointF64(row.Left + 14, row.Center.Y));
        AssertRows(app, "0 Projects", "1 Melody", "1 Drawing", "0 Music", "0 notes.txt");
        Assert.IsEmpty(tree.Selection.Keys);
        Click(app, new PointF64(row.Left + 14, row.Center.Y));
        AssertRows(app, "0 Projects", "0 Music", "0 notes.txt");
    }

    [TestMethod]
    public void Arrow_IsAtTheRight_WhenTheTextGoesToTheLeft()
    {
        var tree = Create();
        tree.FlowDirection = FlowDirection.RightToLeft;
        using var app = Show(tree);
        var row = app.Find(Role.TreeItem, "Projects").Bounds;
        Click(app, new PointF64(row.Right - 14, row.Center.Y));
        AssertRows(app, "0 Projects", "1 Melody", "1 Drawing", "0 Music", "0 notes.txt");
        app.PressKey(Key.Home);
        app.PressKey(Key.Left);
        Assert.AreEqual("Melody", Current(tree));
        app.PressKey(Key.Right);
        Assert.AreEqual("Projects", Current(tree));
    }

    [TestMethod]
    public void DoubleClick_OpensAndActivates()
    {
        var log = new List<string>();
        var tree = Create().OnActivated(e => log.Add(e.Value.Name));
        using var app = Show(tree);
        app.Find(Role.TreeItem, "Music").DoubleClick();
        AssertRows(app, "0 Projects", "0 Music", "1 Songs", "0 notes.txt");
        app.Find(Role.TreeItem, "notes.txt").DoubleClick();
        Assert.AreEqual("Music, notes.txt", string.Join(", ", log));
    }

    [TestMethod]
    public void Keys_GoInAndOut()
    {
        var tree = Create();
        using var app = Show(tree);
        app.Run(() => tree.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        Assert.AreEqual("Projects", Current(tree));
        app.PressKey(Key.Right);
        Assert.AreEqual("Melody", Current(tree));
        app.PressKey(Key.Right);
        app.PressKey(Key.Right);
        Assert.AreEqual("apps", Current(tree));
        AssertRows(app, "0 Projects", "1 Melody", "2 apps", "2 drivers", "2 readme.md", "1 Drawing", "0 Music", "0 notes.txt");
        Assert.Contains("\"Drawing\", 2 of 2, level 2 (Collapsed)", app.GetTree());
        app.PressKey(Key.Down);

        // Nothing is in it, so it goes out at once.
        app.PressKey(Key.Left);
        Assert.AreEqual("Melody", Current(tree));
        app.PressKey(Key.Left);
        Assert.AreEqual("Melody", Current(tree));
        AssertRows(app, "0 Projects", "1 Melody", "1 Drawing", "0 Music", "0 notes.txt");
        app.PressKey(Key.Left);
        Assert.AreEqual("Projects", Current(tree));
        app.PressKey(Key.Right, KeyModifiers.Alt);
        Assert.AreEqual(10, tree.ItemCount);
        app.PressKey(Key.Left, KeyModifiers.Alt);
        AssertRows(app, "0 Projects", "0 Music", "0 notes.txt");
        Assert.IsTrue(tree.Expanded.IsEmpty);
    }

    [TestMethod]
    public void Closing_TakesTheChoiceOut()
    {
        var tree = Create("Projects", "Melody");
        tree.SelectionMode = SelectionMode.Several;
        using var app = Show(tree);
        app.Find(Role.TreeItem, "apps").Click();
        app.Find(Role.TreeItem, "Projects").Collapse();
        Assert.AreEqual("Projects", Current(tree));
        Assert.AreEqual("Projects", string.Join(", ", tree.Selection.Keys));

        // What is in it opens as it was.
        app.Find(Role.TreeItem, "Projects").Expand();
        AssertRows(app, "0 Projects", "1 Melody", "2 apps", "2 drivers", "2 readme.md", "1 Drawing", "0 Music", "0 notes.txt");
    }

    [TestMethod]
    public void AfterADelete_TheNextOneBesideIsCurrent()
    {
        var tree = Create("Projects", "Melody");
        using var app = Show(tree);
        var projects = _disk[0].Children!;
        app.Run(() => tree.GoTo(2));
        app.Run(() => projects.RemoveAt(0));
        Assert.AreEqual("Drawing", Current(tree));
        app.Run(() => projects.RemoveAt(0));
        Assert.AreEqual("Projects", Current(tree));
    }

    [TestMethod]
    public void AChangeInside_KeepsTheOtherRows()
    {
        var tree = Create("Projects", "Melody", "Music");
        using var app = Show(tree);
        var before = app.Find(Role.TreeItem, "Songs").Number;
        app.Run(() => _disk[0].Children![0].Children!.Add(new Entry("new.md") { Children = null }));
        AssertRows(app, "0 Projects", "1 Melody", "2 apps", "2 drivers", "2 readme.md", "2 new.md", "1 Drawing", "0 Music", "1 Songs", "0 notes.txt");
        Assert.AreEqual(before, app.Find(Role.TreeItem, "Songs").Number);
    }

    [TestMethod]
    public void Children_ComeLater_AndCanFail()
    {
        var works = new List<TaskCompletionSource<IReadOnlyList<Node>>>();
        LazyItems<Node> Read(string name) => new(_ =>
        {
            works.Add(new TaskCompletionSource<IReadOnlyList<Node>>());
            return works[^1].Task;
        });
        var tree = new TreeView<Node, string>([new("Server", Read("Server"))], static node => node.Name, static node => node.Children) { Name = "Tree", ItemText = static node => node.Name };
        using var app = Show(tree);
        app.Run(() => tree.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        app.WaitUntil(() => works.Count == 1);
        Assert.AreEqual(SemanticStates.Busy, app.Find(Role.TreeItem, "Server").States & SemanticStates.Busy);
        works[0].SetException(new IOException("The server does not answer."));
        app.WaitUntil(() => tree.ItemCount == 2);
        AssertRows(app, "0 Server", "1 The server does not answer.");
        Assert.AreEqual((SemanticStates)0, app.Find(Role.TreeItem, "Server").States & SemanticStates.Busy);
        app.PressKey(Key.Down);
        app.PressKey(Key.Enter);
        app.WaitUntil(() => works.Count == 2);
        AssertRows(app, "0 Server");
        Assert.AreEqual("Server", Current(tree));

        // The answer comes from another thread.
        _ = Task.Run(() => works[1].SetResult([new Node("a", null), new Node("b", Read("b"))]));
        app.WaitUntil(() => tree.ItemCount == 3);
        AssertRows(app, "0 Server", "1 a", "1 b");
        app.Find(Role.TreeItem, "b").Expand();
        app.WaitUntil(() => works.Count == 3);
        app.Find(Role.TreeItem, "b").Collapse();
        works[2].SetResult([new Node("late", null)]);
        app.Run(static () => { });
        AssertRows(app, "0 Server", "1 a", "1 b");
    }

    [TestMethod]
    public void TryAgain_IsAButton()
    {
        var tries = 0;
        var children = new LazyItems<Node>(_ => ++tries == 1 ? Task.FromException<IReadOnlyList<Node>>(new IOException("No.")) : Task.FromResult<IReadOnlyList<Node>>([new Node("a", null)]));
        var tree = new TreeView<Node, string>([new("Server", children)], static node => node.Name, static node => node.Children) { Name = "Tree", ItemText = static node => node.Name };
        using var app = Show(tree);
        app.Find(Role.TreeItem, "Server").Expand();
        app.WaitUntil(() => tree.ItemCount == 2);
        app.Find(Role.Button, "Try again").Click();
        app.WaitUntil(() => children.IsLoaded);
        AssertRows(app, "0 Server", "1 a");
        Assert.AreEqual(2, tries);
    }

    [TestMethod]
    public void Reveal_OpensTheWay_AndANewerOneEndsIt()
    {
        var works = new Dictionary<string, TaskCompletionSource<IReadOnlyList<Node>>>();
        LazyItems<Node> Read(string name) => new(_ => (works[name] = new()).Task);
        var tree = new TreeView<Node, string>([new("a", Read("a")), new("z", null)], static node => node.Name, static node => node.Children) { Name = "Tree", ItemText = static node => node.Name };
        using var app = Show(tree);
        Task<bool>? first = null, second = null, missing = null;
        app.Run(() => first = tree.RevealAsync(["a", "b", "c"]));
        app.WaitUntil(() => works.ContainsKey("a"));
        works["a"].SetResult([new Node("b", Read("b"))]);
        app.WaitUntil(() => works.ContainsKey("b"));
        works["b"].SetResult([new Node("c", null)]);
        app.WaitUntil(() => first!.IsCompleted);
        Assert.IsTrue(first!.Result);
        Assert.AreEqual("c", Current(tree));
        Assert.AreEqual("c", string.Join(", ", tree.Selection.Keys));
        app.Run(() => missing = tree.RevealAsync(["a", "x"]));
        Assert.IsFalse(missing!.Result);
        app.Run(() =>
        {
            _ = tree.Expanded.Remove("a");
            _ = tree.Expanded.Remove("b");
        });
        app.Run(() => second = tree.RevealAsync(["z"]));
        Assert.IsTrue(second!.Result);
        Assert.AreEqual("z", Current(tree));
    }

    [TestMethod]
    public void Rename_ChecksAndKeeps()
    {
        var tree = Create("Projects", "Melody");
        using var app = Show(tree);
        app.Run(() =>
        {
            tree.Focus();
            tree.GoTo(4);
        });
        app.PressKey(Key.F2);
        Assert.IsTrue(tree.IsRenaming);
        app.Type("about");
        app.PressKey(Key.Enter);
        Assert.IsFalse(tree.IsRenaming);
        Assert.IsTrue(tree.IsFocused);

        // Only the name was selected, so the ending has stayed.
        AssertRows(app, "0 Projects", "1 Melody", "2 apps", "2 drivers", "2 about.md", "1 Drawing", "0 Music", "0 notes.txt");
        Assert.AreEqual("about.md", Current(tree));

        // An open one stays open with its new name.
        app.Run(() => tree.GoTo(1));
        app.PressKey(Key.F2);
        app.Type("a/b");
        app.PressKey(Key.Enter);
        Assert.IsTrue(tree.IsRenaming);
        app.PressKey(Key.Escape);
        Assert.IsFalse(tree.IsRenaming);
        app.PressKey(Key.F2);
        app.Type("Song");
        app.PressKey(Key.Enter);
        AssertRows(app, "0 Projects", "1 Song", "2 apps", "2 drivers", "2 about.md", "1 Drawing", "0 Music", "0 notes.txt");
        Assert.IsTrue(tree.Expanded.Contains("Song"));
        Assert.IsFalse(tree.Expanded.Contains("Melody"));
    }

    [TestMethod]
    public void Rename_EndsWithAPressOutside()
    {
        var tree = Create();
        using var app = Show(tree);
        app.Run(() => tree.GoTo(2));
        app.Run(() => Assert.IsTrue(tree.BeginRename()));
        app.Type("list");
        app.Find(Role.TreeItem, "Music").Click();
        AssertRows(app, "0 Projects", "0 Music", "0 list.txt");
        Assert.AreEqual("Music", Current(tree));
    }

    [TestMethod]
    public void DeepTree_KeepsRoomForTheNames()
    {
        var entry = new Entry("49") { Children = null };
        for (var i = 48; i >= 0; i--)
        {
            entry = new Entry($"{i}", entry);
        }

        var tree = Create([entry]);
        tree.Expanded.SetAll();
        using var app = Show(tree);
        app.Run(() => tree.GoTo(49));
        app.FinishMotion();
        var row = app.Find(Role.TreeItem, "49");
        Assert.AreEqual(49, row.Node.Level);
        Assert.IsLessThan(row.Bounds.Center.X + 60, app.FindAll<TextBlock>().Max(static text => text.Bounds.Left));
    }

    [TestMethod]
    public void Groups_AreRefused()
    {
        var tree = Create();
        tree.ItemGroup = static entry => entry.Name;
        var error = Assert.Throws<InvalidOperationException>(() => Show(tree).Dispose());
        Assert.Contains("cannot have groups", error.Message);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Moving_AllocatesNothing()
    {
        var tree = Create("Projects", "Melody", "Music");
        using var app = Show(tree);
        app.Run(() => tree.Focus());
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
        }

        Assert.AreEqual(0, app.Allocations(() =>
        {
            app.PressKey(Key.Down);
            app.PressKey(Key.Up);
        }));
    }

    private static string Current(TreeView<Entry, string> tree) => tree.GetKey(tree.CurrentIndex);

    private static string Current(TreeView<Node, string> tree) => tree.GetKey(tree.CurrentIndex);

    private static void AssertRows(TestApplication app, params string[] rows)
        => Assert.AreEqual(string.Join("\n", rows), string.Join("\n", app.FindAll(Role.TreeItem).OrderBy(static row => row.Bounds.Top).Select(static row => $"{row.Node.Level} {row.Name}")));

    private static void Click(TestApplication app, PointF64 position)
    {
        app.MovePointer(position);
        app.Send(new InputEvent { Kind = InputEventKind.PointerPressed, Position = position, Button = PointerButton.Left });
        app.Send(new InputEvent { Kind = InputEventKind.PointerReleased, Position = position, Button = PointerButton.Left });
    }

    private static TestApplication Show(Visual content) => new(() => new Window("Test") { Width = 300, Height = 420, Content = content }, new TestOptions { KeyboardStyle = KeyboardStyle.Windows });

    private TreeView<Entry, string> Create(params ReadOnlySpan<string> open) => Create(_disk, open);

    private static TreeView<Entry, string> Create(BindableList<Entry> disk, params ReadOnlySpan<string> open)
    {
        var tree = new TreeView<Entry, string>(disk, static entry => entry.Name, static entry => entry.Children)
        {
            Name = "Files",
            ItemText = static entry => entry.Name,
            ItemIcon = static entry => entry.Children is null ? Icons.File : Icons.Folder,
            Height = 260,
        };
        tree.Rename = new TreeRename<Entry>(static entry => entry.Name, (entry, name) => Replace(disk, entry, name))
        {
            Validate = static (_, name) => name.Contains('/') ? "A name has no /." : null,
            GetSelected = static (_, name) => name.LastIndexOf('.') is > 0 and var dot ? dot : name.Length,
        };
        foreach (var name in open)
        {
            tree.Expanded.Add(name);
        }

        return tree;
    }

    private static bool Replace(BindableList<Entry> list, Entry entry, string name)
    {
        if (list.IndexOf(entry) is >= 0 and var index)
        {
            list[index] = new Entry(name) { Children = entry.Children };
            return true;
        }

        return list.Any(child => child.Children is { } children && Replace(children, entry, name));
    }

    private sealed class Entry(string name, params Entry[] children)
    {
        public string Name { get; } = name;

        public BindableList<Entry>? Children { get; init; } = new(children);
    }

    private sealed record Node(string Name, LazyItems<Node>? Children);
}
