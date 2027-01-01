// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;

namespace Sheets.Tests;

/// <summary>How the window looks.</summary>
[TestClass]
public sealed class LookTests
{
    // What a range of two rows has in the budget: the income and the spending of each month.
    private static readonly CellRange s_months = new(4, 0, 2, 13);

    [TestMethod]
    [DataRow("Nocturne")]
    [DataRow("Aubade")]
    [DataRow("Marcato")]
    public void TheBudget_ShowsTwoRowsAndTheirChart(string theme)
    {
        using var bench = Open(theme);
        Select(bench, 0, s_months);
        bench.App.Verify(theme);
    }

    [TestMethod]
    public void AFormula_ShowsWhatItReads()
    {
        using var bench = Open("Nocturne");
        Select(bench, 0, new CellRange(6, 7, 1, 1));
        bench.App.Verify();
    }

    [TestMethod]
    public void ManyDays_AreLines()
    {
        using var bench = Open("Aubade");
        Select(bench, 2, new CellRange(2, 0, 183, 3));
        bench.App.Verify();
    }

    [TestMethod]
    public void AFormula_IsWritten()
    {
        using var bench = Open("Nocturne");
        Select(bench, 0, new CellRange(8, 13, 1, 1));
        bench.App.Type("=SUM(B5:M5)-SUM(B6:M6");
        bench.App.Verify();
    }

    [TestMethod]
    [DataRow(1100)]
    [DataRow(760)]
    [DataRow(420)]
    public void EachWidth_LooksRight(int width)
    {
        using var bench = new SheetsBench(new SizeF64(width, 640));
        Select(bench, 1, new CellRange(6, 1, 1, 1));
        bench.App.Verify($"{width}");
    }

    [TestMethod]
    public void LargeTexts_HaveRoom()
    {
        using var bench = Open("Aubade");
        bench.App.System.TextScale = 1.5;
        Select(bench, 0, s_months);
        bench.App.Verify();
    }

    [TestMethod]
    public void Colors_AreChosenInAFlyout()
    {
        using var bench = Open("Nocturne");
        Select(bench, 0, s_months);
        bench.App.Find(Role.Button, "Cell color").Click();
        bench.App.FinishMotion();
        bench.App.Verify();
        bench.App.Find(Role.ToggleButton, "Green").Click();
        Assert.AreEqual(SheetColor.Green, bench.View.Look.Ground);
        Assert.IsTrue(bench.Grid.IsFocused);
    }

    private static SheetsBench Open(string theme) => new(new SizeF64(1500, 900), theme switch { "Aubade" => Theme.Aubade, "Marcato" => Theme.Marcato, _ => Theme.Nocturne });

    private static void Select(SheetsBench bench, int sheet, CellRange range)
    {
        bench.App.Run(() => bench.View.GoTo(bench.Book.Sheets[sheet], range));
        bench.App.FinishMotion();
    }
}
