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

/// <summary>A grid whose items have others in them: the column with the arrows, the keys, the search that keeps the parents, and the order of each level.</summary>
[TestClass]
public sealed class DataGridTreeTests
{
    private readonly BindableList<Entry> _disk =
    [
        new(1, "Projects", 0, new BindableList<Entry>
        {
            new(2, "Melody", 0, new BindableList<Entry> { new(3, "player.cs", 48, TreeItems<Entry>.None), new(4, "mixer.cs", 12, TreeItems<Entry>.None) }),
            new(5, "readme.md", 3, TreeItems<Entry>.None),
        }),
        new(6, "Music", 0, new BindableList<Entry> { new(7, "one.flac", 31_000, TreeItems<Entry>.None) }),
        new(8, "notes.txt", 2, TreeItems<Entry>.None),
    ];

    [TestMethod]
    public void TreeWithColumns_KeepsTheContract()
        => ControlContract.Verify(static probe => new DataGridTreeTests().Create(1).With(static grid => grid.Height = 160).OnSelectionChanged(probe.Acted), new ContractOptions
        {
            Change = static control =>
            {
                var grid = (DataGrid<Entry, int>)control;
                grid.Selection.Set(grid.Selection.Contains(2) ? 6 : 2);
            },
        });

    [TestMethod]
    public void TreeWithColumns_LooksLikeTimbre() => StateSheet.Capture(static () => new DataGridTreeTests().Create(1, 2).With(static grid => (grid.Width, grid.Height) = (380, 240)), new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States =
        [
            ControlState.Normal,
            new("At a cell of the tree", static (app, visual) =>
            {
                visual.Focus();
                app.PressKey(Key.Home);
                app.PressKey(Key.Down);
                app.PressKey(Key.Right);
            }),
            new("Another name", static (app, visual) =>
            {
                visual.Focus();
                app.PressKey(Key.Home);
                app.PressKey(Key.Down);
                app.PressKey(Key.F2);
            }),
            new("A search", static (_, visual) =>
            {
                Get(visual).Expanded.Clear();
                Get(visual).ShowsFilters = true;
                Get(visual).Columns[0].Filter = ".cs";
            }),
            new("The arrows in another column", static (_, visual) =>
            {
                var grid = Get(visual);
                grid.TreeColumn = grid.Columns[1];
                grid.Columns[1].Width = Track.Fixed(150);
            }),
            new("It stays", static (_, visual) =>
            {
                Get(visual).FrozenColumns = 1;
                Get(visual).Columns[0].Width = Track.Fixed(220);
                Get(visual).Columns[1].Width = Track.Fixed(260);
                Get(visual).ScrollPart.Offset = new PointF64(60, 0);
            }),
            ControlState.Disabled,
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
        ],
    }).Verify();

    [TestMethod]
    public void WhatIsReadLater_LooksLikeTimbre() => StateSheet.Capture(static () =>
    {
        var never = new TaskCompletionSource<IReadOnlyList<Entry>>();
        var grid = CreateGrid(
        [
            new(1, "Slow", 0, new LazyItems<Entry>(_ => never.Task)),
            new(2, "Broken", 0, new LazyItems<Entry>(static _ => Task.FromException<IReadOnlyList<Entry>>(new IOException("The server does not answer")))),
            new(3, "Many", 0, new PagedItems<Entry>((_, _) => never.Task.ContinueWith(static _ => new Page<Entry>([], 0), TaskScheduler.Default))),
        ]);
        grid.Expanded.Add([1, 2, 3]);
        return grid.With(static grid => (grid.Width, grid.Height) = (380, 200));
    }, new StateSheetOptions
    {
        Scale = 1,
        Skins = [Skin.Default, new DraftSkin()],
        States = [new("After a moment", static (app, _) => app.Advance(TimeSpan.FromSeconds(1)))],
    }).Verify();

    [TestMethod]
    public void Arrow_OpensAndCloses_WithoutASelection()
    {
        var grid = Create();
        using var app = TestApplication.Show(grid);
        AssertRows(grid, "Projects Music notes.txt");
        PressArrow(app, grid, 0, level: 0);
        AssertRows(grid, "Projects Melody readme.md Music notes.txt");
        Assert.IsTrue(grid.Selection.IsEmpty);
        PressArrow(app, grid, 1, level: 1);
        AssertRows(grid, "Projects Melody player.cs mixer.cs readme.md Music notes.txt");
        PressArrow(app, grid, 0, level: 0);
        AssertRows(grid, "Projects Music notes.txt");

        // What was open in it is so again. An item without an arrow has nothing there, so it is selected.
        PressArrow(app, grid, 0, level: 0);
        AssertRows(grid, "Projects Melody player.cs mixer.cs readme.md Music notes.txt");
        PressArrow(app, grid, 6, level: 0);
        Assert.IsTrue(grid.Selection.Contains(8));
    }

    [TestMethod]
    public void DoubleClick_OpensAnItem_WhereNobodyCanWrite()
    {
        var grid = Create();
        using var app = TestApplication.Show(grid);
        DoubleClick(app, grid, 0, x: app.Find(Role.ColumnHeader, "Size").Bounds.Left + 20 - GetRow(grid, 0).Left);
        AssertRows(grid, "Projects Melody readme.md Music notes.txt");
        Assert.IsFalse(grid.IsEditing);

        // The name can be written.
        DoubleClick(app, grid, 0, x: 60);
        Assert.IsTrue(grid.IsEditing);
        app.Type("Work");
        app.PressKey(Key.Enter);
        AssertRows(grid, "Work Melody readme.md Music notes.txt");
    }

    [TestMethod]
    public void Keys_OpenInTheTreeColumn_AndGoToTheNextOne()
    {
        var grid = Create();
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.Focus());
        app.PressKey(Key.Home);
        app.PressKey(Key.Right);
        AssertRows(grid, "Projects Melody readme.md Music notes.txt");
        Assert.AreEqual(0, grid.CurrentIndex);
        app.PressKey(Key.Right);
        Assert.AreSame(grid.Columns[1], grid.CurrentColumn);
        app.PressKey(Key.Down);

        // In another column they only go to the side.
        app.PressKey(Key.Right);
        Assert.AreSame(grid.Columns[1], grid.CurrentColumn);
        app.PressKey(Key.Left);
        Assert.AreSame(grid.Columns[0], grid.CurrentColumn);
        AssertRows(grid, "Projects Melody readme.md Music notes.txt");
        app.PressKey(Key.Left);
        Assert.AreEqual(0, grid.CurrentIndex);
        app.PressKey(Key.Left);
        AssertRows(grid, "Projects Music notes.txt");

        // All of it, from any column.
        app.PressKey(Key.Right, KeyModifiers.Alt);
        AssertRows(grid, "Projects Melody player.cs mixer.cs readme.md Music notes.txt");
        app.PressKey(Key.Left, KeyModifiers.Alt);
        AssertRows(grid, "Projects Music notes.txt");
    }

    [TestMethod]
    public void AppSaysWhatIsOpen()
    {
        var grid = Create();
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.ExpandTo(1));
        AssertRows(grid, "Projects Melody readme.md Music one.flac notes.txt");
        Task<bool>? found = null;
        app.Run(() => found = grid.RevealAsync([1, 2, 4]));
        app.WaitUntil(() => found!.IsCompleted);
        Assert.IsTrue(found!.Result);
        Assert.IsTrue(grid.TryGetCurrent(out var item) && item.Name == "mixer.cs");

        // A grid that is no tree says so.
        var list = GridSample.Create(GridSample.CreateItems(3));
        Assert.ThrowsExactly<InvalidOperationException>(() => list.ExpandTo(1));
        Assert.ThrowsExactly<InvalidOperationException>(() => list.RevealAsync(["melody.audio"]));
    }

    [TestMethod]
    public void EachLevel_IsSortedByItself()
    {
        var grid = Create(1, 2);
        using var app = TestApplication.Show(grid);
        app.Find(Role.ColumnHeader, "Name").Click();
        AssertRows(grid, "Music notes.txt Projects Melody mixer.cs player.cs readme.md");
        app.Find(Role.ColumnHeader, "Name").Click();
        AssertRows(grid, "Projects readme.md Melody player.cs mixer.cs notes.txt Music");
    }

    [TestMethod]
    public void FilterOfAColumn_KeepsTheParents_AndWhatWasOpenComesBack()
    {
        var grid = Create(6);
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.Columns[0].Filter = "mixer");
        AssertRows(grid, "Projects Melody mixer.cs");
        Assert.IsTrue(grid.Expanded.Contains(6));
        Assert.IsFalse(grid.Expanded.Contains(1));

        // What is in a find can be looked at, but is closed.
        app.Run(() => grid.Columns[0].Filter = "melo");
        AssertRows(grid, "Projects Melody");
        app.Run(() => grid.Focus());
        app.PressKey(Key.End);
        app.PressKey(Key.Right);
        AssertRows(grid, "Projects Melody player.cs mixer.cs");

        // Somebody closes one, and it stays closed when something else comes.
        app.PressKey(Key.Left);
        app.PressKey(Key.Left);
        app.PressKey(Key.Left);
        AssertRows(grid, "Projects");
        app.Run(() => _disk[1].Children.List!.Add(new Entry(9, "melon.flac", 1, TreeItems<Entry>.None)));
        AssertRows(grid, "Projects Music melon.flac");

        app.Run(() => grid.Columns[0].Filter = "");
        AssertRows(grid, "Projects Music one.flac melon.flac notes.txt");
    }

    [TestMethod]
    public void FilterOfTheApp_HidesALevel_OrIsASearch()
    {
        var grid = Create(1, 2, 6).Filter(static entry => entry.Name != "Melody");
        using var app = TestApplication.Show(grid);
        AssertRows(grid, "Projects readme.md Music one.flac notes.txt");
        app.Run(() =>
        {
            grid.Filter(static entry => entry.Name.EndsWith("flac", StringComparison.Ordinal));
            grid.FilterMode = TreeFilterMode.WithParents;
        });
        AssertRows(grid, "Music one.flac");
        app.Run(() => grid.Columns[1].Filter = "<5");
        AssertRows(grid, "");
    }

    [TestMethod]
    public void ColumnWithTheArrows_CanBeAnotherOne_AndTheFirstWhenItHasNoPlace()
    {
        var grid = Create();
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.TreeColumn = grid.Columns[1]);
        PressArrow(app, grid, 0, level: 0);
        AssertRows(grid, "Projects Music notes.txt");
        Assert.IsTrue(grid.Selection.Contains(1));
        var size = app.Find(Role.ColumnHeader, "Size").Bounds;
        Press(app, new PointF64(size.Left + 16, GetRow(grid, 0).Center.Y));
        AssertRows(grid, "Projects Melody readme.md Music notes.txt");

        app.Run(() => grid.Columns[1].IsVisible = false);
        PressArrow(app, grid, 0, level: 0);
        AssertRows(grid, "Projects Music notes.txt");
    }

    [TestMethod]
    public void WhatIsReadLater_Waits_AndTellsWhatIsWrong()
    {
        var coming = new TaskCompletionSource<IReadOnlyList<Entry>>();
        var times = 0;
        var roots = new BindableList<Entry>
        {
            new(1, "Slow", 0, new LazyItems<Entry>(_ => coming.Task)),
            new(2, "Broken", 0, new LazyItems<Entry>(_ => ++times == 1 ? Task.FromException<IReadOnlyList<Entry>>(new IOException("The server does not answer")) : Task.FromResult<IReadOnlyList<Entry>>([new(3, "late.txt", 1, TreeItems<Entry>.None)]))),
        };
        var grid = CreateGrid(roots);
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.Expanded.Add([1, 2]));
        app.WaitUntil(() => times == 1 && grid.ItemCount == 3);
        Assert.IsTrue((app.FindAll(Role.Row)[0].Node.States & SemanticStates.Busy) != 0);
        app.Find(Role.Button, "Try again").Click();
        app.WaitUntil(() => times == 2 && app.Exists(Role.Row, "late.txt, 1"));
        app.Run(() => coming.SetResult([new(4, "soon.txt", 2, TreeItems<Entry>.None)]));
        app.WaitUntil(() => app.Exists(Role.Row, "soon.txt, 2"));
    }

    [TestMethod]
    public void Groups_AreNotPossible()
    {
        var grid = Create().GroupBy(static entry => entry.Name[..1]);
        Assert.Contains("is a tree", Assert.ThrowsExactly<InvalidOperationException>(() => TestApplication.Show(grid).Dispose()).Message);
    }

    [TestMethod]
    public void ScreenReader_HearsTheLevel_AndOpens()
    {
        var grid = Create();
        using var app = TestApplication.Show(grid);
        var row = app.Find(Role.Row, "Projects, 0");
        Assert.AreEqual(0, row.Node.Level);
        Assert.IsTrue((row.Node.States & SemanticStates.Collapsed) != 0);
        row.Expand();
        Assert.IsTrue((app.Find(Role.Row, "Projects, 0").Node.States & SemanticStates.Expanded) != 0);
        Assert.AreEqual(1, app.Find(Role.Row, "Melody, 0").Node.Level);
        Assert.IsFalse((app.Find(Role.Row, "notes.txt, 2").Node.States & (SemanticStates.Collapsed | SemanticStates.Expanded)) != 0);
        app.Find(Role.Row, "Projects, 0").Collapse();
        AssertRows(grid, "Projects Music notes.txt");
    }

    [TestMethod]
    public void ColumnAsWideAsItsContent_HasRoomForTheLevels()
    {
        var grid = Create();
        grid.Columns[0].Width = Track.Auto;
        using var app = TestApplication.Show(grid);
        var before = app.Find(Role.ColumnHeader, "Name").Bounds.Width;
        app.Run(() => grid.ExpandTo(3));
        app.Turn();
        Assert.IsGreaterThan(before + 20, app.Find(Role.ColumnHeader, "Name").Bounds.Width);
    }

    internal DataGrid<Entry, int> Create(params int[] open)
    {
        var grid = CreateGrid(_disk);
        grid.Expanded.Add(open);
        return grid;
    }

    private static DataGrid<Entry, int> CreateGrid(BindableList<Entry> roots)
    {
        return new DataGrid<Entry, int>(roots, static entry => entry.Id, static entry => entry.Children)
        {
            Name = "Files",
            Columns =
            {
                new TextColumn<Entry>("Name", static entry => entry.Name) { Icon = static entry => entry.Children.IsNone ? Icons.File : Icons.Folder, Width = Track.Share(1), Write = (entry, name) => Rename(roots, entry, name) },
                new NumberColumn<Entry, long>("Size", static entry => entry.Size) { Width = Track.Fixed(90) },
            },
        };
    }

    private static bool Rename(BindableList<Entry> items, Entry entry, string name)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] == entry)
            {
                items[i] = entry with { Name = name };
                return true;
            }

            if (items[i].Children.List is { } children && Rename(children, entry, name))
            {
                return true;
            }
        }

        return false;
    }

    private static DataGrid<Entry, int> Get(TestNode node) => node.As<DataGrid<Entry, int>>().Visual;

    private static void AssertRows(DataGrid<Entry, int> grid, string expected)
        => Assert.AreEqual(expected, string.Join(' ', Enumerable.Range(0, grid.ItemCount).Select(i => grid.GetItem(i).Name)));

    private static RectF64 GetRow(DataGrid<Entry, int> grid, int row) => grid.FindInWindow(row)!.Value;

    private static void PressArrow(TestApplication app, DataGrid<Entry, int> grid, int row, int level) => Press(app, new PointF64(GetRow(grid, row).Left + 16 + (level * 18), GetRow(grid, row).Center.Y));

    private static void Press(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
        app.PointerUp();
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static void DoubleClick(TestApplication app, DataGrid<Entry, int> grid, int row, double x)
    {
        app.MovePointer(new PointF64(GetRow(grid, row).Left + x, GetRow(grid, row).Center.Y));
        app.PointerDown();
        app.PointerUp();
        app.PointerDown();
        app.PointerUp();
        app.Turn();
    }

    internal sealed record Entry(int Id, string Name, long Size, TreeItems<Entry> Children);
}
