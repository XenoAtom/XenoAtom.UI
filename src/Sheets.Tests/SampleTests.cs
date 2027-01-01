// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

/// <summary>The document that the app opens.</summary>
[TestClass]
public sealed class SampleTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void TheSample_HasNoError_AndItsSumsAgree()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var book = SampleBook.Create(TimeProvider.System);
        foreach (var sheet in book.Sheets)
        {
            foreach (var (cell, _) in sheet.Cells.GetCells(CellRange.All))
            {
                Assert.AreNotEqual(CellValueKind.Error, sheet.GetValue(cell).Kind, $"{sheet}!{CellName.Of(cell)}: {sheet.GetValue(cell)}");
            }

            TestContext.WriteLine($"{sheet}: {sheet.Count} cells");
        }

        var (budget, loan, weather) = (book.Sheets[0], book.Sheets[1], book.Sheets[2]);
        for (var row = 3; row < 8; row++)
        {
            TestContext.WriteLine(string.Join("  ", Enumerable.Range(0, 16).Select(column => budget.GetText(new CellPosition(row, column)))));
        }

        TestContext.WriteLine($"{loan.Read("B7")}, all interest {loan.Read("E4")}, left at the end {loan.Read("F274")}");
        for (var row = 4; row < 12; row++)
        {
            TestContext.WriteLine($"{weather.GetText(new(row, 8))}: {weather.GetText(new(row, 9))}");
        }

        Assert.AreEqual(budget.GetValue(Books.At("N7")).Number, budget.GetValue(Books.At("M8")).Number, .001, "What is left over in the year is what was saved.");
        Assert.AreEqual(0, loan.GetValue(Books.At("F274")).Number, 2, "The loan is paid back.");
        Assert.IsNull(book.History.UndoName);
        Assert.IsFalse(book.History.IsChanged);
    }
}
