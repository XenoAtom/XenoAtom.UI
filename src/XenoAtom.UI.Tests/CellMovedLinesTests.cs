// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Rows and columns of a <see cref="CellGrid"/> that somebody moves by their titles.</summary>
[TestClass]
public sealed class CellMovedLinesTests
{
    private const double Row = 24;
    private const double Column = 80;

    /// <summary>A sheet whose cells have names, which go with their rows and columns.</summary>
    private sealed class Names : CellSource
    {
        private readonly List<int> _rows = [.. Enumerable.Range(0, 40)];
        private readonly List<int> _columns = [.. Enumerable.Range(0, 12)];

        public Names() : base(new CellAxis(40, Row), new CellAxis(12, Column)) => Merges = new CellMerges(Rows, Columns);

        public override CellMerges Merges { get; }

        public string? Error { get; set; }

        public bool IsLocked { get; set; }

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

        public override string GetText(CellPosition cell) => $"{_rows[cell.Row]}.{_columns[cell.Column]}";

        public override bool CanWrite(CellPosition cell) => true;

        public override string? SetText(CellPosition cell, string text) => null;

        public override bool CanMoveLines(CellAxis axis) => !IsLocked;

        public override string? MoveLines(CellAxis axis, int first, int count, int newIndex)
        {
            if (Error is not null)
            {
                return Error;
            }

            var lines = ReferenceEquals(axis, Rows) ? _rows : _columns;
            var moved = lines.GetRange(first, count);
            lines.RemoveRange(first, count);
            lines.InsertRange(newIndex, moved);
            axis.Move(first, count, newIndex);
            Invalidate();
            return null;
        }
    }

    private static (TestApplication App, CellGrid Grid, Names Source) Open(Action<CellGrid>? change = null)
    {
        var source = new Names();
        var grid = new CellGrid(source) { Width = 700, Height = 400 };
        change?.Invoke(grid);
        return (TestApplication.Show(grid), grid, source);
    }

    private static PointF64 TitleOf(CellGrid grid, int line, bool isRow, double part = .5)
    {
        var place = grid.GetBounds(new CellRange(isRow ? line : 0, isRow ? 0 : line, 1, 1))!.Value;
        var origin = grid.GetPositionInWindow();
        return isRow ? new PointF64(origin.X + 12, origin.Y + place.Top + (place.Height * part)) : new PointF64(origin.X + place.Left + (place.Width * part), origin.Y + 12);
    }

    private static void Drag(TestApplication app, PointF64 from, PointF64 to, bool ends = true)
    {
        app.MovePointer(from);
        app.PointerDown();
        app.MovePointer(new PointF64((from.X + to.X) / 2, (from.Y + to.Y) / 2));
        app.MovePointer(to);
        if (ends)
        {
            app.PointerUp();
        }
    }

    [TestMethod]
    public void SelectedColumns_AreDraggedByTheirTitles()
    {
        var (app, grid, source) = Open();
        using var _ = app;

        // At first a drag selects.
        Drag(app, TitleOf(grid, 1, isRow: false), TitleOf(grid, 2, isRow: false));
        Assert.AreEqual(CellRange.Columns(1, 2), grid.Selection.Ranges.Single());

        Drag(app, TitleOf(grid, 2, isRow: false), TitleOf(grid, 4, isRow: false, .8), ends: false);
        Assert.AreEqual((false, 5), grid.HandLine);
        app.PointerUp();
        Assert.IsNull(grid.HandLine);
        Assert.AreEqual("0.0 0.3 0.4 0.1 0.2 0.5", string.Join(' ', Enumerable.Range(0, 6).Select(column => source.GetText(new CellPosition(0, column)))));
        Assert.AreEqual(CellRange.Columns(3, 2), grid.Selection.Ranges.Single());

        // Back before the first one.
        Drag(app, TitleOf(grid, 3, isRow: false), TitleOf(grid, 0, isRow: false, .2));
        Assert.AreEqual("0.1 0.2 0.0 0.3", string.Join(' ', Enumerable.Range(0, 4).Select(column => source.GetText(new CellPosition(0, column)))));
    }

    [TestMethod]
    public void SelectedRows_AreDraggedByTheirTitles_AndAClickSelectsOne()
    {
        var (app, grid, source) = Open();
        using var _ = app;
        app.Run(() => grid.Selection.Set(CellRange.Rows(2, 3)));
        Drag(app, TitleOf(grid, 3, isRow: true), TitleOf(grid, 8, isRow: true, .2));
        Assert.AreEqual("5.0 6.0 7.0 2.0 3.0 4.0 8.0", string.Join(' ', Enumerable.Range(2, 7).Select(row => source.GetText(new CellPosition(row, 0)))));
        Assert.AreEqual(CellRange.Rows(5, 3), grid.Selection.Ranges.Single());

        // Not far enough to another place.
        Drag(app, TitleOf(grid, 6, isRow: true), TitleOf(grid, 7, isRow: true));
        Assert.AreEqual(CellRange.Rows(5, 3), grid.Selection.Ranges.Single());
        app.MovePointer(TitleOf(grid, 6, isRow: true));
        app.PointerDown();
        app.PointerUp();
        Assert.AreEqual(CellRange.Rows(6, 1), grid.Selection.Ranges.Single());
    }

    [TestMethod]
    public void EscapeAndALostPointer_LeaveThemWhereTheyAre()
    {
        var (app, grid, source) = Open();
        using var _ = app;
        app.Run(() => grid.Selection.Set(CellRange.Rows(2, 1)));
        Drag(app, TitleOf(grid, 2, isRow: true), TitleOf(grid, 8, isRow: true), ends: false);
        Assert.IsNotNull(grid.HandLine);
        app.Run(() => grid.IsVisible = false);
        app.PointerUp();
        app.Run(() => grid.IsVisible = true);
        Assert.IsNull(grid.HandLine);
        Assert.AreEqual("2.0", source.GetText(new CellPosition(2, 0)));
    }

    [TestMethod]
    public void WhatCannotMove_SaysWhy_OrSelects()
    {
        var (app, grid, source) = Open();
        using var _ = app;
        var messages = new List<string>();
        grid.Refused += (_, e) => messages.Add(e.Message);
        app.Run(() => grid.Selection.Set(CellRange.Columns(0, 1)));

        source.Error = "The sheet is closed.";
        Drag(app, TitleOf(grid, 0, isRow: false), TitleOf(grid, 3, isRow: false, .8));
        Assert.AreEqual("The sheet is closed.", messages.Single());
        source.Error = null;

        // Merged cells stay in one piece: nothing goes between them, and no part of them goes.
        app.Run(() => source.Merges.Add(new CellRange(5, 2, 1, 3)));
        Drag(app, TitleOf(grid, 0, isRow: false), TitleOf(grid, 3, isRow: false, .8), ends: false);
        Assert.IsNull(grid.HandLine);
        app.PointerUp();
        app.Run(() => Assert.IsFalse(grid.MoveLines(source.Columns, 3, 1, 0)));
        Assert.AreEqual(2, messages.Count);
        app.Run(() => Assert.IsTrue(grid.MoveLines(source.Columns, 2, 3, 0)));
        Assert.AreEqual(new CellRange(5, 0, 1, 3), source.Merges.Single());

        source.IsLocked = true;
        app.Run(() => grid.Selection.Set(CellRange.Columns(0, 1)));
        Drag(app, TitleOf(grid, 0, isRow: false), TitleOf(grid, 2, isRow: false));
        Assert.AreEqual(CellRange.Columns(0, 3), grid.Selection.Ranges.Single());
        app.Run(() => Assert.IsFalse(grid.MoveLines(source.Columns, 0, 1, 5)));
        Assert.ThrowsExactly<ArgumentException>(() => app.Run(() => grid.MoveLines(new CellAxis(3, 3), 0, 1, 2)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => app.Run(() => grid.MoveLines(source.Columns, 0, 1, 12)));
    }

    [TestMethod]
    public void MarksAndPins_StayInOnePiece()
    {
        var (app, grid, source) = Open();
        using var _ = app;
        var mark = new CellMark(source, new CellRange(2, 1, 4, 2), ThemeColor.Accent);
        grid.Marks.Add(mark);
        app.Run(() => Assert.IsTrue(grid.MoveLines(source.Rows, 3, 1, 0)));
        Assert.AreEqual(new CellRange(3, 1, 3, 2), mark.Range);
        app.Run(() => Assert.IsTrue(grid.MoveLines(source.Rows, 20, 2, 4)));
        Assert.AreEqual(new CellRange(3, 1, 5, 2), mark.Range);
        app.Run(() => Assert.IsTrue(grid.MoveLines(source.Rows, 2, 7, 10)));
        Assert.AreEqual(new CellRange(11, 1, 5, 2), mark.Range);
    }

    [TestMethod]
    public void TwoGridsOfOneSheet_BothFollow_AlsoBackAndWhenItIsRefused()
    {
        var source = new Names();
        var (first, second) = (new CellGrid(source) { Width = 400, Height = 300 }, new CellGrid(source) { Width = 400, Height = 300 });
        using var app = TestApplication.Show(new HStack(first, second));
        app.Run(() =>
        {
            source.Merges.Add(new CellRange(12, 1, 2, 2));
            first.Selection.Set(CellRange.Rows(3, 2));
            second.Selection.Set(new CellRange(30, 2, 4, 1));
            second.ScrollTo(new CellRange(30, 2, 4, 1));
        });
        app.FinishMotion();
        var seen = second.GetBounds(new CellRange(30, 2, 1, 1));
        CellAxisPart part = null!;
        app.Run(() => part = source.Rows.Remove(11, 2));
        app.FinishMotion();
        Assert.AreEqual(new CellRange(28, 2, 4, 1), second.Selection.Ranges.Single());
        Assert.AreEqual(seen, second.GetBounds(new CellRange(28, 2, 1, 1)));
        Assert.AreEqual(CellRange.Rows(3, 2), first.Selection.Ranges.Single());
        app.Run(() => source.Rows.Insert(11, part));
        app.FinishMotion();
        Assert.AreEqual(seen, second.GetBounds(new CellRange(30, 2, 1, 1)));

        app.Run(() => Assert.IsTrue(first.MoveLines(source.Rows, 3, 2, 31)));
        Assert.AreEqual(CellRange.Rows(31, 2), first.Selection.Ranges.Single());
        source.Error = "No.";
        app.Run(() => Assert.IsFalse(first.MoveLines(source.Rows, 31, 2, 3)));
        Assert.AreEqual(CellRange.Rows(31, 2), first.Selection.Ranges.Single());
        source.Error = null;
        app.Run(() => Assert.IsTrue(second.MoveLines(source.Rows, 31, 2, 3)));
        app.FinishMotion();
        Assert.AreEqual(CellRange.Rows(3, 2), first.Selection.Ranges.Single());
        Assert.IsTrue(second.Selection.Ranges.Sum(static range => range.RowCount) == 4);
    }

    [TestMethod]
    public void InTheOtherDirection_TheHandFindsTheSamePlaces()
    {
        var (app, grid, source) = Open(static grid => grid.FlowDirection = FlowDirection.RightToLeft);
        using var _ = app;
        app.Run(() => grid.Selection.Set(CellRange.Columns(0, 1)));
        Drag(app, TitleOf(grid, 0, isRow: false), TitleOf(grid, 2, isRow: false, .2));
        Assert.AreEqual("0.1 0.2 0.0", string.Join(' ', Enumerable.Range(0, 3).Select(column => source.GetText(new CellPosition(0, column)))));
    }

    [TestMethod]
    public void TheLine_LooksRight()
    {
        var (app, grid, _) = Open(static grid => grid.Frozen = new CellPanes(Rows: 1, Columns: 1));
        using var _1 = app;
        app.Run(() => grid.Selection.Set(CellRange.Columns(1, 2)));
        Drag(app, TitleOf(grid, 1, isRow: false), TitleOf(grid, 4, isRow: false, .9), ends: false);
        app.FinishMotion();
        app.Verify();
    }
}
