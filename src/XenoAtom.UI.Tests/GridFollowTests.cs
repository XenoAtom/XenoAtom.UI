// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>A value reaches the item that somebody means, whatever the app does with it, with its key and with the items around it.</summary>
[TestClass]
public sealed class GridFollowTests
{
    private sealed record Part(string Key, string Note = "");

    private sealed class Entry(string key, string note = "", BindableList<Entry>? children = null)
    {
        public string Key { get; set; } = key;

        public string Note { get; set; } = note;

        public string Detail { get; set; } = "";

        public BindableList<Entry>? Children => children;
    }

    [TestMethod]
    [DataRow("other", "z=first, d=old2, f=changed")]
    [DataRow("equal", "a=second, d=first, f=old3")]
    [DataRow("unrelated", "d=old2, f=old3, log=keep, z=first")]
    public void Paste_FollowsAnItemOfATree_WithAnotherKey(string kind, string expected)
    {
        var parts = new BindableList<Part>([new("b", "old1"), new("d", "old2"), new("f", "old3")]);
        var grid = new DataGrid<Part, string>(new BindableList<Part>([new("root")]), static part => part.Key, part => part.Key == "root" ? parts : null) { SelectionUnit = DataGridSelectionUnit.Cells };
        grid.Columns.Add(new TextColumn<Part>("Key", static part => part.Key)
        {
            Write = (part, key) =>
            {
                var index = parts.IndexOf(part);
                if (kind == "other")
                {
                    // Another one gets a new object at the same time.
                    parts[index] = part with { Key = key };
                    parts[2] = parts[2] with { Note = "changed" };
                    return;
                }

                parts.RemoveAt(index);
                if (kind == "unrelated")
                {
                    parts.Add(new Part("log", "keep"));
                }

                parts.Insert(parts.Count(other => string.CompareOrdinal(other.Key, key) <= 0), part with { Key = key });
            },
        });
        grid.Columns.Add(new TextColumn<Part>("Note", static part => part.Note) { Write = (part, note) => parts[parts.IndexOf(part)] = part with { Note = note } });
        grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: false));
        using var app = Show(grid);
        app.Run(() => grid.Expanded.Add("root"));

        // With "equal" the first one gets the key of the second one, which is written after it.
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("b", grid.Columns[0], kind == "equal" ? "d" : "b", grid.Columns[1]))));
        Assert.IsTrue(Paste(app, grid, kind == "equal" ? "d\tfirst\na\tsecond" : "z\tfirst"));
        Assert.AreEqual(expected, string.Join(", ", parts.Select(static part => $"{part.Key}={part.Note}")));
    }

    [TestMethod]
    public void Paste_LeavesOutWhatIsBehindAKey_WhenNobodyCanTellWhichItemHasIt()
    {
        var parts = new BindableList<Part>([new("b", "old1"), new("d", "old2")]);
        var grid = new DataGrid<Part, string>(parts, static part => part.Key)
        {
            SelectionUnit = DataGridSelectionUnit.Cells,
            Columns =
            {
                new TextColumn<Part>("Key", static part => part.Key)
                {
                    Write = (part, key) =>
                    {
                        parts.Remove(part);
                        parts.Add(new Part(key.ToUpperInvariant(), "one"));
                        parts.Add(new Part(key, "two"));
                    },
                },
                new TextColumn<Part>("Note", static part => part.Note) { Write = (part, note) => parts[parts.IndexOf(part)] = part with { Note = note } },
            },
        };
        using var app = Show(grid);
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("b", grid.Columns[0], "b", grid.Columns[1]))));
        Assert.IsFalse(Paste(app, grid, "z\tnew"));
        Assert.AreEqual("d=old2, Z=one, z=two", string.Join(", ", parts.Select(static part => $"{part.Key}={part.Note}")));
    }

    [TestMethod]
    public void Paste_FollowsAnObject_WhoseKeyChanges_InPages()
    {
        var entry = new Entry("a", "old");
        var pages = new PagedItems<Entry>((_, _) => Task.FromResult(new Page<Entry>([entry], 1)));
        var grid = CreateGrid(new DataGrid<Entry, string>(pages, static entry => entry.Key), static (entry, note) => entry.Note = note);
        using var app = Show(grid);
        app.WaitUntil(() => grid.ItemCount == 1);
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("a", grid.Columns[0], "a", grid.Columns[1]))));
        Assert.IsTrue(Paste(app, grid, "b\tnew"));
        Assert.AreEqual("b=new", $"{entry.Key}={entry.Note}");
    }

    [TestMethod]
    public void Paste_WritesIntoTheNewChildren_WhenTheirParentWasReplaced()
    {
        var old = new BindableList<Entry>([new("c", "child")]);
        var other = new BindableList<Entry>([new("c", "child")]);
        var roots = new BindableList<Entry>([new("p", "parent", old)]);
        var grid = CreateGrid(new DataGrid<Entry, string>(roots, static entry => entry.Key, static entry => entry.Children), (entry, note) =>
        {
            if (entry.Key == "p")
            {
                roots[0] = new Entry("p", note, other);
            }
            else
            {
                entry.Note = note;
            }
        });
        using var app = Show(grid);
        app.Run(() => grid.Expanded.Add("p"));
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("p", grid.Columns[1], "c", grid.Columns[1]))));
        Assert.IsTrue(Paste(app, grid, "new parent\nnew child"));
        Assert.AreEqual("new parent, new child, child", $"{roots[0].Note}, {other[0].Note}, {old[0].Note}");
    }

    [TestMethod]
    public void Paste_FollowsAnItem_ThatComesBackBehindALineOfALog()
    {
        var list = new BindableList<Entry>([new("b", "old")]);
        var grid = CreateGrid(new DataGrid<Entry, string>(list, static entry => entry.Key), (entry, note) =>
        {
            list.Remove(entry);
            list.Add(new Entry("log", "other"));
            list.Add(new Entry(entry.Key, note));
        });
        grid.Columns.Add(new TextColumn<Entry>("Detail", static entry => entry.Detail) { Write = static (entry, detail) => entry.Detail = detail });
        using var app = Show(grid);
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("b", grid.Columns[1], "b", grid.Columns[2]))));
        Assert.IsTrue(Paste(app, grid, "new\tdetail"));
        Assert.AreEqual("log other , b new detail", string.Join(", ", list.Select(static entry => $"{entry.Key} {entry.Note} {entry.Detail}")));
    }

    [TestMethod]
    public void ATree_OpensTheItem_ThatTakesOverTheKeyOfAnOpenOne()
    {
        var list = new BindableList<Entry>([new("dup", "", [new("1")]), new("x")]);
        var tree = new TreeView<Entry, string>(list, static entry => entry.Key, static entry => entry.Children);
        using var app = Show(tree);
        app.Run(() => tree.Expanded.Add("dup"));

        // For a moment there are two, as when an app brings a folder to another place.
        app.Run(() => list.Add(new Entry("dup", "", [new("2")])));
        app.Turn();
        app.Run(() => list.RemoveAt(0));
        app.Turn();
        Assert.IsTrue(tree.Expanded.Contains("dup"));
        Assert.AreEqual("x, dup, 2", string.Join(", ", Enumerable.Range(0, tree.ItemCount).Select(tree.GetKey)));
    }

    [TestMethod]
    public void TheFilterOfAMixedColumn_FollowsTheFormatOfItsColumns()
    {
        var price = new NumberColumn<double, double>("Price", static number => number) { Format = "0.0" };
        var mixed = new MixedColumn<double>("Value", _ => price);
        var grid = new DataGrid<double, double>(new BindableList<double>([2.5, 4.0]), static number => number) { Columns = { mixed } };
        using var app = Show(grid);
        app.Run(() => mixed.Filter = "2.50");
        Assert.AreEqual(0, grid.ItemCount);
        app.Run(() => price.Format = "0.00");
        Assert.AreEqual(1, grid.ItemCount);
    }

    [TestMethod]
    public void AnOpenEditor_ShowsTheUnitThatTheColumnHasNow()
    {
        var price = new NumberColumn<int, int>("Price", static number => number) { Unit = "kg", Write = static (_, _) => { } };
        var grid = new DataGrid<int, int>(new BindableList<int>([2, 4]), static number => number) { Columns = { price } };
        using var app = Show(grid);
        app.Run(() => grid.GoTo(0));
        app.Run(() => Assert.IsTrue(grid.BeginEdit()));
        app.Run(() => price.Unit = "g");
        Assert.AreEqual("g", app.FindAll<NumberBox<int>>().Single().Visual.Unit);
    }

    [TestMethod]
    public void AGridThatIsNotShown_IsNotArranging()
    {
        var price = new NumberColumn<int, int>("Price", static number => number);
        var grid = new DataGrid<int, int>(new BindableList<int>(Enumerable.Range(0, 20_000)), static number => number) { Columns = { price } };
        using var app = Show(grid);
        app.Run(() =>
        {
            grid.Sorts.Add(new DataGridSort(price, IsDescending: true));
            grid.GoTo(0);
            Assert.IsTrue(grid.IsArranging);
            app.Window.Content = null;
        });
        app.Turn();
        Assert.IsFalse(grid.IsArranging);

        // It begins anew when somebody sees it again.
        app.Run(() => app.Window.Content = grid);
        app.WaitUntil(() => !grid.IsArranging);
        Assert.AreEqual(19_999, grid.GetItem(0));
    }

    [TestMethod]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(InvalidOperationException))]
    public void Copy_SaysThatTheServerFails_WhateverItThrows(Type type)
    {
        var isBroken = false;
        var pages = CreatePages(() => isBroken ? throw (Exception)Activator.CreateInstance(type, "The server has gone.")! : 5000);
        var grid = new DataGrid<int, int>(pages, static number => number) { SelectionUnit = DataGridSelectionUnit.Cells, Columns = { new NumberColumn<int, int>("N", static number => number) } };
        using var app = Show(grid);
        app.WaitUntil(() => grid.ItemCount == 5000);
        grid.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Turn();
        isBroken = true;
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Turn();
        Assert.IsTrue(HasHint(app));
    }

    [TestMethod]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(InvalidOperationException))]
    public void Copy_OfACellGrid_SaysThatItsSourceFails_WhateverItThrows(Type type)
    {
        var grid = new CellGrid(new BrokenSource(() => (Exception)Activator.CreateInstance(type, "The server has gone.")!));
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 50, 1)));
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Turn();
        Assert.IsTrue(HasHint(app));
    }

    [TestMethod]
    public void Copy_TakesNothing_WhenTheServerHasFewerItemsNow()
    {
        var total = 5000;
        var pages = CreatePages(() => total);
        var grid = new DataGrid<int, int>(pages, static number => number) { SelectionUnit = DataGridSelectionUnit.Cells, Columns = { new NumberColumn<int, int>("N", static number => number) } };
        using var app = Show(grid);
        app.WaitUntil(() => grid.ItemCount == 5000);
        grid.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Turn();
        app.System.Clipboard.Text = "before";
        total = 300;
        Assert.IsFalse(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("before", app.System.Clipboard.Text);
    }

    [TestMethod]
    [DataRow("a,", "a\n\n")]
    [DataRow("a,b", "a\nb")]
    [DataRow(",a", "\na")]
    public void Copy_KeepsARowWithoutText(string items, string expected)
    {
        var all = items.Split(',');
        var grid = new DataGrid<string, string>(new BindableList<string>(all), static text => text) { SelectionUnit = DataGridSelectionUnit.Cells, Columns = { new TextColumn<string>("Label", static text => text) } };
        using var app = Show(grid);
        app.Run(() => Assert.IsTrue(grid.SelectCells(new(all[0], grid.Columns[0], all[1], grid.Columns[0]))));
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        Assert.AreEqual(expected, app.System.Clipboard.Text?.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.HasCount(2, TabText.Parse(app.System.Clipboard.Text!));
    }

    private sealed class BrokenSource(Func<Exception> create) : CellSource(new CellAxis(100, 24), new CellAxis(3, 90))
    {
        public override bool IsLoaded(CellPosition cell) => cell.Row < 40;

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken) => ValueTask.FromException(create());

        public override string GetText(CellPosition cell) => "text";

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text("text");
    }

    private static PagedItems<int> CreatePages(Func<int> getTotal) => new((request, _) =>
    {
        try
        {
            var total = getTotal();
            return Task.FromResult(new Page<int>([.. Enumerable.Range(request.Start, Math.Clamp(total - request.Start, 0, request.Count))], total));
        }
        catch (Exception exception)
        {
            return Task.FromException<Page<int>>(exception);
        }
    });

    private static DataGrid<Entry, string> CreateGrid(DataGrid<Entry, string> grid, Action<Entry, string> write)
    {
        grid.SelectionUnit = DataGridSelectionUnit.Cells;
        grid.Columns.Add(new TextColumn<Entry>("Key", static entry => entry.Key) { Write = static (entry, key) => entry.Key = key });
        grid.Columns.Add(new TextColumn<Entry>("Note", static entry => entry.Note) { Write = write });
        return grid;
    }

    private static bool HasHint(TestApplication app) => app.FindAll<TextBlock>().Any(static found => found.Visual.Text == UIStrings.English.CellsNotLoaded);

    private static bool Paste<T>(TestApplication app, DataGrid<T, string> grid, string text)
    {
        app.System.Clipboard.Text = text;
        return Wait(app, grid.PasteAsync());
    }

    private static bool Wait(TestApplication app, Task<bool> task)
    {
        app.WaitUntil(() => task.IsCompleted);
        return task.Result;
    }
}
