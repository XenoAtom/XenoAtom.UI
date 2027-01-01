// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>Merged cells whose first one is hidden show their content in the next one. All that somebody does there is done to this content.</summary>
[TestClass]
public sealed class CellHiddenMergeTests
{
    [TestMethod]
    public void Delete_EmptiesThem()
    {
        var (notes, grid) = Create();
        using var app = Start(grid, 1);
        app.PressKey(Key.Delete);
        Assert.AreEqual(".\n.\nkeep", notes.Read(0, 0, 3, 1));

        // Also when something else is selected with them, and nothing else is there.
        notes[0, 0] = "seed";
        notes[2, 0] = "";
        app.Run(() => grid.Selection.Set(new CellRange(1, 0, 4, 2)));
        app.PressKey(Key.Delete);
        Assert.AreEqual("", notes[0, 0]);
    }

    [TestMethod]
    public void APaste_GoesIntoThem()
    {
        var (notes, grid) = Create();
        grid.History = new CellHistory();
        using var app = Start(grid, 1);
        app.System.Clipboard.Text = "new";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("new\n.\nkeep", notes.Read(0, 0, 3, 1));

        app.System.Clipboard.Text = "one\ntwo";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("one\n.\ntwo", notes.Read(0, 0, 3, 1), "For who looks at it, they are two cells below each other.");

        app.Run(() =>
        {
            Assert.IsNotNull(grid.History.Undo());
            Assert.IsNotNull(grid.History.Undo());
        });
        Assert.AreEqual("seed\n.\nkeep", notes.Read(0, 0, 3, 1));
    }

    [TestMethod]
    public void CtrlEnter_WritesIntoThem()
    {
        var (notes, grid) = Create();
        using var app = Start(grid, 2);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 3, 1), new CellPosition(2, 0)));
        app.Type("new");
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("new\n.\nnew", notes.Read(0, 0, 3, 1));
    }

    [TestMethod]
    public void Filling_GoesOnWithTheirContent()
    {
        var (notes, grid) = Create();
        using var app = Start(grid, 1);
        app.Run(() => Assert.IsTrue(grid.Fill(new CellRange(0, 0, 4, 1))));
        Assert.AreEqual("seed\n.\nseed\nseed", notes.Read(0, 0, 4, 1));
        Assert.AreEqual(new CellPosition(0, 0), notes.Changes[^1].GetOrigin(new CellPosition(2, 0)), "A document takes the look from there.");
    }

    [TestMethod]
    public void Filling_GoesIntoThem()
    {
        var (notes, grid) = Create();
        notes.Merges.Add(new CellRange(4, 0, 3, 1));
        notes.Rows.Hide(4, 1);
        notes.Rows.Hide(6, 1);
        using var app = Start(grid, 3);
        notes[3, 0] = "3";
        app.Run(() => Assert.IsTrue(grid.Fill(new CellRange(3, 0, 4, 1))));
        Assert.AreEqual("3\n3\n.\n.", notes.Read(3, 0, 4, 1));
        Assert.AreEqual("3", notes.Changes[^1].GetText(notes.Changes[^1].Cells.Single()));
    }

    [TestMethod]
    public void Tab_GoesToThem()
    {
        var notes = new Notes(6, 3);
        notes.Merges.Add(new CellRange(0, 0, 2, 1));
        notes.Rows.Hide(0, 1);
        var grid = new CellGrid(notes);
        using var app = Start(grid, 1, 1);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 3, 2), new CellPosition(1, 1)));
        string[] expected = ["2, 0", "2, 1", "0, 0", "1, 1", "2, 0"];
        foreach (var cell in expected)
        {
            app.PressKey(Key.Tab);
            Assert.AreEqual(cell, $"{grid.Selection.Active!.Value.Row}, {grid.Selection.Active.Value.Column}");
        }

        foreach (var cell in expected.Reverse().Skip(1))
        {
            app.PressKey(Key.Tab, KeyModifiers.Shift);
            Assert.AreEqual(cell, $"{grid.Selection.Active!.Value.Row}, {grid.Selection.Active.Value.Column}");
        }
    }

    [TestMethod]
    public void ACopy_WaitsForTheirContent()
    {
        var late = new LateFirst();
        late.Merges.Add(new CellRange(0, 0, 2, 1));
        late.Rows.Hide(0, 1);
        var grid = new CellGrid(late);
        using var app = Start(grid, 1);
        Task<bool>? copy = null;
        app.Run(() => copy = grid.CopyAsync());
        app.WaitUntil(() => copy!.IsCompleted);
        Assert.IsTrue(copy!.Result);
        Assert.AreEqual("first", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void AFill_WaitsForTheirContent()
    {
        var late = new LateFirst { Gets = false };
        late.Merges.Add(new CellRange(0, 0, 2, 1));
        late.Rows.Hide(0, 1);
        var grid = new CellGrid(late);
        string? refused = null;
        grid.OnRefused(e => (refused, e.IsHandled) = (e.Message, true));
        using var app = Start(grid, 1);
        app.Run(() => Assert.IsFalse(grid.Fill(new CellRange(0, 0, 3, 1))));
        Assert.AreEqual(UIStrings.English.CellsAreLoading, refused);
    }

    private static (Notes Notes, CellGrid Grid) Create()
    {
        var notes = new Notes(8, 3) { [0, 0] = "seed", [2, 0] = "keep" };
        notes.Merges.Add(new CellRange(0, 0, 2, 1));
        notes.Rows.Hide(0, 1);
        return (notes, new CellGrid(notes));
    }

    /// <summary>Its first cell comes late.</summary>
    private sealed class LateFirst : CellSource
    {
        private readonly CellMerges _merges;
        private bool _isHere;

        public LateFirst() : base(new CellAxis(3, 24), new CellAxis(3, 100)) => _merges = new CellMerges(Rows, Columns);

        public bool Gets { get; init; } = true;

        public override CellMerges Merges => _merges;

        public override bool IsLoaded(CellPosition cell) => _isHere || cell != default;

        public override bool CanWrite(CellPosition cell) => true;

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken)
        {
            _isHere = Gets;
            return default;
        }

        public override string GetText(CellPosition cell) => cell == default ? "first" : "";

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));
    }
}
