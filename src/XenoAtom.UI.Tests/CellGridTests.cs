// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a <see cref="CellGrid"/> shows, where it is, and how it is scrolled.</summary>
[TestClass]
public sealed class CellGridTests
{
    /// <summary>A sheet whose cells say where they are, with some that have a style.</summary>
    internal sealed class Sheet : CellSource
    {
        private readonly Dictionary<CellPosition, (string Text, CellTextStyle Style, ThemeColor? Fill)> _cells = [];
        private readonly CellMerges _merges;

        public Sheet(int rows, int columns, bool isEmpty = false) : base(new CellAxis(rows, 24), new CellAxis(columns, 88))
        {
            IsSheetEmpty = isEmpty;
            _merges = new CellMerges(Rows, Columns);
        }

        public bool IsSheetEmpty { get; }

        public bool IsLocked { get; set; }

        /// <summary>The cells that have been asked for a picture.</summary>
        public List<CellPosition> Shown { get; } = [];

        public override CellMerges Merges => _merges;

        public void Merge(CellRange range) => _merges.Add(range);

        public bool Touches(CellRange range) => _merges.Touches(range);

        public void Set(int row, int column, string text, CellTextStyle style = default, ThemeColor? fill = null)
        {
            _cells[new(row, column)] = (text, style, fill);
            Invalidate(new CellPosition(row, column));
        }

        public override void Show(CellPosition cell, in CellWriter writer)
        {
            Shown.Add(cell);
            if (_cells.TryGetValue(cell, out var found))
            {
                if (found.Fill is { } color)
                {
                    writer.Fill(color);
                }

                writer.Text(found.Text, found.Style);
            }
            else if (!IsSheetEmpty)
            {
                writer.Text(GetText(cell));
            }
        }

        public override string GetText(CellPosition cell)
            => _cells.TryGetValue(cell, out var found) ? found.Text : IsSheetEmpty ? "" : string.Create(CultureInfo.InvariantCulture, $"{cell.Row}:{cell.Column}");

        public override bool ResizeLines(CellAxis axis, int first, int count, double size) => !IsLocked && base.ResizeLines(axis, first, count, size);
    }

    private static TestApplication Show(CellGrid grid, double width = 700, double height = 420, FlowDirection flow = FlowDirection.LeftToRight)
        => new(() => new Window("Test") { Width = width, Height = height, Content = grid, FlowDirection = flow }, new TestOptions { Culture = CultureInfo.InvariantCulture });

    internal static Sheet CreateBudget()
    {
        var number = new CellTextStyle { Kind = TextKind.Numeric, Align = TextAlign.End, Long = LongText.Hashes };
        var sheet = new Sheet(1_000_000, 1000, isEmpty: true);
        sheet.Set(0, 0, "Household budget 2027, with what each month has really cost", new() { Kind = TextKind.Title, Long = LongText.OverEmpty });
        sheet.Rows.SetSize(0, 1, 34);
        sheet.Merge(new CellRange(1, 1, 1, 3));
        sheet.Set(1, 1, "First quarter", new() { Weight = 600, Align = TextAlign.Center }, ThemeColor.AccentSoft);
        string[] names = ["Rent", "Food", "Power and water", "A name that is much too long for it", "Travel"];
        for (var i = 0; i < names.Length; i++)
        {
            sheet.Set(i + 2, 0, names[i], new() { Long = i == 3 ? LongText.Cut : LongText.OverEmpty });
            for (var month = 1; month < 4; month++)
            {
                var value = (i + 2) * month * 317.25;
                sheet.Set(i + 2, month, value.ToString("N2", CultureInfo.InvariantCulture), number, value > 5000 ? ThemeColor.FaultSoft : null);
            }
        }

        sheet.Set(7, 0, "Total", new() { Weight = 700 });
        sheet.Set(7, 1, "1,234,567,890.12", number);
        sheet.Set(7, 2, "Goes to the left over nothing", new() { Align = TextAlign.End, Long = LongText.OverEmpty });
        sheet.Rows.SetSize(8, 1, 60);
        sheet.Set(8, 1, "A note with several lines that are wrapped", new() { Long = LongText.Wrap, Place = CellTextPlace.Top });
        sheet.Set(8, 2, "Below", new() { Place = CellTextPlace.Bottom, Color = ThemeColor.Accent });
        sheet.Set(9, 3, "In the middle of its cell, over both sides", new() { Align = TextAlign.Center, Long = LongText.OverEmpty });
        sheet.Columns.SetSize(0, 1, 120);
        return sheet;
    }

    internal static CellGrid FindGrid(TestApplication app)
    {
        var found = app.Window.Content;
        while (found is not CellGrid)
        {
            found = found!.Children[0];
        }

        return (CellGrid)found;
    }

    [TestMethod]
    public void Sheet_LooksLikeTimbre() => StateSheet.Capture(static () => new CellGrid(CreateBudget()) { Width = 620, Height = 330 }, new StateSheetOptions
    {
        Skins = [Skin.Default, new DraftSkin()],
        Densities = [Density.Regular],
        States =
        [
            ControlState.Normal,
            new("Frozen and scrolled", static (app, _) => app.Run(() =>
            {
                var grid = FindGrid(app);
                grid.Frozen = new CellPanes(2, 1, 1, 1);
                grid.ScrollTo(new CellRange(new CellPosition(14, 5)));
            })),
            new("From right to left", static (app, _) => app.Window.FlowDirection = FlowDirection.RightToLeft),
            new("Without titles and lines", static (app, _) => app.Run(() => (FindGrid(app)).ShowsLines(false).ShowsRowTitles(false).ShowsColumnTitles(false))),
        ],
    }).Verify();

    [TestMethod]
    [DataRow(TextAlign.Start, FlowDirection.LeftToRight)]
    [DataRow(TextAlign.Center, FlowDirection.LeftToRight)]
    [DataRow(TextAlign.End, FlowDirection.LeftToRight)]
    [DataRow(TextAlign.Start, FlowDirection.RightToLeft)]
    [DataRow(TextAlign.Center, FlowDirection.RightToLeft)]
    [DataRow(TextAlign.End, FlowDirection.RightToLeft)]
    public void AWrappedText_IsWhereOneLineIs(TextAlign align, FlowDirection flow)
    {
        var sheet = new Sheet(2, 2, isEmpty: true);
        sheet.Columns.DefaultSize = 100;
        sheet.Rows.DefaultSize = 60;
        sheet.Set(0, 0, "HHHHH", new() { Align = align });
        sheet.Set(1, 0, "HHHHH HHHHH HHHHH", new() { Align = align, Long = LongText.Wrap });
        var grid = new CellGrid(sheet) { ShowsLines = false };
        using var app = Show(grid, flow: flow);
        var (one, all) = (FindInk(0), FindInk(1));
        Assert.AreEqual(one, all);

        // The first and the last column of pixels with a letter.
        (int, int) FindInk(int row)
        {
            var picture = app.Capture(grid.GetBounds(new CellRange(new CellPosition(row, 0)))!.Value);
            var pixels = picture.Pixels;
            var (first, last) = (int.MaxValue, -1);
            for (var i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] != pixels[i % 4])
                {
                    var x = i / 4 % picture.Width;
                    (first, last) = (Math.Min(first, x), Math.Max(last, x));
                }
            }

            return (first, last);
        }
    }

    [TestMethod]
    public void KeepsItsContract() => ControlContract.Verify(static () => new CellGrid(new Sheet(100, 20)) { Name = "Sheet" });

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void APlace_IsTheOneOfItsCell(FlowDirection flow)
    {
        var sheet = new Sheet(1_000_000, 1000);
        sheet.Rows.SetSize(3, 2, 51);
        sheet.Columns.Hide(4, 2);
        var grid = new CellGrid(sheet) { Frozen = new CellPanes(1, 1, 1, 1) };
        using var app = Show(grid, flow: flow);
        foreach (var cell in new CellPosition[] { new(0, 0), new(5, 3), new(0, 7), new(4, 0), new(999_999, 999), new(700_000, 500), new(999_998, 2), new(12, 998) })
        {
            app.Run(() => grid.ScrollTo(new CellRange(cell)));
            var bounds = grid.GetBounds(new CellRange(cell));
            Assert.IsNotNull(bounds, $"{cell}");
            var hit = grid.HitTest(bounds.Value.Center);
            Assert.AreEqual(new CellHit(CellArea.Cells, cell), hit, $"{cell}");
            Assert.IsTrue(grid.VisibleRanges.Any(range => range.Contains(cell)), $"{cell}");
            Assert.IsGreaterThanOrEqualTo(0, bounds.Value.Left);
            Assert.IsLessThanOrEqualTo(app.Window.Size.Width, bounds.Value.Right);
        }

        Assert.AreEqual(new SizeF64(88, 51), grid.GetBounds(new CellRange(3, 0, 1, 1)) is null ? new SizeF64(88, 51) : default, "It is scrolled away.");
        Assert.IsNull(grid.GetBounds(new CellRange(3, 4, 1, 2)), "These columns are hidden.");
        Assert.AreEqual(CellArea.Corner, grid.HitTest(new PointF64(flow == FlowDirection.LeftToRight ? 5 : 695, 5)).Area);
        Assert.AreEqual(CellArea.ColumnTitles, grid.HitTest(new PointF64(350, 5)).Area);
        Assert.AreEqual(CellArea.RowTitles, grid.HitTest(new PointF64(flow == FlowDirection.LeftToRight ? 5 : 695, 200)).Area);
        Assert.AreEqual(CellArea.None, grid.HitTest(new PointF64(-5, 5)).Area);
    }

    [TestMethod]
    public void VisibleRanges_AreOneForEachPart()
    {
        var grid = new CellGrid(new Sheet(1_000_000, 1000)) { Frozen = new CellPanes(Rows: 1) };
        using var app = Show(grid);
        app.Run(() => grid.ScrollTo(new CellRange(500_000, 0, 1, 1)));
        var ranges = grid.VisibleRanges;
        Assert.HasCount(2, ranges);
        Assert.AreEqual((0, 1), (ranges[0].Row, ranges[0].RowCount));
        Assert.IsTrue(ranges[1].Contains(new CellPosition(500_000, 0)));
        Assert.IsLessThan(25, ranges[1].RowCount);
    }

    [TestMethod]
    public void AChange_DrawsOnlyTheCellsAround()
    {
        var sheet = new Sheet(1_000_000, 1000);
        using var app = Show(new CellGrid(sheet));
        // What is beside the view is drawn in the first frames after it.
        app.Advance(TimeSpan.FromSeconds(1));
        sheet.Shown.Clear();
        app.Run(() => sheet.Set(3, 2, "Changed"));
        Assert.Contains(new CellPosition(3, 2), sheet.Shown);
        Assert.IsLessThanOrEqualTo(CellBlock.Size * CellBlock.Size, sheet.Shown.Count);

        sheet.Shown.Clear();
        app.Run(() => sheet.Set(900_000, 2, "Nobody sees it"));
        app.Run(() => sheet.Rows.SetSize(900_000, 1, 80));
        Assert.IsEmpty(sheet.Shown);
    }

    [TestMethod]
    public void RowsThatComeBeforeTheView_MoveNothing()
    {
        var sheet = new Sheet(500_000, 20);
        var grid = new CellGrid(sheet);
        using var app = Show(grid);
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(100, 24_007), Motion.None));
        var row = grid.HitTest(new PointF64(200, 200)).Cell.Row;
        var before = grid.GetBounds(new CellRange(row, 3, 1, 1));
        app.Run(() => sheet.Rows.Insert(10, 5));
        Assert.AreEqual(before, grid.GetBounds(new CellRange(row + 5, 3, 1, 1)));
        app.Run(() => sheet.Rows.SetSize(0, 3, 90));
        Assert.AreEqual(before, grid.GetBounds(new CellRange(row + 5, 3, 1, 1)));
        app.Run(() => sheet.Rows.Remove(0, 15));
        Assert.AreEqual(before, grid.GetBounds(new CellRange(row - 10, 3, 1, 1)));
        app.Run(() => sheet.Columns.Hide(0, 1));
        Assert.AreEqual(before!.Value.Top, grid.GetBounds(new CellRange(row - 10, 3, 1, 1))!.Value.Top);

        // At the start somebody sees what comes.
        app.Run(() => grid.ScrollPart.ScrollTo(default, Motion.None));
        app.Run(() => sheet.Rows.Insert(0, 1));
        Assert.AreEqual(0, grid.HitTest(new PointF64(200, 30)).Cell.Row);
    }

    [TestMethod]
    public void AnotherSource_BeginsAtItsStart()
    {
        var grid = new CellGrid(new Sheet(100_000, 200));
        using var app = Show(grid);
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(900, 9000), Motion.None));
        app.Run(() => grid.Source = new Sheet(50, 4));
        Assert.AreEqual(default, grid.ScrollPart.Offset);
        Assert.AreEqual(new CellPosition(0, 0), grid.HitTest(new PointF64(100, 30)).Cell);
        Assert.AreEqual(50 * 24 + 24, grid.ScrollPart.Extent.Height);

        // One that the app scrolls at the same time goes there.
        app.Run(() =>
        {
            grid.Source = new Sheet(100_000, 200);
            grid.ScrollTo(new CellRange(5000, 100, 1, 1));
        });
        Assert.IsNotNull(grid.GetBounds(new CellRange(5000, 100, 1, 1)));
    }

    [TestMethod]
    [DataRow(FlowDirection.LeftToRight)]
    [DataRow(FlowDirection.RightToLeft)]
    public void TheEndOfATitle_MakesAColumnWider(FlowDirection flow)
    {
        var sheet = new Sheet(100, 20);
        var grid = new CellGrid(sheet);
        using var app = Show(grid, flow: flow);
        var way = flow == FlowDirection.LeftToRight ? 1 : -1;
        var place = grid.GetBounds(CellRange.Columns(1, 1))!.Value;
        var seam = new PointF64((way > 0 ? place.Right : place.Left) - way, 10);
        app.MovePointer(seam);
        Assert.AreEqual(CursorShape.ResizeHorizontal, app.Cursor);
        app.PointerDown();
        app.MovePointer(seam + new SizeF64(30 * way, 0));
        Assert.AreEqual(118, grid.GetBounds(new CellRange(0, 1, 1, 1))!.Value.Width, "It follows the hand.");
        Assert.AreEqual(88, sheet.Columns.GetSize(1), "The document hears of it at the end.");
        app.PointerUp();
        Assert.AreEqual(118, sheet.Columns.GetSize(1));

        // A sheet that is locked keeps its sizes.
        sheet.IsLocked = true;
        seam += new SizeF64(30 * way, 0);
        app.MovePointer(seam);
        app.PointerDown();
        app.MovePointer(seam + new SizeF64(50 * way, 0));
        app.PointerUp();
        Assert.AreEqual(118, sheet.Columns.GetSize(1));
        Assert.AreEqual(118, grid.GetBounds(new CellRange(0, 1, 1, 1))!.Value.Width);

        // Rows too, and nobody loses one.
        sheet.IsLocked = false;
        var below = grid.GetBounds(new CellRange(4, 0, 1, 1))!.Value.Bottom - 1;
        app.MovePointer(new PointF64(way > 0 ? 10 : 690, below));
        Assert.AreEqual(CursorShape.ResizeVertical, app.Cursor);
        app.PointerDown();
        app.MovePointer(new PointF64(way > 0 ? 10 : 690, below - 200));
        app.PointerUp();
        Assert.AreEqual(8, sheet.Rows.GetSize(4));
    }

    [TestMethod]
    public void Fit_GivesTheSizeOfTheContent()
    {
        var sheet = new Sheet(1_000_000, 20, isEmpty: true);
        sheet.Set(3, 1, "A text that is a good bit longer than the column");
        sheet.Set(900_000, 1, string.Concat(Enumerable.Repeat("Nobody waits for this one. ", 20)));
        sheet.Set(5, 2, "A text with several lines, because it is wrapped", new() { Long = LongText.Wrap });
        var grid = new CellGrid(sheet);
        using var app = Show(grid);
        app.Run(() => grid.Fit(sheet.Columns, 1, 1));
        Assert.IsGreaterThan(250, sheet.Columns.GetSize(1));
        Assert.IsLessThan(450, sheet.Columns.GetSize(1));
        app.Run(() => grid.Fit(sheet.Rows, 5, 1));
        Assert.IsGreaterThan(60, sheet.Rows.GetSize(5));
        app.Run(() => grid.Fit(sheet.Columns, 3, 1));
        Assert.IsLessThan(40, sheet.Columns.GetSize(3), "Only its title is there.");
        Assert.ThrowsExactly<ArgumentException>(() => app.Run(() => grid.Fit(new CellAxis(5, 20), 0, 1)));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    public void WhatChanges_LooksLikeANewGrid(int seed)
    {
        // Each step keeps what has not changed. A grid that has seen nothing before shows the same.
        var random = new Random(seed);
        var sheet = new Sheet(400, 120, isEmpty: true);
        var grid = new CellGrid(sheet);
        var frame = new PartFrame();
        grid.Width = frame.Width = 520;
        using var app = new TestApplication(() => new Window("Test") { Width = 1040, Height = 360, Content = new HStack(grid, frame) }, new TestOptions { Culture = CultureInfo.InvariantCulture });
        for (var step = 0; step < 60; step++)
        {
            var said = "";
            app.Run(() => said = Change(random, sheet, grid));
            app.FinishMotion();
            var other = new CellGrid(sheet) { Frozen = grid.Frozen, ShowsLines = grid.ShowsLines };
            app.Run(() =>
            {
                frame.Content = other;
                other.ScrollPart.ScrollTo(grid.ScrollPart.Offset, Motion.None);
            });
            var actual = app.Capture(RectF64.FromSize(0, 0, 520, 360));
            var expected = app.Capture(RectF64.FromSize(520, 0, 520, 360));
            if (!expected.Pixels.SequenceEqual(actual.Pixels))
            {
                Assert.Fail($"Step {step}: {said}");
            }
        }
    }

    private static string Change(Random random, Sheet sheet, CellGrid grid)
    {
        var (seenRow, seenColumn) = (grid.VisibleRanges[^1].Row, grid.VisibleRanges[^1].Column);
        var row = Math.Min(seenRow + random.Next(14), sheet.Rows.Count - 6);
        var column = Math.Min(seenColumn + random.Next(6), sheet.Columns.Count - 6);
        var (axis, line) = random.Next(2) == 0 ? (sheet.Rows, row) : (sheet.Columns, column);
        switch (random.Next(14))
        {
            case 0:
                axis.Insert(line, random.Next(1, 4));
                return $"Insert at {line}";
            case 1 when axis.Count > 60:
                axis.Remove(line, random.Next(1, 4));
                return $"Remove at {line}";
            case 2:
                axis.SetSize(line, random.Next(1, 4), random.Next(10, 130));
                return $"Size at {line}";
            case 3:
                axis.Hide(line, random.Next(1, 3));
                return $"Hide at {line}";
            case 4:
                axis.Show(0, axis.Count);
                return "Show all";
            case 5:
                var range = new CellRange(row, column, random.Next(1, 5), random.Next(2, 5));
                if (!sheet.Touches(range))
                {
                    sheet.Merge(range);
                }

                return $"Merge {range}";
            case 6:
                grid.Frozen = new CellPanes(random.Next(3), random.Next(3), random.Next(2), random.Next(2));
                return $"{grid.Frozen}";
            case 7 or 8:
                grid.ScrollPart.ScrollTo(new PointF64(random.Next(4000), random.Next(5000)), Motion.None);
                return $"Scroll to {grid.ScrollPart.Offset}";
            case 9:
                grid.ScrollPart.ScrollBy(random.Next(-90, 90), random.Next(-90, 90), Motion.None);
                return $"Scroll by a bit to {grid.ScrollPart.Offset}";
            default:
                var long_ = (LongText)random.Next(4);
                var text = string.Concat(Enumerable.Repeat("Word ", random.Next(0, 12)));
                sheet.Set(row, column, text, new CellTextStyle { Long = long_, Align = (TextAlign)random.Next(3), Weight = random.Next(2) * 700 }, random.Next(4) == 0 ? ThemeColor.OkSoft : null);
                return $"Write {text.Length} characters at {row}, {column}, {long_}";
        }
    }
}

/// <summary>What the frames of a <see cref="CellGrid"/> cost.</summary>
[TestClass]
[DoNotParallelize]
public sealed class CellGridFrameTests
{
    [TestMethod]
    [DataRow(0, 3, DisplayName = "Up and down")]
    [DataRow(3, 0, DisplayName = "To the side")]
    [DataRow(3, 3, DisplayName = "In both directions")]
    public void Scroll_AllocatesNothing(int x, int y)
    {
        var text = new string('7', 5);
        var grid = new CellGrid(CellSource.Create(1_000_000, 1000, _ => text)) { Frozen = new CellPanes(1, 1) };
        using var app = new TestApplication(() => new Window("Test") { Width = 700, Height = 600, Content = grid }, new TestOptions { Threads = TestThreads.Two, Culture = CultureInfo.InvariantCulture });
        var step = 0;
        for (var i = 0; i < 160; i++)
        {
            Scroll();
        }

        app.Resize(new SizeF64(1000, 800));
        app.Resize(new SizeF64(700, 600));
        app.Allocations(Scroll);
        var bytes = app.AllocationsByThread(Scroll);
        Assert.AreEqual((0, 0), (bytes.UIThread, bytes.WindowThread));

        void Scroll()
        {
            var sign = ++step % 40 < 20 ? 1 : -1;
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(300, 300), Scroll = new ScrollDelta(x * sign, y * sign) });
            app.FinishMotion();
        }
    }
}
