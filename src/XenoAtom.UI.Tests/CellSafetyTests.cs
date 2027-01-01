// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>No change of a <see cref="CellGrid"/> loses a value that somebody has not seen go: with hidden and merged cells, two grids, other sheets, and cells that are not loaded.</summary>
[TestClass]
public sealed class CellSafetyTests
{
    [TestMethod]
    public void MovedCells_TakeHiddenOnesAlong()
    {
        var notes = new Notes(10, 3) { [0, 0] = "one", [1, 0] = "two", [2, 0] = "three" };
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            notes.Rows.Hide(1, 1);
            grid.Selection.Set(new CellRange(0, 0, 3, 1));
            Assert.IsTrue(grid.MoveTo(new CellPosition(4, 0), copies: false));
        });
        Assert.AreEqual(".\n.\n.\n.\none\ntwo\nthree", notes.Read(0, 0, 7, 1), "The distance between them stays, and nothing is left behind.");

        app.Run(() =>
        {
            notes.Rows.Hide(8, 1);
            Assert.IsTrue(grid.MoveTo(new CellPosition(7, 0), copies: true));
        });
        Assert.AreEqual("one\ntwo\nthree\none\ntwo\nthree", notes.Read(4, 0, 6, 1), "An empty hidden row takes them.");
        Assert.IsEmpty(refused);
    }

    [TestMethod]
    public void MovedCells_DoNotGoOverHiddenOnesWithSomethingInThem()
    {
        var notes = new Notes(10, 3) { [0, 0] = "one", [1, 0] = "two", [4, 0] = "hidden" };
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        foreach (var copies in (ReadOnlySpan<bool>)[false, true])
        {
            app.Run(() =>
            {
                notes.Rows.Hide(4, 1);
                grid.Selection.Set(new CellRange(0, 0, 2, 1));
                Assert.IsFalse(grid.MoveTo(new CellPosition(3, 0), copies));
            });
        }

        Assert.AreEqual("one\ntwo\n.\n.\nhidden", notes.Read(0, 0, 5, 1));
        CollectionAssert.AreEqual(new[] { "Hidden cells with something in them are in the way.", "Hidden cells with something in them are in the way." }, refused);
    }

    [TestMethod]
    public void AValue_DoesNotGoIntoTheCoveredPartOfMergedCells()
    {
        var notes = new Notes(10, 3) { [0, 0] = "one", [1, 0] = "two" };
        notes.Merges.Add(new CellRange(3, 0, 2, 1));
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(0, 0, 2, 1));
            Assert.IsFalse(grid.MoveTo(new CellPosition(3, 0), copies: false));
            grid.Selection.Set(new CellPosition(3, 0));
        });
        app.System.Clipboard.Text = "a\nb";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("one\ntwo\n.\n.\n.", notes.Read(0, 0, 5, 1));
        CollectionAssert.AreEqual(new[] { "Merged cells are in the way.", "Merged cells are in the way." }, refused);

        // What has nothing there fits, and one value goes into all of them as one cell.
        app.System.Clipboard.Text = "a\n\n\"\"";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a\n.\n.", notes.Read(3, 0, 3, 1));
        app.System.Clipboard.Text = "all";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("all", notes[3, 0]);
        Assert.HasCount(2, refused);
    }

    [TestMethod]
    public void ACut_EndsWhenAnotherGridWritesIntoItsCells()
    {
        var notes = new Notes(8, 3) { [0, 0] = "old" };
        var (grid, _) = Create(notes);
        var other = new CellGrid(notes);
        using var app = Show(new HStack(grid, other));
        app.Run(() => grid.GoTo(default));
        app.Run(() => grid.Focus());
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.IsNotNull(grid.CutMark);
        app.Run(() => notes[5, 1] = "elsewhere");
        app.Run(() => notes[0, 0] = "old");
        Assert.IsNotNull(grid.CutMark, "The cell has the same text.");

        app.Run(() => other.Focus());
        app.Type("new");
        app.PressKey(Key.Enter);
        Assert.AreEqual("new", notes[0, 0]);
        Assert.IsNull(grid.CutMark);
        app.Run(() =>
        {
            grid.Focus();
            grid.Selection.Set(new CellPosition(1, 0));
        });
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("new\nold", notes.Read(0, 0, 2, 1), "The clipboard still has what was cut.");
    }

    [TestMethod]
    public void CtrlEnter_WritesWhereTheEditHasBegun_AlsoFromAnotherSheet()
    {
        var notes = new Notes(8, 3) { [2, 0] = "keep" };
        var (grid, _) = Create(notes);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 2, 1)));
        app.Type("draft");
        app.Run(() =>
        {
            grid.Source = new Notes(8, 3);
            grid.Selection.Set(new CellPosition(2, 0));
        });
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("draft\ndraft\nkeep", notes.Read(0, 0, 3, 1));
    }

    [TestMethod]
    public void NobodyWritesIntoACellThatIsHidden()
    {
        var notes = new Notes(8, 3) { [0, 0] = "keep" };
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() => notes.Rows.Hide(0, 1));
        Assert.ThrowsExactly<TestFailedException>(() => app.Type("draft"));
        Assert.IsFalse(grid.IsEditing);
        app.System.Clipboard.Text = "a\tb";
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 1, 2)));
        app.PressKey(Key.V, KeyModifiers.Control);
        app.System.Clipboard.Text = "a";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("keep .", notes.Read(0, 0, 1, 2));
        Assert.HasCount(2, refused);

        // The rest of merged cells can be seen, so somebody can write there.
        app.Run(() =>
        {
            notes.Merges.Add(new CellRange(0, 0, 2, 1));
            grid.Selection.Set(new CellPosition(1, 0));
        });
        app.Type("draft");
        app.PressKey(Key.Enter);
        Assert.AreEqual("draft", notes[0, 0]);
    }

    [TestMethod]
    public void MergedCells_AreCopied_WhenTheirFirstRowIsHidden()
    {
        var notes = new Notes(8, 3) { [0, 0] = "merged", [0, 1] = "a", [1, 1] = "b", [2, 1] = "c" };
        notes.Merges.Add(new CellRange(0, 0, 3, 1));
        notes.Rows.Hide(0, 1);
        var (grid, _) = Create(notes);
        using var app = Start(grid, row: 1);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 3, 2)));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("merged\tb\n\tc", app.System.Clipboard.Text);
    }

    [TestMethod]
    public void EmptyCellsAtTheEnd_AreCopiedToo()
    {
        var notes = new Notes(12, 3) { [0, 0] = "one" };
        notes.Fill(5, 0, "old\nold\nold\nold");
        var (grid, _) = Create(notes);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 3, 1)));
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Run(() => grid.Selection.Set(new CellPosition(5, 0)));
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("one\n.\n.\nold", notes.Read(5, 0, 4, 1));
    }

    [TestMethod]
    public void Undo_AsksWhetherSomebodyCanWrite_ButNotForWhatTheAppHasWritten()
    {
        var notes = new Notes(8, 3) { [0, 1] = "computed" };
        var (grid, refused) = Create(notes);
        grid.History = new CellHistory();
        using var app = Start(grid);
        app.Type("draft");
        app.PressKey(Key.Enter);
        notes.LockedColumn = 0;
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("draft", notes[0, 0]);
        CollectionAssert.AreEqual(new[] { "A1 cannot be changed." }, refused);
        Assert.IsTrue(grid.History.CanUndo);
        notes.LockedColumn = null;
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("", notes[0, 0]);

        notes.LockedColumn = 1;
        app.Run(() =>
        {
            Assert.IsNull(grid.History.Write(new CellChange(notes, CellChangeKind.Edit, [new CellRange(0, 1, 1, 1)], static _ => "again")));
            Assert.IsNotNull(grid.History.Undo());
        });
        Assert.AreEqual("computed", notes[0, 1]);
    }

    [TestMethod]
    public void AFillBeyondTheLastRow_ChangesNothing()
    {
        var notes = new Notes(4, 3) { [0, 0] = "one" };
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() => Assert.IsFalse(grid.Fill(new CellRange(0, 0, 7, 1))));
        Assert.AreEqual("one\n.\n.\n.", notes.Read(0, 0, 4, 1));
        Assert.HasCount(1, refused);
        app.Run(() =>
        {
            grid.Selection.Set(new CellPosition(0, 0));
            Assert.IsTrue(grid.Fill(CellRange.Columns(0, 1)));
        });
        Assert.AreEqual("one\none\none\none", notes.Read(0, 0, 4, 1));
    }

    [TestMethod]
    public void TheFirstRowOfMergedCells_DoesNotGoBehindTheirOthers()
    {
        var notes = new Notes(8, 3) { [0, 0] = "merged" };
        notes.Merges.Add(new CellRange(0, 0, 3, 1));
        Assert.IsTrue(notes.Merges.IsTornBy(notes.Rows, 0, 1, 1));
        Assert.IsFalse(notes.Merges.IsTornBy(notes.Rows, 1, 1, 2), "The others are empty.");
        notes.Rows.Move(0, 1, 2);
        Assert.AreEqual(0, notes.Merges.Count, "The app has moved it, and the value can be seen.");
    }

    [TestMethod]
    public void KeysWork_WhenAllRowsAreHidden()
    {
        var notes = new Notes(8, 3) { [0, 0] = "keep" };
        var (grid, _) = Create(notes);
        using var app = Start(grid);
        app.Type("draft");
        app.Run(() => notes.Rows.Hide(0, 8));
        app.PressKey(Key.Enter);
        Assert.AreEqual("draft", notes[0, 0], "It was seen when it was written.");
        foreach (var modifiers in (KeyModifiers[])[KeyModifiers.None, KeyModifiers.Shift, KeyModifiers.Control, KeyModifiers.Control | KeyModifiers.Shift])
        {
            foreach (var key in (Key[])[Key.Enter, Key.Tab, Key.Up, Key.Down, Key.Left, Key.Right, Key.Home, Key.End, Key.PageUp, Key.PageDown, Key.Space, Key.A, Key.C, Key.X, Key.V, Key.D, Key.R, Key.Delete, Key.F2])
            {
                app.Run(() => grid.Focus());
                app.PressKey(key, modifiers);
            }
        }
    }

    [TestMethod]
    public void AnEditorOfTheApp_GetsTheFirstLetter()
    {
        var notes = new Notes(10, 5) { Editor = static (_, _, text) => new AreaEditor(text) };
        var (grid, _) = Create(notes);
        using var app = Start(grid);
        app.Type("draft");
        app.PressKey(Key.Enter);
        Assert.AreEqual("draft", notes[0, 0]);
    }

    [TestMethod]
    public void AnEmptySheet_IsEmptiedAtOnce_AndALargeOneGoesFromValueToValue()
    {
        var notes = new Notes(1_000_000, 1000);
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(CellRange.All);
            Assert.IsTrue(grid.Clear());
        });
        Assert.IsEmpty(notes.Changes);

        var unknown = CellSource.Create(1_000_000, 1000, static _ => throw new InvalidOperationException("Nobody reads a billion cells."), static (_, _) => null);
        var large = new CellGrid(unknown);
        large.Selection.Set(CellRange.All);
        Assert.IsFalse(large.Clear());
        Assert.IsEmpty(refused);
    }

    [TestMethod]
    public void HiddenLinesEverywhere_AreTooMuch_BeforeTheyCostMemory()
    {
        var notes = new Notes(8000, 2000) { [0, 0] = "keep" };
        for (var i = 1; i < 8000; i += 2)
        {
            notes.Rows.Hide(i, 1);
        }

        for (var i = 1; i < 2000; i += 2)
        {
            notes.Columns.Hide(i, 1);
        }

        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(CellRange.All);
            var before = GC.GetAllocatedBytesForCurrentThread();
            Assert.IsFalse(grid.Clear());
            Assert.IsLessThan(20_000_000, GC.GetAllocatedBytesForCurrentThread() - before);
        });
        CollectionAssert.AreEqual(new[] { "These are too many cells at once." }, refused);
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void APlace_IsTheCellThatIsSeenThere_WhileTheGridGlides(FlowDirection flow)
    {
        var grid = new CellGrid(new Notes(100, 50)) { ShowsRowTitles = false, ShowsColumnTitles = false, FlowDirection = flow };
        using var app = TestApplication.Show(grid, new TestOptions { HasMotion = true });
        app.FinishMotion();
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(880, 0), Motion.Quarter));
        app.Advance(TimeSpan.FromMilliseconds(50));
        var seen = grid.ScrollPart.Scroller!.GetOffsetOnWay().X;
        Assert.IsTrue(seen is > 0 and < 880, $"{seen}");
        var place = new PointF64(flow == FlowDirection.LeftToRight ? 44 : grid.Size.Width - 44, 12);
        var hit = grid.HitTest(place).Cell;
        Assert.AreEqual((int)((seen + 44) / 88), hit.Column);
        var bounds = grid.GetBounds(new CellRange(hit))!.Value;
        Assert.IsTrue(bounds.Left <= place.X && place.X <= bounds.Right);
        var origin = grid.GetPositionInWindow();
        Click(app, new PointF64(origin.X + place.X, origin.Y + place.Y));
        Assert.AreEqual(hit, grid.Selection.Active);
    }

    [TestMethod]
    public void AWholeRow_DoesNotGoToASheetWithoutRoomForIt()
    {
        var (wide, narrow) = (new Notes(5, 4) { [0, 0] = "one", [0, 3] = "four" }, new Notes(5, 2) { [1, 1] = "keep" });
        var (grid, refused) = Create(wide);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(CellRange.Rows(0, 1)));
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Run(() =>
        {
            grid.Source = narrow;
            grid.Selection.Set(new CellPosition(1, 0));
        });
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("one . . four", wide.Read(0, 0, 1, 4));
        Assert.AreEqual(". keep", narrow.Read(1, 0, 1, 2));
        Assert.HasCount(1, refused);

        // Without the last one it fits.
        wide[0, 3] = "";
        app.Run(() =>
        {
            grid.Source = wide;
            grid.Selection.Set(CellRange.Rows(0, 1));
        });
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Run(() =>
        {
            grid.Source = narrow;
            grid.Selection.Set(new CellPosition(1, 0));
        });
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(". . . .", wide.Read(0, 0, 1, 4));
        Assert.AreEqual("one .", narrow.Read(1, 0, 1, 2));
    }

    [TestMethod]
    public void ACopy_EndsACut_AlsoWithTheSameText()
    {
        var notes = new Notes(5, 3) { [0, 0] = "same", [1, 0] = "same" };
        var (grid, _) = Create(notes);
        using var app = Start(grid);
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.IsNotNull(grid.CutMark);
        app.PressKey(Key.Down);
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Turn();
        Assert.IsNull(grid.CutMark);
        app.PressKey(Key.Down);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("same\nsame\nsame", notes.Read(0, 0, 3, 1));
    }

    [TestMethod]
    [DataRow("move")]
    [DataRow("fill")]
    [DataRow("clear")]
    [DataRow("paste")]
    public void AnAction_IsNotForTheSheetThatComesBackWithTheEndOfAnEdit(string action)
    {
        var (first, other) = (new Notes(5, 3) { [2, 0] = "unrelated", [3, 0] = "also" }, new Notes(5, 3) { [2, 0] = "move" });
        var (grid, _) = Create(first);
        using var app = Start(grid);
        app.System.Clipboard.Text = "paste";
        app.Type("edit");
        grid.EditEnded += (_, _) =>
        {
            grid.Source = first;
            grid.Selection.Set(new CellPosition(2, 0));
        };
        app.Run(() =>
        {
            grid.Source = other;
            grid.Selection.Set(new CellPosition(2, 0));
            Assert.IsTrue(grid.IsEditing);
            Assert.IsFalse(action switch
            {
                "move" => grid.MoveTo(new CellPosition(3, 0), copies: false),
                "fill" => grid.Fill(new CellRange(2, 0, 2, 1)),
                "clear" => grid.Clear(),
                _ => grid.PasteAsync() is { IsCompleted: true, Result: true },
            });
        });
        Assert.AreEqual("edit\n.\nunrelated\nalso", first.Read(0, 0, 4, 1));
        Assert.AreEqual("move\n.", other.Read(2, 0, 2, 1));
    }

    [TestMethod]
    public void ABlock_IsNotPastedBesideAHiddenRange()
    {
        var notes = new Notes(5, 3) { [2, 0] = "keep", [2, 1] = "keep" };
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Add(new CellRange(1, 0, 1, 1));
            notes.Rows.Hide(1, 1);
        });
        app.System.Clipboard.Text = "x\ty";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("keep keep", notes.Read(2, 0, 1, 2));
        Assert.HasCount(1, refused);
    }

    [TestMethod]
    public void APartOfMergedCells_IsNotMoved()
    {
        var notes = new Notes(8, 3) { [0, 0] = "merged", [5, 0] = "keep" };
        notes.Merges.Add(new CellRange(0, 0, 3, 1));
        var (grid, refused) = Create(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(0, 0, 3, 2));
            grid.Selection.Remove(new CellRange(1, 1, 1, 1));
            Assert.IsFalse(grid.MoveTo(new CellPosition(3, 0), copies: false));
            Assert.IsFalse(grid.MoveTo(new CellPosition(3, 0), copies: true));
        });
        Assert.AreEqual("merged\n.\n.\n.\n.\nkeep", notes.Read(0, 0, 6, 1));
        CollectionAssert.AreEqual(new[] { "Merged cells are in the way.", "Merged cells are in the way." }, refused);
    }

    [TestMethod]
    public void ADraft_StaysOpen_WhenItsCellWasMergedWithOthers()
    {
        var notes = new Notes(4, 4) { [0, 0] = "stay" };
        var (grid, refused) = Create(notes);
        using var app = Start(grid, 0, 1);
        app.Type("draft");
        app.Run(() =>
        {
            notes.Merges.Add(new CellRange(0, 0, 1, 2));
            Assert.IsFalse(grid.EndEdit(keeps: true));
        });
        Assert.AreEqual("draft", grid.Editor?.Value);
        CollectionAssert.AreEqual(new[] { "Merged cells are in the way." }, refused);
        app.Run(() =>
        {
            notes.Merges.Remove(new CellRange(0, 0, 1, 2));
            Assert.IsTrue(grid.EndEdit(keeps: true));
        });
        Assert.AreEqual("stay draft", notes.Read(0, 0, 1, 2));
    }

    [TestMethod]
    public void Undo_WaitsUntilACellIsNoLongerCovered()
    {
        var notes = new Notes(7, 3) { [0, 1] = "value" };
        var (grid, refused) = Create(notes);
        grid.History = new CellHistory();
        using var app = Start(grid, 0, 1);
        app.PressKey(Key.Delete);
        app.Run(() => notes.Merges.Add(new CellRange(0, 0, 1, 2)));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.IsTrue(grid.History.CanUndo);
        Assert.IsFalse(grid.History.CanRedo);
        CollectionAssert.AreEqual(new[] { "Merged cells are in the way." }, refused);
        app.Run(() => notes.Merges.Remove(new CellRange(0, 0, 1, 2)));
        app.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("value", notes[0, 1]);
    }

    [TestMethod]
    public void ACopyThatFailsAfterTheGridHasGone_IsNoErrorOfTheApp()
    {
        var never = new Never();
        var (grid, _) = Create(never);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(4999, 0, 1, 1)));
        app.PressKey(Key.C, KeyModifiers.Control);
        app.Run(() => app.Window.Content = null);
        app.Run(() => never.Request.SetException(new IOException("The line is broken.")));
        app.Turn();
    }

    [TestMethod]
    public void Clearing_LooksOnlyAtTheSelectedCells()
    {
        var count = 0;
        var grid = new CellGrid(CellSource.Create(20_000, 2, _ =>
        {
            count++;
            return "";
        }, static (_, _) => null));
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(0, 0, 2, 1));
            count = 0;
            Assert.IsTrue(grid.Clear());
        });
        Assert.IsLessThan(20, count);
    }

    private static (CellGrid Grid, List<string> Refused) Create(CellSource source)
    {
        var (grid, refused) = (new CellGrid(source), new List<string>());
        grid.Refused += (_, e) =>
        {
            refused.Add(e.Message);
            e.IsHandled = true;
        };
        return (grid, refused);
    }

    /// <summary>Its last row does not come.</summary>
    private sealed class Never() : CellSource(new CellAxis(5000, 24), new CellAxis(1, 90))
    {
        public TaskCompletionSource Request { get; } = new();

        public override bool IsLoaded(CellPosition cell) => cell.Row != 4999;

        public override ValueTask LoadAsync(CellRange range, CancellationToken cancellationToken) => new(Request.Task);

        public override string GetText(CellPosition cell) => "test";

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text("test");
    }

    private sealed class AreaEditor(string text) : CellEditor(new TextArea { Text = text })
    {
        public override object? Value => ((TextArea)Visual).Text;
    }
}
