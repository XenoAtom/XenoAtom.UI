// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>Visuals that lie on the cells of a <see cref="CellGrid"/>.</summary>
[TestClass]
public sealed class CellPinTests
{
    private const double Row = 24;
    private const double Column = 80;

    private static CellGrid Create(CellPanes frozen = default) => new(new Places())
    {
        Width = 600, Height = 400, Frozen = frozen, ShowsColumnTitles = false, ShowsRowTitles = false,
    };

    private static Button Pin(CellGrid grid, CellRange range, string name = "Pin")
    {
        var button = new Button(name) { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        grid.Pins.Add(new CellPin(grid.Source, range, button));
        return button;
    }

    private static RectF64 Cells(CellRange range, double x = 0, double y = 0) => RectF64.FromSize((range.Column * Column) - x, (range.Row * Row) - y, range.ColumnCount * Column, range.RowCount * Row);

    private static RectF64 PlaceOf(CellGrid grid, Visual visual)
    {
        var (own, origin) = (visual.GetPositionInWindow(), grid.GetPositionInWindow());
        return RectF64.FromSize(own.X - origin.X, own.Y - origin.Y, visual.Size.Width, visual.Size.Height);
    }

    private static void Scroll(TestApplication app, CellGrid grid, double x, double y)
    {
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(x, y), Motion.None));
        app.FinishMotion();
    }

    [TestMethod]
    public void APin_LiesOnItsCells_AndIsScrolledWithThem()
    {
        var grid = Create();
        var range = new CellRange(4, 2, 6, 3);
        var pin = Pin(grid, range);
        using var app = TestApplication.Show(grid);
        Assert.AreEqual(Cells(range), PlaceOf(grid, pin));
        Scroll(app, grid, 50, 60);
        Assert.AreEqual(Cells(range, 50, 60), PlaceOf(grid, pin));
    }

    [TestMethod]
    public void APinFarAway_IsNotInTheWindow_AndComesBackAsItWas()
    {
        var grid = Create();
        var pin = Pin(grid, new CellRange(4, 2, 6, 3));
        var other = Pin(grid, new CellRange(900, 90, 2, 2), "Other");
        using var app = TestApplication.Show(grid);
        Assert.IsNull(other.Window);
        Scroll(app, grid, 7000, 21_500);
        Assert.IsNull(pin.Window);
        Assert.AreEqual(Cells(new CellRange(900, 90, 2, 2), 7000, 21_500), PlaceOf(grid, other));
        Scroll(app, grid, 0, 0);
        Assert.AreEqual(Cells(new CellRange(4, 2, 6, 3)), PlaceOf(grid, pin));

        // Who has the keyboard keeps it.
        app.Run(() => pin.Focus());
        Scroll(app, grid, 7000, 21_500);
        Assert.IsTrue(pin.IsFocused);
    }

    [TestMethod]
    public void APin_FollowsRowsAndColumns()
    {
        var grid = Create();
        var (rows, columns) = (grid.Source.Rows, grid.Source.Columns);
        var visual = Pin(grid, new CellRange(4, 2, 6, 3));
        using var app = TestApplication.Show(grid);
        app.Run(() =>
        {
            rows.Insert(1, 2);
            columns.SetSize(3, 1, 130);
        });
        Assert.AreEqual(new CellRange(6, 2, 6, 3), grid.Pins[0].Range);
        Assert.AreEqual(Cells(new CellRange(6, 2, 6, 3)) is var place ? RectF64.FromSize(place.Left, place.Top, place.Width + 50, place.Height) : default, PlaceOf(grid, visual));
        app.Run(() => rows.Hide(6, 2));
        Assert.AreEqual(4 * Row, PlaceOf(grid, visual).Height);

        // The titles of 996 rows are narrower than those of 1,002.
        app.Run(() => rows.Remove(6, 6));
        Assert.IsTrue(grid.Pins[0].Range.IsEmpty);
        Assert.IsNull(visual.Window);

        // The app takes it back.
        app.Run(() => grid.Pins[0].Range = new CellRange(1, 0, 2, 1));
        Assert.AreEqual(Cells(new CellRange(1, 0, 2, 1)), PlaceOf(grid, visual));
    }

    [TestMethod]
    public void APinOverTheEdgeOfFrozenRows_IsSeenAsAWhole_AndScrollsAboveThem()
    {
        var grid = Create(new CellPanes(Rows: 3, Columns: 1));
        var range = new CellRange(1, 2, 6, 2);
        var (pin, fixedPin) = (Pin(grid, range), Pin(grid, new CellRange(0, 0, 2, 1), "Fixed"));
        using var app = TestApplication.Show(grid);
        Assert.AreEqual(Cells(range), PlaceOf(grid, pin));
        Assert.AreSame(pin, FindAt(app, grid, range.Start));
        Scroll(app, grid, 0, 30);
        Assert.AreEqual(Cells(range, 0, 30), PlaceOf(grid, pin));
        Assert.AreEqual(Cells(new CellRange(0, 0, 2, 1)), PlaceOf(grid, fixedPin));
        Assert.AreSame(pin, FindAt(app, grid, new CellPosition(2, 2)));
    }

    [TestMethod]
    public void TheHand_TakesThePin_AndNotTheCellBelow()
    {
        var grid = Create();
        var count = 0;
        var pin = Pin(grid, new CellRange(4, 2, 6, 3));
        _ = pin.Click(() => count++);
        grid.Pins.Add(new CellPin(grid.Source, new CellRange(12, 0, 2, 2), new Plate(new TextBlock("Text"))));
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.Selection.Set(new CellPosition(0, 0)));
        ClickAt(app, grid, new CellPosition(5, 3));
        ClickAt(app, grid, new CellPosition(12, 1));
        Assert.AreEqual(1, count);
        Assert.AreEqual(new CellPosition(0, 0), grid.Selection.Active);
        ClickAt(app, grid, new CellPosition(14, 1));
        Assert.AreEqual(new CellPosition(14, 1), grid.Selection.Active);

        // The wheel goes on over it, and the arrows belong to who has the keyboard.
        app.Run(() => pin.Focus());
        app.PressKey(Key.Down);
        Assert.AreEqual(new CellPosition(14, 1), grid.Selection.Active);
        var at = grid.GetPositionInWindow();
        app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(at.X + 200, at.Y + 150), Scroll = new ScrollDelta(0, 2) });
        app.FinishMotion();
        Assert.AreNotEqual(0, grid.ScrollPart.Offset.Y);
    }

    [TestMethod]
    public void AnotherSheet_HasItsOwnPins()
    {
        var grid = Create();
        var first = grid.Source;
        var pin = Pin(grid, new CellRange(1, 1, 3, 3));
        using var app = TestApplication.Show(grid);
        app.Run(() => grid.Source = CellSource.Create(10, 10, static _ => ""));
        Assert.IsNull(pin.Window);
        app.Run(() => grid.Source = first);
        Assert.IsNotNull(pin.Window);
        app.Run(() => grid.Pins.Clear());
        Assert.IsNull(pin.Window);
    }

    [TestMethod]
    public void TheLastPin_IsAbove_AndTheOrderCanChange()
    {
        var grid = Create();
        var (a, b) = (Pin(grid, new CellRange(1, 1, 4, 3), "A"), Pin(grid, new CellRange(2, 2, 4, 3), "B"));
        using var app = TestApplication.Show(grid);
        var both = new CellPosition(3, 2);
        Assert.AreSame(b, FindAt(app, grid, both));
        app.Run(() =>
        {
            var pin = grid.Pins[0];
            grid.Pins.RemoveAt(0);
            grid.Pins.Add(pin);
        });
        Assert.AreSame(a, FindAt(app, grid, both));
        app.Run(() => grid.Pins.Move(1, 0));
        Assert.AreSame(b, FindAt(app, grid, both));
    }

    [TestMethod]
    public void FromRightToLeft_ItIsOnTheOtherSide()
    {
        var grid = Create();
        grid.FlowDirection = FlowDirection.RightToLeft;
        var range = new CellRange(4, 2, 6, 3);
        var pin = Pin(grid, range);
        using var app = TestApplication.Show(grid);
        Assert.AreEqual(grid.Size.Width - Cells(range).Right, PlaceOf(grid, pin).Left, .01);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ScrollingWithAPin_AllocatesNothing()
    {
        var grid = Create();
        _ = Pin(grid, new CellRange(4, 2, 6, 3));
        using var app = TestApplication.Show(grid);
        var at = grid.GetPositionInWindow();
        var step = 0;
        for (var i = 0; i < 5; i++)
        {
            app.Allocations(Step);
        }

        Assert.AreEqual(0, app.Allocations(Step));

        void Step()
        {
            app.Send(new InputEvent { Kind = InputEventKind.PointerScrolled, Position = new PointF64(at.X + 20, at.Y + 20), Scroll = new ScrollDelta(0, ++step % 20 < 10 ? 1 : -1) });
            app.Advance(TimeSpan.FromMilliseconds(16));
        }
    }

    private static PointF64 GetPoint(CellGrid grid, CellPosition cell)
    {
        var (origin, bounds) = (grid.GetPositionInWindow(), grid.GetBounds(new CellRange(cell))!.Value);
        return new PointF64(origin.X + bounds.Center.X, origin.Y + bounds.Center.Y);
    }

    private static Visual? FindAt(TestApplication app, CellGrid grid, CellPosition cell)
    {
        app.MovePointer(GetPoint(grid, cell));
        return app.FindAll<Button>().SingleOrDefault(static button => button.Visual.IsHovered)?.Visual;
    }

    private static void ClickAt(TestApplication app, CellGrid grid, CellPosition cell)
    {
        app.MovePointer(GetPoint(grid, cell));
        app.PointerDown();
        app.PointerUp();
    }

    private sealed class Places() : CellSource(new CellAxis(1000, Row), new CellAxis(100, Column))
    {
        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell));

        public override string GetText(CellPosition cell) => $"{cell.Row}/{cell.Column}";
    }
}
