// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Controls;
using static XenoAtom.UI.Tests.CellEditingTests;

namespace XenoAtom.UI.Tests;

/// <summary>What random actions have found in a grid of cells.</summary>
[TestClass]
public sealed class CellRandomTests
{
    [TestMethod]
    public void WhatIsBesideTheView_IsMadeInTheNextFrames()
    {
        var shown = new HashSet<CellPosition>();
        var source = CellSource.Create(100_000, 1000, cell =>
        {
            shown.Add(cell);
            return "7";
        });
        var grid = new CellGrid(source);
        using var app = Show(grid);
        app.Advance(TimeSpan.FromSeconds(1));
        shown.Clear();

        // Half a view in each direction is there, so the next steps of a scroll draw nothing.
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(0, 200), Motion.None));
        Assert.DoesNotContain(static cell => cell.Row < 30, shown);
        app.Advance(TimeSpan.FromSeconds(1));
        shown.Clear();
        app.Run(() => grid.ScrollPart.ScrollTo(new PointF64(200, 200), Motion.None));
        Assert.DoesNotContain(static cell => cell.Column < 10, shown);
    }

    [TestMethod]
    [DataRow("B3")]
    [DataRow("B2:B3")]
    public void AMove_LosesNothing_WhenTheAppRefusesATextThatItHasHadFromTheStart(string name)
    {
        // The sheet begins with a text that nobody can write into it.
        var notes = new Notes(20, 6);
        notes.Fill(0, 0, "1 a .\n2 b .\n3 wrong x");
        var before = notes.Read(0, 0, 8, 4);
        var grid = new CellGrid(notes);
        using var app = Start(grid);
        app.Run(() =>
        {
            grid.Selection.Set(name == "B3" ? new CellRange(2, 1, 1, 1) : new CellRange(1, 1, 2, 1));
            Assert.IsFalse(grid.MoveTo(new CellPosition(5, 2), copies: false));
        });
        Assert.AreEqual(before, notes.Read(0, 0, 8, 4));
    }

    [TestMethod]
    public void TheFieldInACell_EndsAtTheEdge_AlsoAfterScrolling()
    {
        var grid = new CellGrid(new Notes(60, 6)) { Width = 260, Height = 150 };
        using var app = Start(grid, 3);
        app.Type(new string('w', 300));
        app.Turn();
        var (field, edge) = (grid.Editor!.Visual, grid.GetPositionInWindow().Y + grid.Bounds.Height);
        var (height, bottom) = (field.Bounds.Height, GetBottom());
        Assert.IsGreaterThan(24, height);
        app.Run(() => grid.ScrollTo(new CellRange(8, 0, 1, 1)));
        app.Turn();
        Assert.IsGreaterThan(height, field.Bounds.Height);
        Assert.AreEqual(bottom, GetBottom(), 0.01);
        Assert.IsLessThanOrEqualTo(edge, bottom);

        double GetBottom() => field.GetPositionInWindow().Y + field.Bounds.Height;
    }
}
