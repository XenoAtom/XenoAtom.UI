// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>What is selected, and where somebody writes, while rows move and cells are merged.</summary>
[TestClass]
public sealed class CellMovedSelectionTests
{
    [TestMethod]
    public void CtrlEnter_LeavesOutARowThatHasComeBetween()
    {
        var notes = new Notes(7, 3) { [0, 0] = "one", [1, 0] = "two", [4, 0] = "keep" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 2, 1)));
        app.Type("edit");
        app.Run(() =>
        {
            notes.Fill(0, 0, "one\nkeep\ntwo\n.\n.");
            notes.Rows.Move(4, 1, 1);
        });
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("edit\nkeep\nedit", notes.Read(0, 0, 3, 1));
    }

    [TestMethod]
    public void CtrlEnter_WritesIntoARowThatHasGoneAway()
    {
        var notes = new Notes(6, 4) { [0, 0] = "a", [1, 0] = "b" };
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Run(() => grid.Selection.Set(new CellRange(0, 0, 2, 1)));
        app.Type("new");
        app.Run(() =>
        {
            notes.Fill(0, 0, "b\n.\n.\na");
            notes.Rows.Move(0, 1, 3);
        });
        app.PressKey(Key.Enter, KeyModifiers.Control);
        Assert.AreEqual("new\n.\n.\nnew", notes.Read(0, 0, 4, 1));
    }

    [TestMethod]
    public void TwoGrids_TakeMergedCellsAlong_WhoeverAsksFirst()
    {
        var notes = new Notes(7, 3);
        var (grid, other) = (new CellGrid(notes), new CellGrid(notes));
        grid.Selection.Set(new CellPosition(0, 1));
        other.Selection.Set(new CellPosition(0, 1));
        var range = new CellRange(0, 0, 1, 2);
        notes.Merges.Add(range);
        Assert.AreEqual(new CellPosition(0, 0), grid.Selection.Active);
        notes.Merges.Remove(range);
        Assert.AreEqual(range, grid.Selection.Ranges.Single());
        Assert.AreEqual(range, other.Selection.Ranges.Single());
        Assert.AreEqual(grid.Selection.Active, other.Selection.Active);
    }

    [TestMethod]
    public void TwoRanges_StayTwo_WhenOtherRowsMove()
    {
        var notes = new Notes(8, 5);
        var grid = new CellGrid(notes);
        grid.Selection.Set(new CellRange(1, 0, 1, 2));
        grid.Selection.Add(new CellRange(2, 0, 1, 2));
        notes.Rows.Move(4, 1, 6);
        notes.Rows.Move(5, 1, 0);
        notes.Rows.Insert(3, 1);
        Assert.IsFalse(grid.Selection.Contains(new CellPosition(3, 0)), "It comes between two ranges, and not into one.");
        Assert.AreEqual(4, grid.Selection.CountCells());
    }

    [TestMethod]
    public void ARange_IsOneAgain_AfterAllMovesWereTakenBack()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var random = new Random(seed);
            var notes = new Notes(14, 14);
            var grid = new CellGrid(notes);
            var range = new CellRange(2, 2, 8, 8);
            grid.Selection.Set(range);
            var moves = new Stack<(CellAxis Axis, int First, int Count, int NewIndex)>();
            for (var i = 0; i < 36; i++)
            {
                var (axis, count) = (random.Next(2) == 0 ? notes.Rows : notes.Columns, random.Next(1, 6));
                var (first, newIndex) = (random.Next(axis.Count - count + 1), random.Next(axis.Count - count + 1));
                axis.Move(first, count, newIndex);
                moves.Push((axis, first, count, newIndex));
            }

            foreach (var (axis, first, count, newIndex) in moves)
            {
                axis.Move(newIndex, count, first);
            }

            CollectionAssert.AreEqual(new[] { range }, grid.Selection.Ranges.ToArray(), $"seed {seed}");
        }
    }
}
