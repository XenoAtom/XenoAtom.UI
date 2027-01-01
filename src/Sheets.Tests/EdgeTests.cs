// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

/// <summary>Formulas, the clipboard and the order of rows where something is merged, hidden, deleted or brought to another place.</summary>
[TestClass]
public sealed class EdgeTests
{
    [TestMethod]
    [DataRow("COUNT(A2:A3)")]
    [DataRow("COUNTA(A2:A3)")]
    [DataRow("COUNTA(A1,A2)")]
    [DataRow("COUNTIF(A2:A3,1)")]
    [DataRow("SUMIF(A2:A3,1)")]
    [DataRow("SUMIF(A1,1,A3)")]
    [DataRow("SUM(A2:A3)")]
    public void CellsThatWereDeleted_AreAnError_InEachFunction(string formula)
    {
        var (book, sheet) = Books.Create("1\n2\n3");
        sheet.Write("F1", "=" + formula);
        var before = sheet.Read("F1");
        using (var edit = book.Edit("Remove"))
        {
            edit.RemoveLines(sheet, isRow: true, 1, 2);
            edit.Commit();
        }

        Assert.AreEqual("#REF!", sheet.Read("F1"), sheet.GetEditText(Books.At("F1")));
        book.History.Undo();
        Assert.AreEqual(before, sheet.Read("F1"));
        book.History.Redo();
        Assert.AreEqual("#REF!", sheet.Read("F1"));
    }

    [TestMethod]
    public void SomethingElseForAnError_IsTaken_WhenCellsWereDeleted()
    {
        var (book, sheet) = Books.Create("1\n2");
        sheet.Write("F1", "=IFERROR(COUNT(A2),7)");
        using var edit = book.Edit("Remove");
        edit.RemoveLines(sheet, isRow: true, 1, 1);
        edit.Commit();
        Assert.AreEqual("7", sheet.Read("F1"));
    }

    [TestMethod]
    [DataRow(0, 1, 2, "16", "=SUM(A1:A4)")]
    [DataRow(1, 1, 3, "6", "=SUM(A2:A4)")]
    [DataRow(3, 1, 1, "6", "=SUM(A2:A4)")]
    [DataRow(1, 2, 2, "6", "=SUM(A2:A4)")]
    [DataRow(1, 1, 1, "6", "=SUM(A2:A4)")]
    [DataRow(2, 1, 4, "4", "=SUM(A2:A3)")]
    [DataRow(0, 1, 4, "6", "=SUM(A1:A3)")]
    public void ARange_StaysAsItIs_WhenItsRowsChangePlacesInIt(int first, int count, int to, string expected, string text)
    {
        // Row 1 has 10 and row 5 has 20, and they are in no range. A row that comes between its ends is read too.
        var (book, sheet) = Books.Create("10\n1\n2\n3\n20");
        sheet.Write("F9", "=SUM(A2:A4)");
        using (var edit = book.Edit("Move"))
        {
            edit.MoveLines(sheet, isRow: true, first, count, to);
            edit.Commit();
        }

        Assert.AreEqual(text, sheet.GetEditText(Books.At("F9")));
        Assert.AreEqual(expected, sheet.Read("F9"));
        book.History.Undo();
        Assert.AreEqual("6", sheet.Read("F9"));
    }

    [TestMethod]
    public void SumIf_DependsOnlyOnWhatItReads()
    {
        var (_, sheet) = Books.Create("1  10\n2  =SUMIF(A1,1,B1:B2)");
        Assert.AreEqual("10", sheet.Read("B2"));
        sheet.Write("B1", "30");
        Assert.AreEqual("30", sheet.Read("B2"));
        sheet.Write("B1", "=B2");
        StringAssert.StartsWith(sheet.Read("B2"), "#CIRCLE");
    }

    [TestMethod]
    public void ACopyOfMergedCells_HasTheirValue_AlsoWhenTheFirstRowIsHidden()
    {
        var (book, sheet) = Books.Create("=B1+1  5\n.\n.  7");
        using (var edit = book.Edit("Merge"))
        {
            edit.SetMerged(sheet, Books.Range("A1:A2"), isMerged: true);
            edit.Commit();
        }

        sheet.Rows.Hide(0, 1);
        var copied = ClipboardCells.Read(ClipboardCells.Take(sheet, Books.Range("A1:A2")).Write())!;
        var cell = copied.Cells.Single();
        Assert.AreEqual((0, 0), (cell.RowAt, cell.ColumnAt));

        // The formula goes as far as from the cell in which it is written.
        Assert.AreEqual("B3+1", cell.GetContent(Books.At("A3")).Formula?.Text);
    }

    [TestMethod]
    public void ASort_TakesTheLookOfARowAlong_AlsoForEmptyCells()
    {
        var (book, sheet) = Books.Create("2  .  data\n1  .  more");
        using (var edit = book.Edit("Color"))
        {
            edit.ChangeLook(sheet, CellRange.Rows(0, 1), static (_, look) => look with { Ground = SheetColor.Blue });
            edit.Commit();
        }

        Assert.IsNull(SheetSort.Sort(sheet, Books.Range("A1:C2"), 0, isDescending: false));
        Assert.AreEqual("None None None, Blue Blue Blue", Read());
        book.History.Undo();
        Assert.AreEqual("Blue Blue Blue, None None None", Read());
        book.History.Redo();
        Assert.AreEqual("None None None, Blue Blue Blue", Read());

        string Read() => string.Join(", ", Enumerable.Range(0, 2).Select(row => string.Join(' ', Enumerable.Range(0, 3).Select(column => sheet.GetLook(new CellPosition(row, column)).Ground))));
    }
}
