// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;

namespace XenoAtom.UI.Tests;

/// <summary>What a <see cref="CellGrid"/> says when somebody has written in a cell.</summary>
[TestClass]
public sealed class CellEditEndTests
{
    private static (TestApplication App, CellGrid Grid, CellEditingTests.Notes Notes, List<(CellPosition?, bool, CellPosition?)> Ends) Open()
    {
        var notes = new CellEditingTests.Notes(20, 6);
        var grid = new CellGrid(notes);
        var ends = new List<(CellPosition?, bool, CellPosition?)>();
        grid.EditEnded += (_, e) =>
        {
            Assert.IsFalse(grid.IsEditing);
            ends.Add((e.Cell?.Cell, e.IsKept, grid.Selection.Active));
        };
        var app = TestApplication.Show(grid);
        app.Run(() => grid.Focus());
        return (app, grid, notes, ends);
    }

    [TestMethod]
    public void TheEndOfAnEdit_IsSaid_BeforeTheSelectionGoesOn()
    {
        var (app, grid, notes, ends) = Open();
        using var _ = app;
        app.Type("one");
        Assert.IsEmpty(ends);
        app.PressKey(Key.Enter);
        Assert.AreEqual((new CellPosition(0, 0), true, new CellPosition(0, 0)), ends.Single());
        Assert.AreEqual(new CellPosition(1, 0), grid.Selection.Active);

        app.Type("two");
        app.PressKey(Key.Escape);
        Assert.AreEqual((new CellPosition(1, 0), false, new CellPosition(1, 0)), ends[1]);
        Assert.AreEqual("", notes[1, 0]);
    }

    [TestMethod]
    public void AValueThatIsRefused_EndsNothing()
    {
        var (app, grid, _, ends) = Open();
        using var _ = app;
        app.Type("wrong");
        app.PressKey(Key.Enter);
        Assert.IsTrue(grid.IsEditing);
        Assert.IsEmpty(ends);
        app.PressKey(Key.Escape);
        Assert.IsFalse(ends.Single().Item2);
    }

    [TestMethod]
    public void AnApp_ShowsTheSheetOfTheCellAgain_AndTheSelectionGoesOnThere()
    {
        var (app, grid, notes, _) = Open();
        using var _ = app;
        var other = new CellEditingTests.Notes(20, 6);
        grid.EditEnded += (_, e) =>
        {
            grid.Source = e.Cell!.Value.Source;
            grid.Selection.Set(new CellRange(e.Cell.Value.Cell));
        };
        app.Run(() => grid.Selection.Set(new CellRange(4, 2, 1, 1)));
        app.Type("one");
        app.Run(() => grid.Source = other);
        Assert.IsTrue(grid.IsEditing);
        app.PressKey(Key.Enter);
        Assert.AreSame(notes, grid.Source);
        Assert.AreEqual("one", notes[4, 2]);
        Assert.AreEqual("", other[4, 2]);
        Assert.AreEqual(new CellPosition(5, 2), grid.Selection.Active);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheLineAtTheColumnsThatStay_GoesNotThroughATextAboveIt(bool isRightToLeft)
    {
        var texts = new LongTexts();
        var grid = new CellGrid(texts) { Frozen = new CellPanes(Columns: 1), FlowDirection = isRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        using var app = TestApplication.Show(grid);
        var picture = app.Capture().ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        var line = Look(0);
        Assert.AreEqual(line, Look(2));
        Assert.AreNotEqual(line, Look(1));

        // Columns that were scrolled there do not go on with the text.
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(40, 0), Motion.None));
        app.FinishMotion();
        picture = app.Capture().ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        Assert.AreEqual(line, Look(1));
        app.Run(() => grid.ScrollPart.ScrollTo(default, Motion.None));
        app.FinishMotion();
        picture = app.Capture().ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        Assert.AreNotEqual(line, Look(1));

        app.Run(texts.EndAtTheNextCell);
        picture = app.Capture().ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        Assert.AreEqual(line, Look(1), "The text ends at the cell now.");

        // The color of the last pixel of the first column, just below the upper edge of its cell.
        (byte, byte, byte) Look(int row)
        {
            var (bounds, origin) = (grid.GetBounds(new CellRange(row, 0, 1, 1))!.Value, grid.GetPositionInWindow());
            var at = (((int)(origin.Y + bounds.Top + 2) * picture.Width) + (int)(origin.X + (isRightToLeft ? bounds.Left : bounds.Right - 1))) * 4;
            return (picture.Pixels[at], picture.Pixels[at + 1], picture.Pixels[at + 2]);
        }
    }

    /// <summary>A sheet whose second row begins with a text that is longer than its cell.</summary>
    private sealed class LongTexts() : CellSource(new CellAxis(20, 24), new CellAxis(60, 88))
    {
        private bool _isShort;

        public void EndAtTheNextCell()
        {
            _isShort = true;
            Invalidate();
        }

        public override void Show(CellPosition cell, in CellWriter writer) => writer.Text(GetText(cell), new CellTextStyle { Long = LongText.OverEmpty });

        public override string GetText(CellPosition cell) => cell switch
        {
            (1, 0) => "A text that goes over the next cells",
            (1, 1) when _isShort => "x",
            _ => "",
        };
    }
}
