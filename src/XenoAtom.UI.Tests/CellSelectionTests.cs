// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;
using Sheet = XenoAtom.UI.Tests.CellGridTests.Sheet;

namespace XenoAtom.UI.Tests;

/// <summary>What is selected in a <see cref="CellGrid"/>, by the app, with keys and with the hand.</summary>
[TestClass]
public sealed class CellSelectionTests
{
    private static TestApplication Show(CellGrid grid, double width = 700, double height = 420, FlowDirection flow = FlowDirection.LeftToRight)
        => new(() => new Window("Test") { Width = width, Height = height, Content = grid, FlowDirection = flow }, new TestOptions { Culture = CultureInfo.InvariantCulture });

    /// <summary>Gets the middle of a cell in the window. The grid fills the window.</summary>
    private static PointF64 At(CellGrid grid, int row, int column)
    {
        var bounds = grid.GetBounds(new CellRange(row, column, 1, 1)) ?? throw new AssertFailedException($"Nobody sees the cell {row}:{column}.");
        return new PointF64((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
    }

    private static PointF64 AtColumnTitle(CellGrid grid, int column) => new(At(grid, 0, column).X, 8);

    private static PointF64 AtRowTitle(CellGrid grid, int row, bool isMirrored) => new(isMirrored ? 692 : 8, At(grid, row, 0).Y);

    private static void Press(TestApplication app, PointF64 place, KeyModifiers modifiers = KeyModifiers.None)
    {
        app.HoldKeys(modifiers);
        app.MovePointer(place);
        app.PointerDown();
        app.HoldKeys(KeyModifiers.None);
    }

    private static void Click(TestApplication app, PointF64 place, KeyModifiers modifiers = KeyModifiers.None)
    {
        Press(app, place, modifiers);
        app.PointerUp();

        // The next click is no double click.
        app.Advance(TimeSpan.FromSeconds(1));
    }

    private static bool Copy(TestApplication app, CellGrid grid)
    {
        Task<bool>? copy = null;
        app.Run(() => copy = grid.CopyAsync());
        app.WaitUntil(() => copy!.IsCompleted);
        return copy!.Result;
    }

    private static string Describe(CellGrid grid)
        => $"{(grid.Selection.Active is { } active ? string.Create(CultureInfo.InvariantCulture, $"{active.Row}:{active.Column}") : "none")} | {string.Join(" + ", grid.Selection.Ranges)}";

    private static void Is(CellGrid grid, int row, int column, params CellRange[] ranges)
    {
        Assert.AreEqual(new CellPosition(row, column), grid.Selection.Active, Describe(grid));
        CollectionAssert.AreEquivalent(ranges, grid.Selection.Ranges.ToArray(), Describe(grid));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void RandomChanges_SelectWhatASetOfCellsHas(int seed)
    {
        var random = new Random(seed);
        for (var round = 0; round < 120; round++)
        {
            var sheet = new Sheet(14, 9);
            var hasMerges = random.Next(2) == 0;
            for (var i = 0; i < 4 && hasMerges; i++)
            {
                var range = Next(random, sheet, whole: false);
                if (!range.IsOneCell && !sheet.Touches(range))
                {
                    sheet.Merge(range);
                }
            }

            var grid = new CellGrid(sheet);
            var selection = grid.Selection;
            var (model, others) = (new HashSet<CellPosition>(), (HashSet<CellPosition>?)null);
            var steps = new List<string>();
            for (var step = 0; step < 30; step++)
            {
                var range = Next(random, sheet, whole: true);
                var cells = Close(sheet, range);
                switch (random.Next(8))
                {
                    case 0:
                        steps.Add($"Set {range}");
                        selection.Set(range);
                        (model, others) = ([.. cells], []);
                        break;
                    case 1 or 2:
                        steps.Add($"Add {range}");
                        selection.Add(range);
                        others = [.. model];
                        model.UnionWith(cells);
                        break;
                    case 3:
                        steps.Add($"Remove {range}");
                        selection.Remove(range);
                        model.ExceptWith(cells);
                        others = null;
                        break;
                    case 4 or 5 when selection.Active is { } active && others is not null:
                        var end = new CellPosition(random.Next(sheet.Rows.Count), random.Next(sheet.Columns.Count));
                        steps.Add($"ExtendTo {end}");
                        var last = selection.Last;
                        selection.ExtendTo(end);
                        var between = CellRange.Between(active, end);
                        between = last.IsWholeRows && last.IsWholeColumns ? CellRange.All
                            : last.IsWholeRows ? CellRange.Rows(between.Row, between.RowCount) : last.IsWholeColumns ? CellRange.Columns(between.Column, between.ColumnCount) : between;
                        model = [.. others, .. Close(sheet, between)];
                        break;
                    default:
                        model = ChangeLines(random, sheet, model, selection, steps);
                        others = null;
                        break;
                }

                var all = string.Join("; ", steps);
                Check(sheet, selection, model, all);
            }
        }
    }

    private static void Check(Sheet sheet, CellSelection selection, HashSet<CellPosition> model, string steps)
    {
        var found = new HashSet<CellPosition>();
        foreach (var range in selection.Ranges)
        {
            foreach (var cell in GetCells(range.Clamp(sheet.Rows, sheet.Columns)))
            {
                Assert.IsTrue(found.Add(cell), $"{cell} is in two ranges after: {steps}");
            }
        }

        if (!model.SetEquals(found))
        {
            Assert.Fail($"Missing: {string.Join(", ", model.Except(found))}. Too much: {string.Join(", ", found.Except(model))}. After: {steps}");
        }

        Assert.AreEqual(model.Count, selection.CountCells(), steps);
        Assert.AreEqual(model.Count == 0, selection.Active is null, steps);
        Assert.AreEqual(model.Count == 0, selection.IsEmpty, steps);
        if (selection.Active is { } active)
        {
            Assert.IsTrue(model.Contains(active) && selection.Contains(active), $"{active} is active and not selected after: {steps}");
        }
    }

    /// <summary>Inserts, removes or moves lines. All cells that are still there have to be selected or not as before.</summary>
    private static HashSet<CellPosition> ChangeLines(Random random, Sheet sheet, HashSet<CellPosition> model, CellSelection selection, List<string> steps)
    {
        var isRows = random.Next(2) == 0;
        var axis = isRows ? sheet.Rows : sheet.Columns;
        var numbers = Enumerable.Range(0, axis.Count).ToList();
        var first = random.Next(axis.Count);
        var count = random.Next(1, Math.Min(4, axis.Count - first) + 1);
        switch (random.Next(3))
        {
            case 0:
                steps.Add($"Insert {count} {(isRows ? "rows" : "columns")} at {first}");
                axis.Insert(first, count);
                numbers.InsertRange(first, Enumerable.Repeat(-1, count));
                break;
            case 1 when axis.Count - count >= 3:
                steps.Add($"Remove {count} {(isRows ? "rows" : "columns")} at {first}");
                axis.Remove(first, count);
                numbers.RemoveRange(first, count);
                break;
            default:
                if (sheet.Merges.Count > 0)
                {
                    return model;
                }

                var target = random.Next(axis.Count - count + 1);
                steps.Add($"Move {count} {(isRows ? "rows" : "columns")} from {first} to {target}");
                axis.Move(first, count, target);
                var moved = numbers.GetRange(first, count);
                numbers.RemoveRange(first, count);
                numbers.InsertRange(target, moved);
                break;
        }

        var found = new HashSet<CellPosition>();
        foreach (var range in selection.Ranges)
        {
            found.UnionWith(GetCells(range.Clamp(sheet.Rows, sheet.Columns)));
        }

        var hasOne = false;
        foreach (var cell in GetCells(CellRange.All.Clamp(sheet.Rows, sheet.Columns)))
        {
            var old = numbers[isRows ? cell.Row : cell.Column];
            hasOne |= old >= 0 && model.Contains(isRows ? cell with { Row = old } : cell with { Column = old });
        }

        foreach (var cell in GetCells(CellRange.All.Clamp(sheet.Rows, sheet.Columns)))
        {
            var old = numbers[isRows ? cell.Row : cell.Column];
            if (old >= 0 && hasOne)
            {
                Assert.AreEqual(model.Contains(isRows ? cell with { Row = old } : cell with { Column = old }), found.Contains(cell), $"{cell} after: {string.Join("; ", steps)}");
            }
        }

        Assert.AreEqual(model.Count == 0, found.Count == 0, $"The keys stay somewhere after: {string.Join("; ", steps)}");
        return found;
    }

    private static CellRange Next(Random random, Sheet sheet, bool whole)
    {
        var (row, column) = (random.Next(sheet.Rows.Count), random.Next(sheet.Columns.Count));
        var (rows, columns) = (random.Next(1, Math.Min(5, sheet.Rows.Count - row) + 1), random.Next(1, Math.Min(4, sheet.Columns.Count - column) + 1));
        return (whole ? random.Next(12) : 9) switch
        {
            0 => CellRange.Rows(row, rows),
            1 => CellRange.Columns(column, columns),
            2 => CellRange.All,
            _ => new CellRange(row, column, rows, columns),
        };
    }

    private static HashSet<CellPosition> Close(Sheet sheet, CellRange range)
    {
        range = range.Clamp(sheet.Rows, sheet.Columns);
        for (var isOther = true; isOther;)
        {
            isOther = false;
            foreach (var merged in sheet.Merges)
            {
                if (range.Intersect(merged) is not null && !range.Contains(merged))
                {
                    var (row, column) = (Math.Min(range.Row, merged.Row), Math.Min(range.Column, merged.Column));
                    range = new CellRange(row, column, Math.Max(range.Row + range.RowCount, merged.Row + merged.RowCount) - row, Math.Max(range.Column + range.ColumnCount, merged.Column + merged.ColumnCount) - column);
                    isOther = true;
                }
            }
        }

        return [.. GetCells(range)];
    }

    private static IEnumerable<CellPosition> GetCells(CellRange range)
    {
        for (var row = range.Row; row < range.Row + range.RowCount; row++)
        {
            for (var column = range.Column; column < range.Column + range.ColumnCount; column++)
            {
                yield return new CellPosition(row, column);
            }
        }
    }

    [TestMethod]
    public void Selection_LooksLikeTimbre() => StateSheet.Capture(static () => new CellGrid(CellGridTests.CreateBudget()) { Width = 520, Height = 330, Frozen = new CellPanes(Rows: 1, Columns: 1) }, new StateSheetOptions
    {
        Skins = [Skin.Default, new DraftSkin()],
        Densities = [Density.Regular],
        States =
        [
            new("A range", static (app, _) => Select(app, static selection => selection.Set(new CellRange(4, 1, 4, 3), new CellPosition(5, 2)))),
            new("Several", static (app, _) => Select(app, static selection =>
            {
                selection.Set(new CellRange(3, 0, 3, 2));
                selection.Add(CellRange.Columns(3, 1));
                selection.Remove(new CellRange(6, 3, 1, 1));
            })),
            new("From right to left", static (app, _) =>
            {
                app.Window.FlowDirection = FlowDirection.RightToLeft;
                Select(app, static selection => selection.Set(new CellRange(4, 0, 2, 3)));
            }),
            new("Without the keyboard", static (app, _) => app.Run(() => CellGridTests.FindGrid(app).Selection.Set(new CellRange(4, 1, 4, 3)))),
        ],
    }).Verify();

    private static void Select(TestApplication app, Action<CellSelection> select)
    {
        app.PressKey(Key.Tab);
        app.Run(() => select(CellGridTests.FindGrid(app).Selection));
    }

    [TestMethod]
    public void ModeSaysWhatCanBeSelected()
    {
        var grid = new CellGrid(new Sheet(100, 20));
        using var app = Show(grid);
        var selection = grid.Selection;
        selection.Set(new CellRange(2, 2, 3, 3));
        selection.Add(new CellRange(8, 1, 2, 2));
        Is(grid, 8, 1, new(2, 2, 3, 3), new(8, 1, 2, 2));

        grid.SelectionMode = CellSelectionMode.Range;
        app.Turn();
        Is(grid, 8, 1, new CellRange(8, 1, 2, 2));
        selection.Add(new CellRange(0, 0, 2, 2));
        Is(grid, 0, 0, new CellRange(0, 0, 2, 2));

        grid.SelectionMode = CellSelectionMode.Rows;
        app.Turn();
        Is(grid, 0, 0, CellRange.Rows(0, 2));
        selection.Add(new CellRange(5, 3, 1, 1));
        Is(grid, 5, 3, CellRange.Rows(0, 2), CellRange.Rows(5, 1));

        grid.SelectionMode = CellSelectionMode.One;
        app.Turn();
        Is(grid, 5, 3, new CellRange(5, 3, 1, 1));
        selection.Set(new CellRange(1, 1, 4, 4));
        Is(grid, 1, 1, new CellRange(1, 1, 1, 1));

        grid.SelectionMode = CellSelectionMode.None;
        app.Turn();
        Assert.IsTrue(selection.IsEmpty);
        selection.Set(new CellRange(1, 1, 4, 4));
        Assert.IsNull(selection.Active);
    }

    [TestMethod]
    public void WhoReadsIt_HearsOfEachChange()
    {
        var sheet = new Sheet(100, 20);
        var grid = new CellGrid(sheet);
        var seen = "";
        var text = new TextBlock(() => seen = $"{grid.Selection.Active?.Row}, {grid.Selection.CountCells()}");
        using var app = TestApplication.Show(new VStack(text, grid));
        Assert.AreEqual(", 0", seen);
        grid.Selection.Set(new CellRange(3, 3, 2, 2));
        app.Turn();
        Assert.AreEqual("3, 4", seen);
        sheet.Rows.Insert(0, 5);
        app.Turn();
        Assert.AreEqual("8, 4", seen);
        sheet.Rows.Hide(8, 1);
        app.Turn();
        Assert.AreEqual("8, 2", seen);
        grid.Source = new Sheet(10, 10);
        app.Turn();
        Assert.AreEqual(", 0", seen);
    }

    [TestMethod]
    public void TooManyRanges_AreRefused_AndNothingIsLost()
    {
        var grid = new CellGrid(new Sheet(5000, 5));
        for (var i = 0; i < 1000; i++)
        {
            grid.Selection.Add(new CellRange(2 * i, 0, 1, 1));
        }

        Assert.ThrowsExactly<InvalidOperationException>(() => grid.Selection.Add(new CellRange(4000, 0, 1, 1)));
        Assert.AreEqual(1000, grid.Selection.CountCells());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => grid.Selection.Set(new CellPosition(5000, 0)));
        Assert.ThrowsExactly<ArgumentException>(() => grid.Selection.Set(new CellRange(0, 0, 2, 2), new CellPosition(3, 3)));
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void Arrows_GoOverWhatCanBeSeen(FlowDirection flow)
    {
        var (sheet, isMirrored) = (new Sheet(1000, 100), flow == FlowDirection.RightToLeft);
        var (next, before) = isMirrored ? (Key.Left, Key.Right) : (Key.Right, Key.Left);
        sheet.Rows.Hide(3, 2);
        sheet.Columns.Hide(0, 1);
        var grid = new CellGrid(sheet);
        using var app = Show(grid, flow: flow);
        app.PressKey(Key.Tab);
        Is(grid, 0, 1, new CellRange(0, 1, 1, 1));
        app.PressKey(before);
        Is(grid, 0, 1, new CellRange(0, 1, 1, 1));
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.PressKey(Key.Down);
        app.PressKey(next);
        Is(grid, 5, 2, new CellRange(5, 2, 1, 1));
        app.PressKey(Key.Up, KeyModifiers.Shift);
        app.PressKey(next, KeyModifiers.Shift);
        Is(grid, 5, 2, new CellRange(2, 2, 4, 2));
        app.PressKey(Key.Down, KeyModifiers.Shift);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Is(grid, 5, 2, new CellRange(5, 2, 2, 2));
        app.PressKey(Key.Down);
        Is(grid, 6, 2, new CellRange(6, 2, 1, 1));
    }

    [TestMethod]
    public void Arrows_TakeMergedCellsInOneStep_AndComeOutWhereTheyWentIn()
    {
        var sheet = new Sheet(100, 20);
        sheet.Merge(new CellRange(2, 1, 3, 4));
        var grid = new CellGrid(sheet);
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        grid.GoTo(new CellPosition(1, 3));
        app.PressKey(Key.Down);
        Is(grid, 2, 1, new CellRange(2, 1, 3, 4));
        app.PressKey(Key.Down);
        Is(grid, 5, 3, new CellRange(5, 3, 1, 1));
        app.PressKey(Key.Up);
        app.PressKey(Key.Up);
        Is(grid, 1, 3, new CellRange(1, 3, 1, 1));

        // With Shift a range takes all of them, and the next key goes on behind them.
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Is(grid, 1, 3, new CellRange(1, 1, 4, 4));
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Is(grid, 1, 3, new CellRange(1, 1, 5, 4));
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Is(grid, 1, 3, new CellRange(1, 1, 4, 4));
        app.PressKey(Key.Up, KeyModifiers.Shift);
        Is(grid, 1, 3, new CellRange(1, 3, 1, 1));
    }

    [TestMethod]
    public void CtrlAndArrows_GoToTheEndsOfWhatIsFilled()
    {
        var sheet = new Sheet(1000, 50, isEmpty: true);
        foreach (var row in new[] { 2, 3, 4, 9, 20 })
        {
            sheet.Set(row, 1, "x");
        }

        sheet.Rows.Hide(9, 1);
        var grid = new CellGrid(sheet);
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        grid.GoTo(new CellPosition(0, 1));
        var found = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            app.PressKey(Key.Down, KeyModifiers.Control);
            found.Add(grid.Selection.Active!.Value.Row);
        }

        CollectionAssert.AreEqual(new[] { 2, 4, 20, 999 }, found);
        app.PressKey(Key.Up, KeyModifiers.Control);
        app.PressKey(Key.Up, KeyModifiers.Control | KeyModifiers.Shift);
        Is(grid, 20, 1, new CellRange(4, 1, 17, 1));
        app.PressKey(Key.End, KeyModifiers.Control);
        Is(grid, 999, 49, new CellRange(999, 49, 1, 1));
        Assert.IsNotNull(grid.GetBounds(new CellRange(999, 49, 1, 1)));
        app.PressKey(Key.Home);
        Is(grid, 999, 0, new CellRange(999, 0, 1, 1));
        app.PressKey(Key.Home, KeyModifiers.Control);
        Is(grid, 0, 0, new CellRange(0, 0, 1, 1));
    }

    [TestMethod]
    public void Pages_GoAViewFurther()
    {
        var grid = new CellGrid(new Sheet(10_000, 200)) { Frozen = new CellPanes(Rows: 1) };
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        grid.GoTo(new CellPosition(5, 2));
        app.PressKey(Key.PageDown);
        app.Turn();
        var first = grid.Selection.Active!.Value.Row;
        Assert.IsTrue(first is > 15 and < 25, $"{first}");
        Assert.IsNotNull(grid.GetBounds(new CellRange(first, 2, 1, 1)));
        app.PressKey(Key.PageDown);
        app.PressKey(Key.PageUp);
        app.PressKey(Key.PageUp);
        app.Turn();
        Assert.AreEqual(5, grid.Selection.Active!.Value.Row);
        app.PressKey(Key.PageDown, KeyModifiers.Alt);
        Assert.IsTrue(grid.Selection.Active!.Value is { Row: 5, Column: > 6 and < 12 }, $"{grid.Selection.Active}");
        app.PressKey(Key.PageDown, KeyModifiers.Shift);
        Assert.IsTrue(grid.Selection.Ranges is [{ Row: 5, RowCount: > 10, ColumnCount: 1 }], Describe(grid));
    }

    [TestMethod]
    public void KeysForRowsColumnsAndAll()
    {
        var sheet = new UsedSheet(100, 20);
        var grid = new CellGrid(sheet);
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        grid.GoTo(new CellPosition(3, 2));
        app.PressKey(Key.Right, KeyModifiers.Shift);
        app.PressKey(Key.Space, KeyModifiers.Control);
        Is(grid, 3, 2, CellRange.Columns(2, 2));
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Is(grid, 3, 2, CellRange.Columns(2, 2));
        grid.GoTo(new CellPosition(3, 2));
        app.PressKey(Key.Space, KeyModifiers.Shift);
        Is(grid, 3, 2, CellRange.Rows(3, 1));
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Is(grid, 3, 2, CellRange.Rows(3, 2));
        app.PressKey(Key.A, KeyModifiers.Control);
        Is(grid, 3, 2, new CellRange(0, 0, 8, 6));
        app.PressKey(Key.A, KeyModifiers.Control);
        Is(grid, 3, 2, CellRange.All);
        app.PressKey(Key.End, KeyModifiers.Control);
        Is(grid, 7, 5, new CellRange(7, 5, 1, 1));
    }

    private sealed class UsedSheet(int rows, int columns) : CellSource(new CellAxis(rows, 24), new CellAxis(columns, 88))
    {
        public override CellRange? UsedRange => new CellRange(0, 0, 8, 6);

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

        public override string GetText(CellPosition cell) => UsedRange!.Value.Contains(cell) ? string.Create(CultureInfo.InvariantCulture, $"{cell.Row}:{cell.Column}") : "";
    }

    [TestMethod]
    public void ACommandOfTheGrid_GetsItsKey_AndEnterBelongsToWhoListens()
    {
        var (count, used, outer) = (0, new List<CellPosition>(), 0);
        var grid = new CellGrid(new Sheet(100, 20));
        grid.Commands.Add(new Command("Down", () => count++) { Gesture = new KeyGesture(Key.Down) });
        var panel = new Plate { Content = grid };
        panel.KeyDown += (_, ref e) => outer += e.Key == Key.Enter ? 1 : 0;
        using var app = TestApplication.Show(panel);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down);
        Assert.AreEqual(1, count);
        Is(grid, 0, 0, new CellRange(0, 0, 1, 1));
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, outer);
        grid.Activated += (_, e) => used.Add(e.Value);
        app.PressKey(Key.Right);
        app.PressKey(Key.Enter);
        Assert.AreEqual(1, outer);
        CollectionAssert.AreEqual(new[] { new CellPosition(0, 1) }, used);
    }

    [TestMethod]
    public void WithoutSelection_KeysScroll()
    {
        var grid = new CellGrid(new Sheet(1000, 20)) { SelectionMode = CellSelectionMode.None };
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        app.PressKey(Key.PageDown);
        Assert.IsTrue(grid.ScrollPart.Offset.Y > 100);
        Click(app, new PointF64(200, 200));
        Assert.IsTrue(grid.Selection.IsEmpty);
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void Hand_SelectsCellsAndTitles(FlowDirection flow)
    {
        var grid = new CellGrid(new Sheet(1000, 100)) { Frozen = new CellPanes(Columns: 1) };
        using var app = Show(grid, flow: flow);
        Click(app, At(grid, 2, 3));
        Is(grid, 2, 3, new CellRange(2, 3, 1, 1));
        Click(app, At(grid, 5, 1), KeyModifiers.Shift);
        Is(grid, 2, 3, new CellRange(2, 1, 4, 3));
        Press(app, At(grid, 8, 4), KeyModifiers.Control);
        app.MovePointer(At(grid, 9, 2));
        app.PointerUp();
        app.Advance(TimeSpan.FromSeconds(1));
        Is(grid, 8, 4, new(2, 1, 4, 3), new(8, 2, 2, 3));

        // What is selected goes with Ctrl, also several cells in one drag.
        Press(app, At(grid, 2, 1), KeyModifiers.Control);
        app.MovePointer(At(grid, 2, 3));
        app.PointerUp();
        app.Advance(TimeSpan.FromSeconds(1));
        Is(grid, 8, 4, new(3, 1, 3, 3), new(8, 2, 2, 3));

        // The titles select whole rows and columns, and the corner all.
        Press(app, AtColumnTitle(grid, 2));
        app.MovePointer(AtColumnTitle(grid, 4) + new SizeF64(0, 100));
        app.PointerUp();
        app.Advance(TimeSpan.FromSeconds(1));
        Is(grid, 0, 2, CellRange.Columns(2, 3));
        Click(app, AtRowTitle(grid, 3, flow == FlowDirection.RightToLeft));
        Is(grid, 3, 0, CellRange.Rows(3, 1));
        Click(app, new PointF64(flow == FlowDirection.RightToLeft ? 692 : 8, 8));
        Is(grid, 0, 0, CellRange.All);

        // A click with Ctrl on the only cell leaves it.
        Click(app, At(grid, 2, 2));
        Click(app, At(grid, 2, 2), KeyModifiers.Control);
        Is(grid, 2, 2, new CellRange(2, 2, 1, 1));
    }

    [TestMethod]
    public void Escape_GoesBackToBeforeThePress()
    {
        var grid = new CellGrid(new Sheet(1000, 100));
        using var app = Show(grid);
        Click(app, At(grid, 2, 3));
        Press(app, At(grid, 5, 1), KeyModifiers.Control);
        app.MovePointer(At(grid, 8, 2));
        Assert.AreEqual(2, grid.Selection.Ranges.Count);
        app.PressKey(Key.Escape);
        Is(grid, 2, 3, new CellRange(2, 3, 1, 1));
        app.MovePointer(At(grid, 9, 2));
        app.PointerUp();
        Is(grid, 2, 3, new CellRange(2, 3, 1, 1));
    }

    [TestMethod]
    public void RightPress_SelectsOnlyWhatIsNotSelected()
    {
        var grid = new CellGrid(new Sheet(1000, 100));
        using var app = Show(grid);
        grid.Selection.Set(new CellRange(1, 1, 4, 3));
        app.MovePointer(At(grid, 2, 2));
        app.PointerDown(PointerButton.Right);
        app.PointerUp(PointerButton.Right);
        Is(grid, 1, 1, new CellRange(1, 1, 4, 3));
        app.MovePointer(At(grid, 7, 2));
        app.PointerDown(PointerButton.Right);
        app.PointerUp(PointerButton.Right);
        Is(grid, 7, 2, new CellRange(7, 2, 1, 1));
    }

    [TestMethod]
    public void AtTheEdge_ADragScrollsInBothDirections()
    {
        var grid = new CellGrid(new Sheet(1000, 100)) { Frozen = new CellPanes(Rows: 1, Columns: 1) };
        using var app = Show(grid);
        Press(app, At(grid, 5, 3));
        app.MovePointer(new PointF64(760, 480));
        for (var i = 0; i < 30; i++)
        {
            app.Advance(EdgeScroll.Interval);
        }

        var offset = grid.ScrollPart.Offset;
        Assert.IsTrue(offset is { X: > 100, Y: > 100 }, $"{offset}");
        Assert.IsTrue(grid.Selection.Ranges is [{ Row: 5, Column: 3, RowCount: > 15, ColumnCount: > 6 }], Describe(grid));

        // Over the cells that stay it goes back first, and then selects them.
        app.MovePointer(new PointF64(45, 30));
        app.Advance(EdgeScroll.Interval);
        Assert.IsTrue(grid.Selection.Ranges is [{ Row: > 0, Column: > 0 }], Describe(grid));
        for (var i = 0; i < 60; i++)
        {
            app.Advance(EdgeScroll.Interval);
        }

        Assert.AreEqual(default, grid.ScrollPart.Offset);
        Is(grid, 5, 3, new CellRange(0, 0, 6, 4));
        app.PointerUp();
    }

    [TestMethod]
    public void ADoubleClick_UsesACell()
    {
        var used = new List<CellPosition>();
        var grid = new CellGrid(new Sheet(100, 20));
        grid.Activated += (_, e) => used.Add(e.Value);
        using var app = Show(grid);
        app.MovePointer(At(grid, 4, 2));
        app.PointerDown();
        app.PointerUp();
        app.PointerDown();
        app.PointerUp();
        CollectionAssert.AreEqual(new[] { new CellPosition(4, 2) }, used);
    }

    [TestMethod]
    public void Copy_IsATableWithTabs()
    {
        var sheet = new Sheet(100, 20);
        sheet.Set(1, 1, "a \"b\"\tc");
        sheet.Rows.Hide(2, 1);
        sheet.Merge(new CellRange(3, 1, 1, 2));
        var grid = new CellGrid(sheet);
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        var clipboard = app.System.Clipboard;
        grid.Selection.Set(new CellRange(1, 1, 3, 2));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("\"a \"\"b\"\"\tc\"\t1:2\n3:1\t", clipboard.Data?.Text);

        // Two ranges with the same rows are one table. Others are none.
        grid.Selection.Set(new CellRange(5, 6, 2, 1));
        grid.Selection.Add(new CellRange(5, 1, 2, 2));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("5:1\t5:2\t5:6\n6:1\t6:2\t6:6", clipboard.Data?.Text);
        grid.Selection.Add(new CellRange(8, 0, 1, 1));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("5:1\t5:2\t5:6\n6:1\t6:2\t6:6", clipboard.Data?.Text);

        // The app adds a form, or refuses.
        grid.Copying += (_, e) => (e.Data, e.IsHandled) = (new ClipboardData { Text = "mine" }, e.Ranges[0].Row == 1);
        grid.Selection.Set(new CellPosition(4, 4));
        app.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("mine", clipboard.Data?.Text);
    }

    [TestMethod]
    public void CopyOfAWholeSheet_TakesWhatIsInUse_AndRefusesTooMuch()
    {
        var grid = new CellGrid(new UsedSheet(1_000_000, 1000));
        using var app = Show(grid);
        app.Run(() => grid.Selection.Set(CellRange.Columns(4, 3)));
        var isDone = Copy(app, grid);
        Assert.IsTrue(isDone);
        Assert.AreEqual("0:4\t0:5", app.System.Clipboard.Data?.Text?.Split('\n')[0]);
        Assert.AreEqual(8, app.System.Clipboard.Data?.Text?.Split('\n').Length);
        app.Run(() => grid.Source = new Sheet(1_000_000, 1000, isEmpty: true));
        app.Run(() => grid.Selection.Set(CellRange.All));
        Assert.IsFalse(Copy(app, grid));
    }

    [TestMethod]
    [DoNotParallelize]
    public void ArrowsAndDrags_AllocateNothing()
    {
        var grid = new CellGrid(new Sheet(100_000, 500, isEmpty: true));
        using var app = Show(grid);
        app.PressKey(Key.Tab);
        grid.GoTo(new CellPosition(3, 3));
        Work();
        Assert.AreEqual(0, app.Allocations(Work));

        void Work()
        {
            for (var i = 0; i < 3; i++)
            {
                app.PressKey(Key.Down);
                app.PressKey(Key.Right, KeyModifiers.Shift);
                app.PressKey(Key.Up);
                app.PressKey(Key.Left, KeyModifiers.Shift);
                app.PressKey(Key.Left);
            }
        }
    }

    [TestMethod]
    public void AFinger_SelectsWithATap_AndScrollsWithADrag()
    {
        var grid = new CellGrid(new Sheet(1000, 40));
        using var app = Show(grid);
        var used = new List<CellPosition>();
        grid.Activated += (_, e) => used.Add(e.Value);
        var start = At(grid, 8, 2);
        Touch(InputEventKind.PointerPressed, start);
        Assert.AreEqual(default(CellPosition), grid.Selection.Active, "It can still become a scroll.");
        Touch(InputEventKind.PointerReleased, start);
        Is(grid, 8, 2, new CellRange(8, 2, 1, 1));

        Touch(InputEventKind.PointerPressed, start);
        Touch(InputEventKind.PointerReleased, start);
        CollectionAssert.AreEqual(new[] { new CellPosition(8, 2) }, used, "The second tap uses the cell.");

        app.Advance(TimeSpan.FromSeconds(1));
        Touch(InputEventKind.PointerPressed, start);
        for (var i = 1; i <= 10; i++)
        {
            Touch(InputEventKind.PointerMoved, start - new SizeF64(0, 12 * i));
        }

        Touch(InputEventKind.PointerReleased, start - new SizeF64(0, 120));
        Is(grid, 8, 2, new CellRange(8, 2, 1, 1));
        Assert.IsGreaterThan(40, grid.ScrollPart.Offset.Y);

        void Touch(InputEventKind kind, PointF64 place) => app.Send(new InputEvent
        {
            Kind = kind,
            Position = place,
            PointerKind = PointerKind.Touch,
            PointerId = 7,
            Button = kind == InputEventKind.PointerMoved ? default : PointerButton.Left,
            HeldButtons = kind == InputEventKind.PointerReleased ? default : PointerButtons.Left,
        });
    }

    [TestMethod]
    public void AViewComesBack_WithItsSheet()
    {
        var (first, second) = (new Sheet(100_000, 500), new Sheet(50, 20));
        var grid = new CellGrid(first) { Frozen = new CellPanes(Rows: 1) };
        using var app = Show(grid);
        app.Run(() => grid.ScrollPart.Offset = new PointF64(1010, 70_007));
        app.Run(() =>
        {
            grid.Selection.Set(new CellRange(2920, 12, 3, 2), new CellPosition(2921, 13));
            grid.Selection.Add(CellRange.Columns(40, 2));
            grid.Selection.Add(new CellRange(5, 5, 1, 1));
        });
        var (offset, ranges, active) = (grid.ScrollPart.Offset, grid.Selection.Ranges.ToArray(), grid.Selection.Active);
        CellViewState? view = null;
        app.Run(() =>
        {
            view = grid.GetView();
            grid.Source = second;
        });
        Assert.AreEqual(default, grid.ScrollPart.Offset);
        Assert.IsTrue(grid.Selection.IsEmpty);

        // Who changes the sheet sees the place at once, and not the start of it before.
        app.Run(() =>
        {
            grid.Source = first;
            grid.SetView(view!);
            Assert.AreEqual(view!.First, grid.GetView().First);
        });
        Assert.AreEqual(offset, grid.ScrollPart.Offset);
        CollectionAssert.AreEquivalent(ranges, grid.Selection.Ranges.ToArray());
        Assert.AreEqual(active, grid.Selection.Active);
        app.PressKey(Key.Tab);
        app.PressKey(Key.Down, KeyModifiers.Shift);
        Assert.Contains(new CellRange(5, 5, 2, 1), grid.Selection.Ranges, "The keys go on from there.");

        // What is not there any more is left out.
        app.Run(() =>
        {
            grid.Source = second;
            grid.SetView(view!);
        });
        Is(grid, 5, 5, new CellRange(5, 5, 1, 1));
        Assert.AreEqual(new PointF64(offset.X, grid.ScrollPart.PeekMaxOffset().Y), grid.ScrollPart.Offset);
    }

    [TestMethod]
    public void WhoComesBackWithTab_SeesTheCell()
    {
        var grid = new CellGrid(new Sheet(1000, 40));
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 420, Content = new VStack(new Button("Before"), grid) });
        app.Run(() => grid.GoTo(new CellPosition(500, 20)));
        app.Run(() => grid.ScrollPart.Offset = default);
        Assert.IsNull(grid.GetBounds(new CellRange(500, 20, 1, 1)));
        app.Run(() => grid.Focus());
        Assert.AreEqual(default, grid.ScrollPart.Offset, "A program does not move what the user looks at.");
        app.PressKey(Key.Tab, KeyModifiers.Shift);
        app.PressKey(Key.Tab);
        Assert.IsTrue(grid.IsFocused);
        Assert.IsNotNull(grid.GetBounds(new CellRange(500, 20, 1, 1)));
        Is(grid, 500, 20, new CellRange(500, 20, 1, 1));
    }
}
