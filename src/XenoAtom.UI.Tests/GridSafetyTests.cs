// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a paste, a copy and an edit do when the app, a server or another program does something at the same time.</summary>
[TestClass]
public sealed class GridSafetyTests
{
    private sealed record Part(string Name, double Amount, string Note = "", BindableList<Part>? Parts = null);

    [TestMethod]
    [DataRow("sorted")]
    [DataRow("filtered")]
    [DataRow("plain")]
    public void Paste_OfSeveralColumns_ReachesItemsOfATree_ThatMoveOrGo(string kind)
    {
        var parts = new BindableList<Part>([new("b", 1), new("d", 2), new("f", 3)]);
        var items = new BindableList<Part>([new("all", 0, "", parts)]);
        var grid = CreateGrid(items, static part => part.Parts, (old, part) => Set(parts, old, part));
        if (kind == "sorted")
        {
            grid.Sorts.Add(new DataGridSort(grid.Columns[0], IsDescending: false));
        }

        using var app = Show(grid);
        app.Run(() => grid.Expanded.Add("all"));
        app.Run(() => grid.Selection.Set("b"));
        if (kind == "filtered")
        {
            app.Run(() => grid.Filter(static part => part.Name != "z"));
        }

        // The name is the key. With it the first item goes to the end, or is not shown any more.
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("b", grid.Columns[0], "d", grid.Columns[2]))));
        app.System.Clipboard.Text = "z\t10\tfirst\na\t20\tsecond";
        Assert.IsTrue(Wait(app, grid.PasteAsync()));
        app.Turn();
        Assert.AreEqual("z 10 first, a 20 second, f 3 ", Write(parts));
    }

    [TestMethod]
    public void Paste_FollowsAnItem_ThatTheAppTakesOutAndPutsInAgain()
    {
        var items = new BindableList<Part>([new("b", 1), new("d", 2), new("f", 3)]);
        var grid = CreateGrid(items, null, (old, part) =>
        {
            // This list is always in its order.
            items.Remove(old);
            var place = 0;
            while (place < items.Count && string.CompareOrdinal(items[place].Name, part.Name) < 0)
            {
                place++;
            }

            items.Insert(place, part);
        });
        using var app = Show(grid);
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("b", grid.Columns[0], "d", grid.Columns[2]))));
        app.System.Clipboard.Text = "z\t10\tfirst\na\t20\tsecond";
        Assert.IsTrue(Wait(app, grid.PasteAsync()));
        Assert.AreEqual("a 20 second, f 3 , z 10 first", Write(items));
    }

    [TestMethod]
    public void Paste_KeepsTheItem_WhenOthersChangeWithIt()
    {
        // The app writes into the first item whenever another one has changed, as a total does.
        BindableList<Part> items = null!;
        items = [new("total", 0), new("b", 1), new("d", 2)];
        var grid = CreateGrid(items, null, (old, part) =>
        {
            Set(items, old, part);
            items[0] = items[0] with { Amount = items.Skip(1).Sum(static item => item.Amount) };
        });
        using var app = Show(grid);
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("b", grid.Columns[1], "d", grid.Columns[2]))));
        app.System.Clipboard.Text = "10\tx\n20\ty";
        Assert.IsTrue(Wait(app, grid.PasteAsync()));
        Assert.AreEqual("total 30 , b 10 x, d 20 y", Write(items));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnAppThatThrows_LeavesTotalsAndRowsRight(bool isEdit)
    {
        var items = new BindableList<Count>([new("a", 1), new("b", 2), new("c", 3)]);
        var hasFault = false;
        var grid = new DataGrid<Count, string>(items, static count => count.Name)
        {
            SelectionUnit = DataGridSelectionUnit.Cells,
            ShowsFooter = true,
            Columns =
            {
                new TextColumn<Count>("Name", static count => count.Name),
                new NumberColumn<Count, int>("Number", static count => count.Number)
                {
                    Summary = NumberSummary.Sum,
                    Write = (count, number) =>
                    {
                        count.Number = number;
                        hasFault = number == 20;
                        if (hasFault)
                        {
                            throw new NotSupportedException("The disk is full.");
                        }
                    },
                },
            },
        };
        using var app = Show(grid);
        Assert.Contains("6", GetFooter(grid));
        app.Run(() => Assert.IsTrue(grid.SelectCells(new("a", grid.Columns[1], "b", grid.Columns[1]))));
        if (isEdit)
        {
            app.Run(() => Assert.IsTrue(grid.BeginEdit()));
            app.Find(Role.NumberBox).Fill("20");
            Assert.ThrowsExactly<NotSupportedException>(() => app.Run(() => grid.EndEdit(keeps: true)));
            app.Turn();
            Assert.Contains("24", GetFooter(grid));
            return;
        }

        app.System.Clipboard.Text = "10\n20";
        var paste = grid.PasteAsync();
        app.WaitUntil(() => paste.IsCompleted);
        Assert.IsInstanceOfType<NotSupportedException>(paste.Exception?.InnerException);
        app.Turn();
        Assert.Contains("33", GetFooter(grid));
    }

    [TestMethod]
    public void Headers_AreNoCells()
    {
        var items = new BindableList<Part>([new("a", 1, "x"), new("b", 2, "x"), new("c", 3, "y")]);
        var grid = CreateGrid(items, null, (old, part) => Set(items, old, part));
        grid.GroupBy(static part => part.Note);
        grid.ClosedGroups = new ItemSelection<string>();
        using var app = Show(grid);
        app.Run(() => grid.GoTo(0));
        grid.Focus();
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.AreEqual("a", grid.SelectedCells?.StartKey, "The header is the first row of the range, and the first item is the first one that counts.");
        Assert.AreEqual("b", grid.SelectedCells?.EndKey);
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("a\nb", app.System.Clipboard.Text);

        // Only the header of a closed group.
        app.Run(() => grid.ClosedGroups!.Add("x"));
        app.Turn();
        app.Run(() => grid.GoTo(0));
        Assert.IsNull(grid.SelectedCells);
        app.System.Clipboard.Text = "Nobody";
        Assert.IsFalse(Wait(app, grid.PasteAsync()));
        Assert.IsFalse(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("a 1 x, b 2 x, c 3 y", Write(items));
    }

    [TestMethod]
    public void TheRowOfAFolderThatCannotBeRead_IsNotCopied()
    {
        var broken = new LazyItems<Part>(static _ => Task.FromException<IReadOnlyList<Part>>(new IOException("No such disk.")));
        var items = new BindableList<Part>([new("a", 1), new("b", 2)]);
        var grid = new DataGrid<Part, string>(items, static part => part.Name, part => part.Name == "a" ? broken : TreeItems<Part>.None)
        {
            SelectionUnit = DataGridSelectionUnit.Cells,
            Columns = { new TextColumn<Part>("Name", static part => part.Name) },
        };
        using var app = Show(grid);
        app.Run(() => grid.Expanded.Add("a"));
        app.Turn();
        Assert.AreEqual(3, grid.RowCount);
        app.Run(() => grid.GoTo(1));
        app.System.Clipboard.Text = "before";
        Assert.IsFalse(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("before", app.System.Clipboard.Text);
        grid.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        Assert.IsTrue(Wait(app, grid.CopyAsync()));
        Assert.AreEqual("a\nb", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void Copy_FailsWithWhatTheServerSays_AndEndsWithItsToken()
    {
        var isBroken = false;
        var held = new List<TaskCompletionSource<Page<Part>>>();
        var isHeld = false;
        var items = new PagedItems<Part>((request, _) =>
        {
            if (isHeld)
            {
                held.Add(new TaskCompletionSource<Page<Part>>());
                return held[^1].Task;
            }

            return isBroken
                ? Task.FromException<Page<Part>>(new IOException("The server has gone."))
                : Task.FromResult(new Page<Part>([.. Enumerable.Range(request.Start, Math.Min(request.Count, 5000 - request.Start)).Select(static i => new Part($"p{i}", i))], 5000));
        });
        var grid = new DataGrid<Part, string>(items, static part => part.Name) { SelectionUnit = DataGridSelectionUnit.Cells, Columns = { new TextColumn<Part>("Name", static part => part.Name) } };
        using var app = Show(grid);
        app.WaitUntil(() => grid.RowCount == 5000);
        grid.Focus();
        app.PressKey(Key.A, KeyModifiers.Control);
        app.Turn();
        isBroken = true;
        var copy = grid.CopyAsync();
        app.WaitUntil(() => copy.IsCompleted);
        Assert.IsInstanceOfType<IOException>(copy.Exception?.InnerException);

        // With the keys it says so beside the cell.
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Turn();
        var message = UIStrings.English.CellsNotLoaded;
        Assert.IsTrue(app.FindAll<TextBlock>().Any(found => found.Visual.Text == message));

        // Three others hold all places, and the copy waits for one.
        isHeld = true;
        using var end = new CancellationTokenSource();
        app.Run(() =>
        {
            for (var i = 0; i < 3; i++)
            {
                _ = items.LoadRangeAsync(i * 10, 10, CancellationToken.None);
            }

            copy = grid.CopyAsync(end.Token);
        });
        app.Turn();
        Assert.IsFalse(copy.IsCompleted);
        Assert.HasCount(3, held);
        app.Run(end.Cancel);
        app.WaitUntil(() => copy.IsCompleted);
        Assert.IsTrue(copy.IsCanceled);
    }

    private sealed class Count(string name, int number)
    {
        public string Name => name;

        public int Number { get; set; } = number;
    }

    private static string GetFooter<TKey>(DataGrid<Count, TKey> grid)
        where TKey : notnull
    {
        var semantics = new Semantics();
        grid.FooterPart!.Describe(ref semantics);
        return semantics.Name!;
    }

    private static void Set(BindableList<Part> items, Part old, Part part) => items[items.IndexOf(old)] = part;

    private static string Write(BindableList<Part> items) => string.Join(", ", items.Select(static part => string.Create(CultureInfo.InvariantCulture, $"{part.Name} {part.Amount} {part.Note}")));

    private static DataGrid<Part, string> CreateGrid(BindableList<Part> items, Func<Part, BindableList<Part>?>? getParts, Action<Part, Part> set)
    {
        var grid = getParts is null ? new DataGrid<Part, string>(items, static part => part.Name) : new DataGrid<Part, string>(items, static part => part.Name, part => getParts(part));
        grid.SelectionUnit = DataGridSelectionUnit.Cells;
        grid.Columns.Add(new TextColumn<Part>("Name", static part => part.Name) { Write = (part, name) => set(part, part with { Name = name }) });
        grid.Columns.Add(new NumberColumn<Part, double>("Amount", static part => part.Amount) { Write = (part, amount) => set(part, part with { Amount = amount }) });
        grid.Columns.Add(new TextColumn<Part>("Note", static part => part.Note) { Write = (part, note) => set(part, part with { Note = note }) });
        return grid;
    }

    private static TestApplication Show(Visual grid)
        => new(
            () => new Window("Test") { Width = 520, Height = 300, Content = grid },
            new TestOptions { KeyboardStyle = KeyboardStyle.Windows, Culture = CultureInfo.InvariantCulture });

    private static bool Wait(TestApplication app, Task<bool> task)
    {
        app.WaitUntil(() => task.IsCompleted);
        return task.Result;
    }
}
