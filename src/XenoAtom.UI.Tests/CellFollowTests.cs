// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>What is selected stays the same cells when rows and columns come, go and move, whoever reads it and when.</summary>
[TestClass]
public sealed class CellFollowTests
{
    [TestMethod]
    public void TwoGrids_SelectTheSame_WhenOnlyOneWasAskedInBetween()
    {
        var notes = new Notes(10, 10);
        var (asked, late) = (new CellGrid(notes), new CellGrid(notes));
        asked.Selection.Set(new CellPosition(9, 9));
        late.Selection.Set(new CellPosition(9, 9));
        notes.Rows.Remove(0, 1);
        Assert.AreEqual(new CellPosition(8, 9), asked.Selection.Active);
        notes.Columns.Remove(0, 1);
        Assert.AreEqual(new CellPosition(8, 8), asked.Selection.Active);
        Assert.AreEqual(new CellPosition(8, 8), late.Selection.Active);
    }

    [TestMethod]
    public void ManyChanges_GiveTheSame_WhetherSomebodyAsksAfterEachOrOnlyAtTheEnd()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var notes = new Notes(12, 12);
            var (asked, late) = (new CellGrid(notes), new CellGrid(notes));
            for (var i = 0; i < 3; i++)
            {
                var range = new CellRange(random.Next(10), random.Next(10), random.Next(1, 4), random.Next(1, 4));
                asked.Selection.Add(range);
                late.Selection.Add(range);
            }

            var steps = new List<string>();
            for (var i = 0; i < 12; i++)
            {
                var isRow = random.Next(2) == 0;
                var axis = isRow ? notes.Rows : notes.Columns;
                var (first, count) = (random.Next(axis.Count), random.Next(1, 4));
                count = Math.Min(count, axis.Count - first);
                switch (random.Next(3))
                {
                    case 0:
                        axis.Insert(first, count);
                        break;
                    case 1 when axis.Count > count:
                        axis.Remove(first, count);
                        break;
                    default:
                        axis.Move(first, count, random.Next(axis.Count - count + 1));
                        break;
                }

                steps.Add($"{(isRow ? "row" : "column")} {first} {count}");
                _ = asked.Selection.Active;
            }

            Assert.AreEqual(Describe(asked), Describe(late), $"{seed}: {string.Join(", ", steps)}");
        }

        static string Describe(CellGrid grid)
        {
            var cells = Enumerable.Range(0, 60).SelectMany(static row => Enumerable.Range(0, 60).Select(column => new CellPosition(row, column))).Where(grid.Selection.Contains);
            return $"{grid.Selection.Active}: {string.Join(" ", cells.Select(static cell => $"{cell.Row},{cell.Column}"))}";
        }
    }

    [TestMethod]
    public void LinesThatWereMovedAndMovedBack_LeaveOneRange()
    {
        var notes = new Notes(10, 10);
        var grid = new CellGrid(notes);
        grid.Selection.Set(new CellRange(1, 1, 3, 3));
        notes.Rows.Move(1, 1, 5);
        Assert.HasCount(2, grid.Selection.Ranges);
        notes.Rows.Move(5, 1, 1);
        notes.Columns.Move(1, 1, 5);
        notes.Columns.Move(5, 1, 1);
        Assert.AreEqual(new CellRange(1, 1, 3, 3), grid.Selection.Ranges.Single());
    }

    [TestMethod]
    public void MovedLines_NeverMakeMoreThanAThousandRanges()
    {
        var notes = new Notes(10, 2000);
        var grid = new CellGrid(notes);
        for (var i = 0; i <= 500; i++)
        {
            grid.Selection.Add(new CellRange(0, 2 * i, 4, 1));
        }

        var active = grid.Selection.Active;
        notes.Rows.Move(1, 1, 7);
        Assert.HasCount(1000, grid.Selection.Ranges);
        Assert.AreEqual(active, grid.Selection.Active);
    }

    [TestMethod]
    public void AfterManyChanges_TheSelectionHasCountedEachOfThemOnce()
    {
        var notes = new Notes(10, 3);
        var grid = new CellGrid(notes);
        grid.Selection.Set(new CellPosition(9, 0));
        for (var i = 0; i < 256; i++)
        {
            notes.Rows.Insert(0, 1);
            notes.Rows.Remove(0, 1);
        }

        notes.Rows.Remove(0, 1);
        Assert.AreEqual(new CellPosition(8, 0), grid.Selection.Active);
    }

    [TestMethod]
    public void AProgram_MovesWhatIsSelectedNow()
    {
        var notes = new Notes(8, 3);
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            notes.Rows.Insert(0, 1);
            notes[0, 0] = "new";
            notes[1, 0] = "first";
            Assert.IsTrue(grid.MoveTo(new CellPosition(3, 0), copies: false));
        });
        Assert.AreEqual("new\n.\n.\nfirst", notes.Read(0, 0, 4, 1));

        var other = new Notes(8, 3) { [0, 0] = "keep" };
        app.Run(() =>
        {
            grid.Source = other;
            Assert.IsFalse(grid.MoveTo(new CellPosition(3, 0), copies: false), "Nothing is selected in the other sheet.");
        });
        Assert.AreEqual("keep", other[0, 0]);
    }

    [TestMethod]
    public void CellsThatAreMergedLater_ComeAlong()
    {
        var notes = new Notes(8, 4);
        var grid = new CellGrid(notes);
        using var app = Start(grid, row: 1);
        app.Run(() => notes.Merges.Add(new CellRange(0, 0, 2, 2)));
        Assert.AreEqual(default(CellPosition), grid.Selection.Active);
        Assert.AreEqual(new CellRange(0, 0, 2, 2), grid.Selection.Ranges.Single());

        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(4, 0, 1, 2));
            grid.Selection.Add(new CellRange(5, 1, 1, 3));
            notes.Merges.Add(new CellRange(4, 1, 2, 1));
        });
        Assert.AreEqual(8, grid.Selection.CountCells(), "No cell is in two ranges.");
        Assert.AreEqual(new CellPosition(4, 1), grid.Selection.Active);
    }

    [TestMethod]
    public void AClosedGroupThatMeetsAnOpenOne_IsOpenWithIt_AndComesBackClosed()
    {
        var rows = new CellAxis(10, 10);
        rows.Outlines.Group(0, 2);
        rows.Outlines.Group(3, 2);
        rows.Outlines.Close(0, 1);
        var part = rows.Remove(2, 1);
        Assert.AreEqual((new CellOutline(0, 4, 1, true), 7), (rows.Outlines.Find(0, 1), rows.VisibleCount), "Two of its lines are seen.");
        rows.Insert(2, part);
        Assert.AreEqual((new CellOutline(0, 2, 1, false), 8), (rows.Outlines.Find(0, 1), rows.VisibleCount), "Undo brings back what was there.");

        rows.Move(2, 1, 6);
        Assert.IsTrue(rows.Outlines.Find(3, 1)!.Value.IsOpen);
        rows.Outlines.Close(3, 1);
        Assert.AreEqual((new CellOutline(0, 4, 1, false), 6), (rows.Outlines.Find(0, 1), rows.VisibleCount));
        rows.Outlines.Open(0, 1);
        Assert.AreEqual(10, rows.VisibleCount);
    }
}
