// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Groups of rows and columns, see <see cref="CellOutlines"/>.</summary>
[TestClass]
public sealed class CellOutlinesTests
{
    private const double Row = 24;
    private const double Column = 80;
    private const double Level = 18;

    /// <summary>A year with its quarters and months. The sums are in the rows 3, 7, 11, 15 and 16.</summary>
    private static CellAxis CreateYear(CellAxis? axis = null)
    {
        var rows = axis ?? new CellAxis(40, Row);
        for (var quarter = 0; quarter < 4; quarter++)
        {
            rows.Outlines.Group(quarter * 4, 3);
        }

        rows.Outlines.Group(0, 16);
        return rows;
    }

    private static string GetVisible(CellAxis axis) => string.Join(' ', Enumerable.Range(0, axis.Count).Where(line => !axis.IsHidden(line)).TakeWhile(static line => line < 20));

    [TestMethod]
    public void Groups_AreInEachOther()
    {
        var rows = CreateYear();
        var outlines = rows.Outlines;
        Assert.AreEqual((2, 2, 1, 0), (outlines.LevelCount, outlines.GetLevel(0), outlines.GetLevel(3), outlines.GetLevel(16)));
        Assert.AreEqual(new CellOutline(0, 16, 1, true), outlines.Find(5, 1));
        Assert.AreEqual(new CellOutline(4, 3, 2, true), outlines.Find(5, 2));
        Assert.IsNull(outlines.Find(3, 2));

        outlines.Close(5, 2);
        Assert.AreEqual("0 1 2 3 7 8 9 10 11 12 13 14 15 16 17 18 19", GetVisible(rows));
        outlines.Close(0, 1);
        Assert.AreEqual("16 17 18 19", GetVisible(rows));

        // What was closed in it still is, and what was hidden by hand too.
        rows.Hide(1, 1);
        outlines.Open(0, 1);
        Assert.AreEqual("0 2 3 7 8 9 10 11 12 13 14 15 16 17 18 19", GetVisible(rows));
        rows.Show(0, 16);
        outlines.ShowLevels(1);
        Assert.AreEqual("3 7 11 15 16 17 18 19", GetVisible(rows));
        outlines.ShowLevels(0);
        Assert.AreEqual("16 17 18 19", GetVisible(rows));
        outlines.ShowLevels(2);
        Assert.AreEqual(40, rows.VisibleCount);
    }

    [TestMethod]
    public void GroupAndUngroup_GoBothWays()
    {
        var rows = new CellAxis(40, Row);
        rows.Outlines.Group(2, 3);
        rows.Outlines.Close(2, 1);
        rows.Outlines.Group(0, 10);
        Assert.AreEqual((new CellOutline(0, 10, 1, true), new CellOutline(2, 3, 2, false)), (rows.Outlines.Find(3, 1), rows.Outlines.Find(3, 2)));
        rows.Outlines.Ungroup(0, 10);
        Assert.AreEqual((new CellOutline(2, 3, 1, false), 1), (rows.Outlines.Find(3, 1), rows.Outlines.LevelCount));
        rows.Outlines.Ungroup(0, 40);
        Assert.AreEqual((0, 40, 1), (rows.Outlines.LevelCount, rows.VisibleCount, rows.RunCount));

        // Two groups without a line between them are one.
        rows.Outlines.Group(4, 2);
        rows.Outlines.Close(4, 1);
        rows.Outlines.Group(6, 2);
        Assert.AreEqual((new CellOutline(4, 4, 1, true), 40), (rows.Outlines.Find(7, 1), rows.VisibleCount));
        for (var i = 1; i < CellOutlines.MostLevels; i++)
        {
            rows.Outlines.Group(4, 1);
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => rows.Outlines.Group(0, 40));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => rows.Outlines.Group(0, 41));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => rows.Outlines.Find(0, 0));
        rows.Outlines.Group(3, 0);
        Assert.AreEqual(8, rows.Outlines.LevelCount);
    }

    [TestMethod]
    public void Groups_FollowTheirLines()
    {
        var rows = CreateYear();
        rows.Outlines.Close(5, 2);

        // Between two lines of a closed group, and beside it.
        rows.Insert(5, 2);
        Assert.AreEqual((new CellOutline(4, 5, 2, false), true), (rows.Outlines.Find(5, 2), rows.IsHidden(5)));
        rows.Insert(4, 1);
        Assert.AreEqual((1, false), (rows.Outlines.GetLevel(4), rows.IsHidden(4)));
        rows.Insert(0, 1);
        Assert.AreEqual(0, rows.Outlines.GetLevel(0));

        // Undo brings back exactly what was there, also when two groups have become one in the meantime.
        var before = Describe(rows);
        var part = rows.Remove(10, 3);
        Assert.AreNotEqual(before, Describe(rows));
        rows.Insert(10, part);
        Assert.AreEqual(before, Describe(rows));
        rows.Move(5, 9, 20);
        rows.Move(20, 9, 5);
        Assert.AreEqual(before, Describe(rows));
    }

    private static string Describe(CellAxis axis) => string.Join(' ', Enumerable.Range(0, axis.Count).Select(line => $"{axis.Outlines.GetLevel(line)}{(axis.IsHidden(line) ? "-" : "")}"));

    [TestMethod]
    public void RandomLevels_AgreeWithAList()
    {
        for (var seed = 1; seed <= 200; seed++)
        {
            var random = new Random(seed);
            var (axis, levels) = (new CellAxis(40, Row), new List<int>(new int[40]));
            for (var step = 0; step < 50; step++)
            {
                var first = random.Next(levels.Count + 1);
                var count = random.Next(Math.Min(levels.Count - first, 9) + 1);
                switch (random.Next(5))
                {
                    case 0 when levels.Skip(first).Take(count).All(static level => level < CellOutlines.MostLevels):
                        axis.Outlines.Group(first, count);
                        Change(first, count, static level => level + 1);
                        break;
                    case 1 when count > 0:
                        var lowest = Math.Max(1, levels.GetRange(first, count).Min());
                        axis.Outlines.Ungroup(first, count);
                        Change(first, count, level => level < lowest ? level : level - 1);
                        break;
                    case 2:
                        var between = first > 0 && first < levels.Count ? Math.Min(levels[first - 1], levels[first]) : 0;
                        axis.Insert(first, count);
                        levels.InsertRange(first, Enumerable.Repeat(between, count));
                        break;
                    case 3 when levels.Count > 20:
                        axis.Remove(first, count);
                        levels.RemoveRange(first, count);
                        break;
                    case 4:
                        var (to, moved) = (random.Next(levels.Count - count + 1), levels.GetRange(first, count));
                        axis.Move(first, count, to);
                        levels.RemoveRange(first, count);
                        levels.InsertRange(to, moved);
                        break;
                }

                Assert.AreEqual(levels.Count == 0 ? 0 : levels.Max(), axis.Outlines.LevelCount);
                for (var line = 0; line < levels.Count; line++)
                {
                    Assert.AreEqual(levels[line], axis.Outlines.GetLevel(line), $"seed {seed}, step {step}");
                    for (var level = 1; level <= 3; level++)
                    {
                        var (start, end) = (line, line);
                        while (start > 0 && levels[start - 1] >= level)
                        {
                            start--;
                        }

                        while (end < levels.Count && levels[end] >= level)
                        {
                            end++;
                        }

                        Assert.AreEqual(levels[line] < level ? null : new CellOutline(start, end - start, level, true), axis.Outlines.Find(line, level), $"seed {seed}, step {step}, line {line}");
                    }
                }
            }

            void Change(int first, int count, Func<int, int> change)
            {
                for (var i = first; i < first + count; i++)
                {
                    levels[i] = change(levels[i]);
                }
            }
        }
    }

    private static (TestApplication App, CellGrid Grid) Open(Action<CellGrid>? change = null)
    {
        var names = new[] { "Jan", "Feb", "Mar", "Q1", "Apr", "May", "Jun", "Q2", "Jul", "Aug", "Sep", "Q3", "Oct", "Nov", "Dec", "Q4", "Year" };
        var grid = new CellGrid(CellSource.Create(40, 12, cell => cell.Row >= names.Length ? "" : cell.Column == 0 ? names[cell.Row] : cell.Column < 5 ? $"{(cell.Row + 3) * (cell.Column + 7)}" : "")) { Width = 640, Height = 480 };
        CreateYear(grid.Source.Rows).DefaultSize = Row;
        grid.Source.Columns.DefaultSize = Column;
        grid.Source.Columns.Outlines.Group(1, 3);
        change?.Invoke(grid);
        return (TestApplication.Show(grid), grid);
    }

    /// <summary>Gets the place of a row beside the titles, for a level.</summary>
    private static PointF64 GetPlace(CellGrid grid, int row, int level)
    {
        var (cells, all) = (grid.GetBounds(new CellRange(row, 0, 1, 1))!.Value, grid.Bounds);
        return new PointF64(all.Left + (Level * (level - .5)), all.Top + ((cells.Top + cells.Bottom) / 2));
    }

    private static void Click(TestApplication app, PointF64 place)
    {
        app.MovePointer(place);
        app.PointerDown();
        app.PointerUp();
    }

    [TestMethod]
    public void TheButtons_OpenAndClose()
    {
        var (app, grid) = Open();
        using (app)
        {
            var rows = grid.Source.Rows;
            Click(app, GetPlace(grid, 7, 2));
            Assert.AreEqual(new CellOutline(4, 3, 2, false), rows.Outlines.Find(4, 2));
            Click(app, GetPlace(grid, 7, 2));
            Assert.AreEqual(40, rows.VisibleCount);

            // The line of a group closes it too, and the numbers show a level.
            Click(app, GetPlace(grid, 1, 1));
            Assert.AreEqual("16 17 18 19", GetVisible(rows));
            var title = grid.GetBounds(new CellRange(16, 0, 1, 1))!.Value;
            Click(app, new PointF64(Level * 1.5, title.Top - 12));
            Assert.AreEqual("3 7 11 15 16 17 18 19", GetVisible(rows));
            Click(app, new PointF64(Level * 2.5, title.Top - 12));
            Assert.AreEqual(40, rows.VisibleCount);

            Assert.AreEqual(new CellHit(CellArea.RowOutlines, new CellPosition(7, 1)), grid.HitTest(GetPlace(grid, 7, 2)));
            Assert.AreEqual(new CellHit(CellArea.RowOutlines, new CellPosition(-1, 2)), grid.HitTest(new PointF64(Level * 2.5, title.Top - 12)));
            Assert.AreEqual(CellArea.None, grid.HitTest(new PointF64(5, 5)).Area);

            // All this selects nothing. The first cell got the keyboard with the first click.
            Assert.AreEqual(new CellRange(0, 0, 1, 1), grid.Selection.Ranges.Single());
        }
    }

    [TestMethod]
    public void TheKeys_CloseAndOpenTheGroupOfTheActiveCell()
    {
        var (app, grid) = Open();
        using (app)
        {
            var rows = grid.Source.Rows;
            app.Run(() => grid.Focus());
            app.Run(() => grid.Selection.Set(new CellRange(5, 0, 1, 1)));
            app.PressKey(Key.Up, KeyModifiers.Alt | KeyModifiers.Shift);
            Assert.AreEqual((new CellPosition(7, 0), false), (grid.Selection.Active, rows.Outlines.Find(5, 2)!.Value.IsOpen));
            app.PressKey(Key.Down, KeyModifiers.Alt | KeyModifiers.Shift);
            Assert.AreEqual(40, rows.VisibleCount);
            app.PressKey(Key.Up, KeyModifiers.Alt | KeyModifiers.Shift);
            app.PressKey(Key.Up, KeyModifiers.Alt | KeyModifiers.Shift);
            Assert.AreEqual((new CellPosition(16, 0), "16 17 18 19"), (grid.Selection.Active, GetVisible(rows)));
            app.PressKey(Key.Down, KeyModifiers.Alt | KeyModifiers.Shift);
            Assert.AreEqual("0 1 2 3 7 8 9 10 11 12 13 14 15 16 17 18 19", GetVisible(rows));

            // A group of columns, when the row is in none.
            app.Run(() => grid.Selection.Set(new CellRange(20, 2, 1, 1)));
            app.PressKey(Key.Up, KeyModifiers.Alt | KeyModifiers.Shift);
            Assert.AreEqual((new CellPosition(20, 4), true), (grid.Selection.Active, grid.Source.Columns.IsHidden(2)));
        }
    }

    [TestMethod]
    public void AScreenReader_OpensAndClosesGroups()
    {
        var (app, grid) = Open();
        using (app)
        {
            app.Run(() => grid.Focus());
            app.Run(() => grid.Selection.Set(new CellRange(5, 0, 1, 1)));
            Assert.AreEqual(SemanticStates.Expanded, GetState());
            app.Find(Role.Cell).Collapse();
            Assert.AreEqual((true, new CellPosition(7, 0)), (grid.Source.Rows.IsHidden(5), grid.Selection.Active));
            Assert.AreEqual(SemanticStates.Collapsed, GetState());
            app.Find(Role.Cell).Expand();
            Assert.IsFalse(grid.Source.Rows.IsHidden(5));
        }

        SemanticStates GetState() => app.Find(Role.Cell).States & (SemanticStates.Expanded | SemanticStates.Collapsed);
    }

    [TestMethod]
    public void WithoutGroups_NothingIsBesideTheTitles()
    {
        var (app, grid) = Open();
        using (app)
        {
            var with = grid.GetBounds(new CellRange(0, 0, 1, 1))!.Value;
            app.Run(() =>
            {
                grid.Source.Rows.Outlines.Ungroup(0, 40);
                grid.Source.Rows.Outlines.Ungroup(0, 40);
                grid.Source.Columns.Outlines.Ungroup(0, 12);
            });
            var without = grid.GetBounds(new CellRange(0, 0, 1, 1))!.Value;
            Assert.AreEqual((3 * Level, 2 * Level), (with.Left - without.Left, with.Top - without.Top));
            app.Run(() => grid.Source.Rows.Outlines.Group(30, 5));
            Assert.AreEqual(2 * Level, grid.GetBounds(new CellRange(0, 0, 1, 1))!.Value.Left - without.Left);
        }
    }

    [TestMethod]
    public void TheGroups_LookRight()
    {
        var (app, grid) = Open(static grid =>
        {
            grid.Frozen = new CellPanes(Rows: 1);
            grid.Source.Rows.Outlines.Close(9, 2);
        });
        using (app)
        {
            app.Verify();
        }
    }

    [TestMethod]
    public void SummariesBefore_LookRight()
    {
        var (app, grid) = Open(static grid =>
        {
            var rows = grid.Source.Rows.Outlines;
            rows.Ungroup(0, 16);
            rows.Ungroup(0, 16);
            rows.IsSummaryFirst = true;
            rows.Group(1, 8);
            rows.Group(2, 3);
            rows.Group(6, 2);
            rows.Close(6, 2);
            grid.FlowDirection = FlowDirection.RightToLeft;
        });
        using (app)
        {
            app.Verify();
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void Scrolling_AllocatesNothing()
    {
        var source = CellSource.Create(100_000, 20, static cell => "7");
        var rows = source.Rows;
        for (var i = 0; i < 90_000; i += 10)
        {
            rows.Outlines.Group(i, 9);
        }

        var grid = new CellGrid(source) { Width = 640, Height = 480 };
        using var app = TestApplication.Show(grid);
        var row = 0;
        void Scroll() => app.Run(() => grid.ScrollTo(new CellRange(row += 20, 0, 1, 1)));
        for (var i = 0; i < 40; i++)
        {
            Scroll();
        }

        Assert.AreEqual(0, app.Allocations(Scroll));
    }
}
