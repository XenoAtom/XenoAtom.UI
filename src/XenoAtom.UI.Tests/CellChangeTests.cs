// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>What changes many cells of a <see cref="CellGrid"/> at once: the clipboard, the handle that fills, moving, and the history that takes it back.</summary>
[TestClass]
public sealed class CellChangeTests
{
    private static (Notes Notes, CellGrid Grid) Create(string block, int rows = 30, int columns = 8)
    {
        var notes = new Notes(rows, columns);
        notes.Fill(0, 0, block);
        return (notes, new CellGrid(notes) { History = new CellHistory() });
    }

    private static void Set(TestApplication app, CellGrid grid, int row, int column, int rows, int columns)
        => app.Run(() => grid.Selection.Set(new CellRange(row, column, rows, columns)));

    private static void Undo(TestApplication app) => app.PressKey(Key.Z, KeyModifiers.Control);

    /// <summary>Carries something with the button held.</summary>
    private static void Drag(TestApplication app, PointF64 from, PointF64 to, KeyModifiers modifiers = KeyModifiers.None)
    {
        app.MovePointer(from);
        app.PointerDown();
        app.MovePointer(new PointF64((from.X + to.X) / 2, (from.Y + to.Y) / 2));
        app.HoldKeys(modifiers);
        app.MovePointer(to);
        app.PointerUp();
        app.HoldKeys(KeyModifiers.None);
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static PointF64 GetHandle(CellGrid grid)
    {
        var bounds = grid.GetBounds(grid.Selection.Last)!.Value;
        return new PointF64(bounds.Right, bounds.Bottom);
    }

    // ---- The clipboard

    [TestMethod]
    public void ABlock_IsPastedFromTheFirstCellOn()
    {
        var (notes, grid) = Create("x");
        using var app = Start(grid, row: 2, column: 1);
        app.System.Clipboard.Text = "a\tb\r\nc\td\r\n";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a b\nc d", notes.Read(2, 1, 2, 2));
        Assert.AreEqual(1, notes.Changes.Count);
        Assert.AreEqual(CellChangeKind.Paste, notes.Changes[0].Kind);
        CollectionAssert.AreEqual(new[] { new CellRange(2, 1, 2, 2) }, grid.Selection.Ranges.ToArray());
        Undo(app);
        Assert.AreEqual(". .\n. .", notes.Read(2, 1, 2, 2));
        app.PressKey(Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual("a b\nc d", notes.Read(2, 1, 2, 2));
    }

    [TestMethod]
    public void OneValue_GoesIntoAllSelectedCells_AndABlockIsRepeatedWhenItFits()
    {
        var (notes, grid) = Create("x");
        using var app = Start(grid);
        app.System.Clipboard.Text = "v";
        Set(app, grid, 1, 1, 2, 3);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("v v v\nv v v", notes.Read(1, 1, 2, 3));
        app.System.Clipboard.Text = "1\t2";
        Set(app, grid, 5, 0, 2, 4);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("1 2 1 2\n1 2 1 2", notes.Read(5, 0, 2, 4));
        Set(app, grid, 8, 0, 2, 3);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("1 2 .\n. . .", notes.Read(8, 0, 2, 3), "It does not fit, so it is there once.");
    }

    [TestMethod]
    public void AChange_SaysFromWhichCellEachValueComes()
    {
        var (notes, grid) = Create("1 a\n2 b");
        using var app = Start(grid);
        app.Run(() => notes.Rows.Hide(3, 1));
        Set(app, grid, 0, 0, 2, 2);
        app.Run(() => grid.Fill(new CellRange(0, 0, 6, 2)));
        Assert.AreEqual("0,0 0,1 1,0 1,1 0,0 0,1", GetOrigins(notes.Changes[^1]), "Row 3 is hidden.");

        Set(app, grid, 4, 2, 2, 1);
        notes[4, 2] = "x";
        app.Run(() => grid.Fill(new CellRange(1, 2, 5, 1)));
        Assert.AreEqual("4,2 5,2", GetOrigins(notes.Changes[^1]), "Backwards, the cell beside them repeats the last one.");

        app.System.Clipboard.Text = "a\tb";
        Set(app, grid, 8, 0, 2, 4);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("0,0 0,1 0,0 0,1 0,0 0,1 0,0 0,1", GetOrigins(notes.Changes[^1]), "The place in the clipboard.");

        Set(app, grid, 8, 1, 1, 2);
        app.Run(() => grid.MoveTo(new CellPosition(12, 5), copies: true));
        Assert.AreEqual("8,1 8,2", GetOrigins(notes.Changes[^1]));

        app.Run(() => grid.Selection.Set(new CellRange(14, 1, 2, 1), new CellPosition(15, 1)));
        app.Type("z");
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("15,1 15,1", GetOrigins(notes.Changes[^1]), "Somebody writes in one, for all.");
        app.PressKey(Key.Delete);
        Assert.IsNull(notes.Changes[^1].GetOrigin(new CellPosition(14, 1)), "An empty cell comes from none.");

        static string GetOrigins(CellChange change)
            => string.Join(' ', change.Cells.Select(cell => change.GetOrigin(cell) is var (row, column) ? $"{row},{column}" : "-"));
    }

    [TestMethod]
    public void HiddenRows_GetNothing()
    {
        var (notes, grid) = Create("x");
        using var app = Start(grid, row: 2);
        app.Run(() => notes.Rows.Hide(3, 2));
        app.System.Clipboard.Text = "a\nb\nc";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a\n.\n.\nb\nc", notes.Read(2, 0, 5, 1));
        Set(app, grid, 2, 0, 5, 1);
        app.PressKey(Key.Delete);
        notes[3, 0] = "hidden";
        app.Type("z");
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("z\nhidden\n.\nz\nz", notes.Read(2, 0, 5, 1));
    }

    [TestMethod]
    public void WhatHasNoRoom_OrIsRefused_ChangesNothing()
    {
        var (notes, grid) = Create("x", rows: 5, columns: 3);
        notes.Merges.Add(new CellRange(2, 1, 2, 2));
        using var app = Start(grid, row: 4);
        var refused = new List<string>();
        grid.Refused += (_, e) =>
        {
            refused.Add(e.Message);
            e.IsHandled = true;
        };
        app.System.Clipboard.Text = "a\nb";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("There is no room for 2 rows and 1 column here.", refused[^1]);
        Set(app, grid, 0, 0, 1, 1);
        app.System.Clipboard.Text = "a\nwrong\nc";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("This is wrong.", refused[^1]);
        Set(app, grid, 1, 0, 1, 1);
        app.System.Clipboard.Text = "a\tb\nc\td";
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("Merged cells are in the way.", refused[^1]);
        Assert.AreEqual("x . .\n. . .\n. . .\n. . .\n. . .", notes.Read(0, 0, 5, 3));
        Assert.IsFalse(grid.History!.CanUndo);
        Assert.AreEqual(3, refused.Count);
    }

    [TestMethod]
    public void WhatWasCut_MovesWithTheNextPaste()
    {
        var (notes, grid) = Create("a b\nc d");
        using var app = Start(grid);
        Set(app, grid, 0, 0, 2, 2);
        app.PressKey(Key.X, KeyModifiers.Control);
        Assert.AreEqual("a b\nc d", notes.Read(0, 0, 2, 2), "Nothing has changed yet.");
        Assert.AreEqual(new CellRange(0, 0, 2, 2), grid.CutMark!.Range);

        // It can go over a part of itself.
        Set(app, grid, 1, 1, 1, 1);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual(". . .\n. a b\n. c d", notes.Read(0, 0, 3, 3));
        Assert.IsNull(grid.CutMark);
        Assert.AreEqual((CellChangeKind.Move, new CellRange(0, 0, 2, 2), false), (notes.Changes[^1].Kind, notes.Changes[^1].Origin!.Value, notes.Changes[^1].KeepsOrigin));
        Undo(app);
        Assert.AreEqual("a b .\nc d .\n. . .", notes.Read(0, 0, 3, 3));

        // The second paste is a copy of what the clipboard has.
        Set(app, grid, 5, 0, 1, 1);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a b\nc d", notes.Read(5, 0, 2, 2));
        Assert.AreEqual("a b\nc d", notes.Read(0, 0, 2, 2));
    }

    [TestMethod]
    public void EscapeAndEachChange_EndACut()
    {
        var (notes, grid) = Create("a b\nc d");
        using var app = Start(grid);
        app.PressKey(Key.X, KeyModifiers.Control);
        app.PressKey(Key.Escape);
        Assert.IsNull(grid.CutMark);
        app.PressKey(Key.X, KeyModifiers.Control);
        app.PressKey(Key.Right);
        app.Type("new");
        app.PressKey(Key.Enter);
        Assert.IsNull(grid.CutMark);

        // Another program has copied something.
        Set(app, grid, 0, 0, 1, 1);
        app.PressKey(Key.X, KeyModifiers.Control);
        app.System.Clipboard.Text = "other";
        Set(app, grid, 4, 4, 1, 1);
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("other", notes[4, 4]);
        Assert.AreEqual("a", notes[0, 0]);
    }

    [TestMethod]
    public void WhatWasCut_GoesToAnotherSheet_AndBack()
    {
        var (notes, grid) = Create("a b");
        var other = new Notes(10, 4);
        using var app = Start(grid);
        Set(app, grid, 0, 0, 1, 2);
        app.PressKey(Key.X, KeyModifiers.Control);
        app.Run(() =>
        {
            grid.Source = other;
            grid.Selection.Set(new CellRange(3, 1, 1, 1));
        });
        app.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("a b", other.Read(3, 1, 1, 2));
        Assert.AreEqual(". .", notes.Read(0, 0, 1, 2));
        Undo(app);
        Assert.AreEqual(". .", other.Read(3, 1, 1, 2));
        Assert.AreEqual("a b", notes.Read(0, 0, 1, 2));
    }

    private sealed class Rich(int rows, int columns) : CellSource(new CellAxis(rows, 24), new CellAxis(columns, 88))
    {
        public string? Read { get; private set; }

        public override IReadOnlyList<string> PasteFormats => ["text/html", "application/x-none"];

        public override bool CanWrite(CellPosition cell) => true;

        public override void Show(CellPosition cell, in CellWriter writer)
        {
        }

        public override string GetText(CellPosition cell) => "";

        public override string? Write(CellChange change)
        {
            Read = $"{change.Clipboard!.Text} {string.Join(",", change.Clipboard.Formats.Keys)} {Encoding.UTF8.GetString(change.Clipboard.Formats["text/html"].Span)}";
            return null;
        }
    }

    [TestMethod]
    public void ASource_ReadsOtherFormatsOfTheClipboard()
    {
        var rich = new Rich(5, 5);
        var grid = new CellGrid(rich);
        using var app = Start(grid);
        var data = ClipboardData.Create("1", new Dictionary<string, ReadOnlyMemory<byte>> { ["text/html"] = "<b>1</b>"u8.ToArray() });
        app.Run(() => _ = app.Window.Application!.Clipboard!.SetAsync(data));
        app.PressKey(Key.V, KeyModifiers.Control);
        app.WaitUntil(() => rich.Read is not null);
        Assert.AreEqual("1 text/html <b>1</b>", rich.Read);
    }

    // ---- The handle

    [TestMethod]
    public void TheHandle_CountsOn_OrRepeats()
    {
        var (notes, grid) = Create("1 7 a 0.5\n2 7 b 0.75");
        using var app = Start(grid);
        Set(app, grid, 0, 0, 2, 4);
        Drag(app, GetHandle(grid), At(grid, 4, 3));
        Assert.AreEqual("1 7 a 0.5\n2 7 b 0.75\n3 7 a 1.00\n4 7 b 1.25\n5 7 a 1.50", notes.Read(0, 0, 5, 4));
        Assert.AreEqual((CellChangeKind.Fill, CellDirection.Down, true), (notes.Changes[^1].Kind, notes.Changes[^1].Direction, notes.Changes[^1].IsSeries));
        CollectionAssert.AreEqual(new[] { new CellRange(0, 0, 5, 4) }, grid.Selection.Ranges.ToArray());
        Undo(app);
        Assert.AreEqual(". . . .", notes.Read(2, 0, 1, 4));

        // One number is repeated, and counts on with Ctrl.
        Set(app, grid, 1, 0, 1, 1);
        Drag(app, GetHandle(grid), At(grid, 3, 0));
        Assert.AreEqual("2\n2\n2", notes.Read(1, 0, 3, 1));
        Undo(app);
        Set(app, grid, 1, 0, 1, 1);
        Drag(app, GetHandle(grid), At(grid, 3, 0), KeyModifiers.Control);
        Assert.AreEqual("2\n3\n4", notes.Read(1, 0, 3, 1));
    }

    [TestMethod]
    public void TheHandle_GoesInEachDirection()
    {
        var (notes, grid) = Create(".");
        notes.Fill(5, 3, "10 20");
        using var app = Start(grid);
        Set(app, grid, 5, 3, 1, 2);
        Drag(app, GetHandle(grid), At(grid, 5, 1));
        Assert.AreEqual("-10 0 10 20", notes.Read(5, 1, 1, 4));
        Set(app, grid, 5, 1, 1, 1);
        Drag(app, GetHandle(grid), At(grid, 3, 1));
        Assert.AreEqual("-10\n-10\n-10", notes.Read(3, 1, 3, 1));

        // Escape gives up.
        Set(app, grid, 5, 3, 1, 2);
        app.MovePointer(GetHandle(grid));
        app.PointerDown();
        app.MovePointer(At(grid, 7, 4));
        Assert.AreEqual(new CellRange(5, 3, 3, 2), grid.HandTarget);
        app.PressKey(Key.Escape);
        Assert.IsNull(grid.HandTarget);
        app.PointerUp();
        Assert.AreEqual(". .", notes.Read(6, 3, 1, 2));
    }

    [TestMethod]
    public void ADoubleClickOnTheHandle_FillsAsFarAsTheNeighbor()
    {
        var (notes, grid) = Create("a 5\nb .\nc .\n. .\nd .");
        using var app = Start(grid, column: 1);
        Click(app, GetHandle(grid), count: 2);
        Assert.AreEqual("5\n5\n5\n.\n.", notes.Read(0, 1, 5, 1));
        Assert.IsFalse(grid.IsEditing);
    }

    [TestMethod]
    public void KeysFillDownAndToTheSide()
    {
        var (notes, grid) = Create("1 2 3");
        using var app = Start(grid);
        Set(app, grid, 0, 0, 3, 3);
        app.PressKey(Key.D, KeyModifiers.Control);
        Assert.AreEqual("1 2 3\n1 2 3\n1 2 3", notes.Read(0, 0, 3, 3));
        Set(app, grid, 3, 1, 1, 1);
        app.PressKey(Key.D, KeyModifiers.Control);
        Assert.AreEqual("2", notes[3, 1], "From the cell above it.");
        Set(app, grid, 0, 0, 2, 3);
        app.PressKey(Key.R, KeyModifiers.Control);
        Assert.AreEqual("1 1 1\n1 1 1\n1 2 3", notes.Read(0, 0, 3, 3));
    }

    [TestMethod]
    public void AProgram_FillsAndMoves_AndHearsOfAWrongRange()
    {
        var (notes, grid) = Create("1 a");
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(0, 0, 1, 2));
            Assert.IsTrue(grid.Fill(new CellRange(0, 0, 3, 2)));
            Assert.ThrowsExactly<ArgumentException>(() => grid.Fill(new CellRange(0, 0, 3, 2)));
            Assert.ThrowsExactly<ArgumentException>(() => grid.Fill(new CellRange(0, 0, 4, 3)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.MoveTo(new CellPosition(30, 0), copies: false));
            Assert.IsTrue(grid.MoveTo(new CellPosition(4, 1), copies: false));
        });
        Assert.AreEqual(". . .\n. . .\n. . .\n. . .\n. 1 a\n. 1 a\n. 1 a", notes.Read(0, 0, 7, 3));
    }

    // ---- Moving

    [TestMethod]
    public void TheFrame_MovesCells_AndCopiesThemWithCtrl()
    {
        var (notes, grid) = Create("a b\nc d");
        using var app = Start(grid);
        Set(app, grid, 0, 0, 2, 2);
        var bounds = grid.GetBounds(new CellRange(0, 0, 2, 2))!.Value;
        var top = new PointF64(At(grid, 0, 0).X, bounds.Bottom);
        Drag(app, top, new PointF64(At(grid, 0, 2).X, At(grid, 5, 0).Y));
        Assert.AreEqual("a b\nc d", notes.Read(4, 2, 2, 2));
        Assert.AreEqual(". .\n. .", notes.Read(0, 0, 2, 2));
        CollectionAssert.AreEqual(new[] { new CellRange(4, 2, 2, 2) }, grid.Selection.Ranges.ToArray());
        bounds = grid.GetBounds(new CellRange(4, 2, 2, 2))!.Value;
        Drag(app, new PointF64(bounds.Left, At(grid, 4, 2).Y), At(grid, 0, 0), KeyModifiers.Control);
        Assert.AreEqual("a b\nc d", notes.Read(4, 2, 2, 2));
        Assert.AreEqual("a b\nc d", notes.Read(0, 0, 2, 2));
        Undo(app);
        Undo(app);
        Assert.AreEqual("a b\nc d", notes.Read(0, 0, 2, 2));
        Assert.AreEqual(". .\n. .", notes.Read(4, 2, 2, 2));
    }

    [TestMethod]
    public void AClickOnTheFrame_IsAClick()
    {
        var (notes, grid) = Create("a b\nc d");
        using var app = Start(grid);
        Set(app, grid, 0, 0, 2, 2);
        var bounds = grid.GetBounds(new CellRange(0, 0, 2, 2))!.Value;
        Click(app, new PointF64(At(grid, 1, 0).X, bounds.Bottom - 2));
        Assert.AreEqual(new CellPosition(1, 0), grid.Selection.Active);
        Assert.IsTrue(grid.Selection.Last.IsOneCell);
        Click(app, new PointF64(At(grid, 1, 0).X, grid.GetBounds(new CellRange(1, 0, 1, 1))!.Value.Bottom - 2), count: 2);
        Assert.IsTrue(grid.IsEditing);
        Assert.AreEqual(0, notes.Changes.Count);
    }

    [TestMethod]
    public void AGridForReading_HasNoHandle_AndNothingToHold()
    {
        var notes = new Notes(20, 1) { LockedColumn = 0 };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        Assert.IsTrue(grid.HandleRange.IsEmpty);
        Drag(app, GetHandle(grid), At(grid, 4, 0));
        Assert.AreEqual(0, notes.Changes.Count);
    }

    // ---- All of it at random

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void RandomChanges_AreTakenBack(int seed)
    {
        var random = new Random(seed);
        var (notes, grid) = Create("1 2 x\n2 4 y\n3 6 z", rows: 12, columns: 7);
        var states = new List<string> { ReadAll() };
        using var app = Start(grid);
        grid.Refused += static (_, e) => e.IsHandled = true;
        var steps = new List<string>();
        for (var i = 0; i < 80; i++)
        {
            app.Run(() =>
            {
                var range = new CellRange(random.Next(9), random.Next(5), random.Next(1, 4), random.Next(1, 3));
                grid.Selection.Set(range);
                var before = ReadAll();
                switch (random.Next(5))
                {
                    case 0:
                        steps.Add($"clear {range}");
                        _ = grid.Clear();
                        break;
                    case 1:
                        var copies = random.Next(2) == 0;
                        var target = new CellPosition(random.Next(12), random.Next(7));
                        steps.Add($"move {range} to {target}, {copies}");
                        _ = grid.MoveTo(target, copies);
                        break;
                    case 2:
                        var end = Math.Min(12, range.RowEnd + random.Next(1, 4));
                        steps.Add($"fill {range} to {end}");
                        _ = end > range.RowEnd && grid.Fill(CellRange.FromEnds(range.Row, range.Column, end, range.ColumnEnd));
                        break;
                    default:
                        var text = random.Next(20).ToString(System.Globalization.CultureInfo.InvariantCulture);
                        steps.Add($"write {text} at {range.Start}");
                        _ = grid.WriteActive(text);
                        break;
                }

                if (ReadAll() is var now && now != before)
                {
                    states.Add(now);
                }
            });
        }

        app.Run(() =>
        {
            for (var i = states.Count - 2; i >= 0; i--)
            {
                Assert.IsNotNull(grid.History!.Undo());
                Assert.AreEqual(states[i], ReadAll(), string.Join("; ", steps));
            }

            Assert.IsFalse(grid.History!.CanUndo);
            for (var i = 1; i < states.Count; i++)
            {
                Assert.IsNotNull(grid.History.Redo());
                Assert.AreEqual(states[i], ReadAll());
            }

            Assert.IsNull(grid.History.Redo());
        });

        string ReadAll() => notes.Read(0, 0, 12, 7);
    }
}
