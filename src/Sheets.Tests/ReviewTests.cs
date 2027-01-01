// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using Sheets.Model;
using Sheets.Views;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

/// <summary>Cases at the edge that a review of the spreadsheet has found.</summary>
[TestClass]
public sealed class ReviewTests
{
    // ---- Formulas

    [TestMethod]
    public void SumIf_HearsOfEachCellThatItAdds_AlsoOfThoseThatAreNotWritten()
    {
        var (_, sheet) = Books.Create("1  10\n1  20");
        Assert.AreEqual("30", sheet.Calculate("SUMIF(A1:A2,1,B1)"));
        sheet.Write("B2", "40");
        Assert.AreEqual("50", sheet.Read("Z99"));
        sheet.Write("B2", "=Z99");
        StringAssert.StartsWith(sheet.Read("Z99"), "#CIRCLE");
    }

    [TestMethod]
    [DataRow("A1000001")]
    [DataRow("SUM(A1000001)")]
    [DataRow("COUNT(A1:A1000001)")]
    [DataRow("COUNTIF(A1000001,1)")]
    [DataRow("SUM(Nowhere!A1:A3)")]
    [DataRow("COUNTA(Nowhere!A1)")]
    public void CellsThatDoNotExist_AreAnError(string formula)
    {
        var (_, sheet) = Books.Create("1");
        Assert.AreEqual("#REF!", sheet.Calculate(formula));
        Assert.AreEqual("7", sheet.Calculate($"IFERROR({formula},7)"));
        Assert.AreEqual("7", sheet.Calculate($"IF(A1=1,7,{formula})"));
    }

    [TestMethod]
    [DataRow("COUNTIF(A1:A5,\"\")", "3")]
    [DataRow("COUNTIF(A1:A5,\"<>\")", "2")]
    [DataRow("COUNTIF(A1:A5,\"<>Food\")", "4")]
    [DataRow("COUNTIF(A1:A5,0)", "0")]
    [DataRow("COUNTIF(A:A,\"\")", "999998")]
    [DataRow("SUMIF(A1:A5,\"\",B1:B5)", "90")]
    [DataRow("SUMIF(A1:A5,\"Food\",B1:B5)", "10")]
    public void EmptyCells_FitAConditionToo(string formula, string expected)
    {
        var (_, sheet) = Books.Create("Food  10\n.  20\nRent  30\n.  30\n.  40");
        Assert.AreEqual(expected, sheet.Calculate(formula));
    }

    // ---- What somebody writes, and files

    [TestMethod]
    public void OnlySpaces_AreAText()
    {
        var (value, look) = InputReader.Read("   ", CultureInfo.InvariantCulture);
        Assert.AreEqual(("   ", (NumberLook?)null), (value.Text!, look));
        var (book, _) = Books.Create();
        var rows = CsvFile.Read("A,B\r\n1,   \r\n"u8.ToArray(), out var separator);
        Assert.AreEqual("   ", CsvFile.Create(book, "spaced", rows, CsvFile.GuessCulture(rows, separator)).Read("B2"));
    }

    [TestMethod]
    [DataRow("1,5;2\r\n3,5;4\r\n", ';')]
    [DataRow("1,5;2,5\r\n3,5;4,5\r\n", ';')]
    [DataRow("1,5\t2\r\n3,5\t4\r\n", '\t')]
    [DataRow("a,b\r\nc;d,e\r\n", ',')]
    public void TheCommaOfANumber_IsNotBetweenCells(string file, char expected)
    {
        _ = CsvFile.Read(Encoding.UTF8.GetBytes(file), out var separator);
        Assert.AreEqual(expected, separator);
    }

    [TestMethod]
    public void ANumberIsWritten_WithoutAllocation()
    {
        Span<char> text = stackalloc char[64];
        NumberLook[] looks = [new(NumberKind.Money, 2, "$"), new(NumberKind.Percent, 1)];
        var written = looks.Select(static look =>
        {
            Span<char> text = stackalloc char[64];
            return text[..look.Write(-1234.56, CultureInfo.InvariantCulture, text)].ToString();
        }).ToArray();
        CollectionAssert.AreEqual(new[] { "-$1,234.56", "-123,456.0%" }, written);
        Assert.AreEqual(-1, looks[0].Write(1234.56, CultureInfo.InvariantCulture, text[..5]));
        Assert.AreEqual(-1, looks[1].Write(1, CultureInfo.InvariantCulture, text[..5]));
        foreach (var look in looks)
        {
            for (var i = 0; i < 1000; i++)
            {
                _ = look.Write(1234.56, CultureInfo.InvariantCulture, text);
            }

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 1000; i++)
            {
                _ = look.Write(1234.56, CultureInfo.InvariantCulture, text);
            }

            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }

    // ---- Fill, move and rows

    [TestMethod]
    public void ASeries_CountsOnlyRowsThatAreSeen()
    {
        var (_, sheet) = Books.Create("1\n2");
        sheet.Rows.Hide(2, 1);
        var grid = Show(sheet, "A1:A2");
        Assert.IsTrue(grid.Fill(Books.Range("A1:A5")));
        Assert.AreEqual(("", "3", "4"), (sheet.Read("A3"), sheet.Read("A4"), sheet.Read("A5")));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(0)]
    public void ASeriesOfDates_EndsWithTheCalendar(int months)
    {
        var (book, sheet) = Books.Create();
        using (var edit = book.Edit("Dates"))
        {
            for (var i = 0; i < 2; i++)
            {
                var cell = new CellPosition(i, 0);
                edit.Set(sheet, cell, NumberLook.GetNumber(months == 1 ? new DateOnly(9999, 11 + i, 1) : new DateOnly(9999, 12, 30 + i)));
                edit.SetLook(sheet, cell, new CellLook { Number = new NumberLook(NumberKind.Date) });
            }

            edit.Commit();
        }

        Assert.IsFalse(Show(sheet, "A1:A2").Fill(Books.Range("A1:A4")));
        Assert.AreEqual(("", ""), (sheet.Read("A3"), sheet.Read("A4")));
    }

    [TestMethod]
    public void MergedCells_MoveOntoEqualOnes_AndNotOntoOthers()
    {
        var (book, sheet) = Books.Create("x  .  .  .  .  y");
        sheet.Merges.Add(Books.Range("A1:B1"));
        sheet.Merges.Add(Books.Range("C1:D1"));
        sheet.Merges.Add(Books.Range("F1:F2"));
        Assert.IsTrue(Show(sheet, "A1:B1").MoveTo(Books.At("C1"), copies: false));
        Assert.AreEqual(("", "x"), (sheet.Read("A1"), sheet.Read("C1")));
        CollectionAssert.AreEquivalent(new[] { Books.Range("C1:D1"), Books.Range("F1:F2") }, sheet.Merges.ToArray());
        Assert.IsFalse(Show(sheet, "C1:D1").MoveTo(Books.At("E1"), copies: false));
        Assert.AreEqual(("x", "y"), (sheet.Read("C1"), sheet.Read("F1")));
        book.History.Undo();
        Assert.AreEqual("x", sheet.Read("A1"));
        Assert.HasCount(3, sheet.Merges.ToArray());
    }

    [TestMethod]
    public void AMove_TakesHiddenCellsAlong()
    {
        var (_, sheet) = Books.Create("x\nhidden\nz");
        sheet.Rows.Hide(1, 1);
        Assert.IsTrue(Show(sheet, "A1:A3").MoveTo(Books.At("A4"), copies: false));
        Assert.AreEqual(("", "x", "hidden", "z"), (sheet.Read("A2"), sheet.Read("A4"), sheet.Read("A5"), sheet.Read("A6")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheLookOfTheLastLines_ComesBackWithUndo(bool isRow)
    {
        var (book, sheet) = Books.Create();
        var last = new CellPosition(Sheet.RowCount - 1, Sheet.ColumnCount - 1);
        var line = isRow ? CellRange.Rows(last.Row, 1) : CellRange.Columns(last.Column, 1);
        using (var style = book.Edit("Look"))
        {
            style.SetLook(sheet, last, new CellLook { IsBold = true });
            style.ChangeLook(sheet, line, static (_, look) => look with { Ink = SheetColor.Blue });
            style.Commit();
        }

        var before = sheet.GetLook(last);
        using (var insert = book.Edit("Insert"))
        {
            Assert.IsNull(insert.InsertLines(sheet, isRow, 0, 1));
            insert.Commit();
        }

        for (var i = 0; i < 2; i++)
        {
            Assert.AreEqual(CellLook.Default, sheet.GetLook(last));
            book.History.Undo();
            Assert.AreEqual(before, sheet.GetLook(last));
            Assert.AreEqual(SheetColor.Blue, sheet.GetLook(isRow ? last with { Column = 0 } : last with { Row = 0 }).Ink);
            book.History.Redo();
        }
    }

    // ---- Sort, sum and charts

    [TestMethod]
    public void ASort_KeepsTheLookThatACellHasFromItsColumn()
    {
        var (book, sheet) = Books.Create("2\n1");
        using (var edit = book.Edit("Look"))
        {
            edit.ChangeLook(sheet, CellRange.Columns(0, 1), static (_, look) => look with { Number = new NumberLook(NumberKind.Percent) });
            edit.SetLook(sheet, Books.At("A1"), sheet.GetLook(Books.At("A1")) with { Edges = CellEdges.Bottom });
            edit.Commit();
        }

        Assert.IsNull(SheetSort.Sort(sheet, Books.Range("A1:A2"), 0, isDescending: false));
        Assert.AreEqual(("100%", "200%"), (sheet.GetText(Books.At("A1")), sheet.GetText(Books.At("A2"))));
        Assert.AreEqual((CellEdges.Bottom, CellEdges.None), (sheet.GetLook(Books.At("A1")).Edges, sheet.GetLook(Books.At("A2")).Edges));
    }

    [TestMethod]
    public void ALargeSheetWithLittleInIt_IsSortedAtOnce()
    {
        var (book, sheet) = Books.Create("3  c\n.  none\n1  a");
        var end = new CellPosition(Sheet.RowCount - 1, Sheet.ColumnCount - 1);
        using (var edit = book.Edit("End"))
        {
            edit.Set(sheet, end, 5);
            edit.Commit();
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.IsNull(SheetSort.Sort(sheet, new CellRange(0, 0, Sheet.RowCount, Sheet.ColumnCount), 0, isDescending: false));
        Assert.IsLessThan(100_000_000, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual("1a3cnone", string.Concat(new[] { "A1", "B1", "A2", "B2", "A3", "B3" }.Select(sheet.Read)));
        Assert.AreEqual(5, sheet.GetValue(end).Number);
        book.History.Undo();
        Assert.AreEqual("3cnone1a", string.Concat(new[] { "A1", "B1", "A2", "B2", "A3", "B3" }.Select(sheet.Read)));
    }

    [TestMethod]
    public void TheSum_OfEmptyRows_ChangesNothing()
    {
        using var bench = new SheetsBench(create: static () => Books.Create("1").Book);
        var sheet = bench.View.Sheet;
        bench.App.Run(() =>
        {
            bench.Grid.Selection.Set(CellRange.Rows(5, 2));
            bench.View.WriteSum();
        });
        Assert.AreEqual(1, sheet.Count);
    }

    [TestMethod]
    public void ClearingAnEmptySheet_EndsAtOnce()
    {
        var (book, sheet) = Books.Create();
        var grid = Show(sheet, "A1");
        grid.Selection.Set(CellRange.All);
        _ = grid.Clear();
        Assert.AreEqual(0, sheet.Count);
        Assert.IsNull(book.History.UndoName);
    }

    [TestMethod]
    public void AChartOfTheLastColumn_IsOnTheSheet()
    {
        using var bench = new SheetsBench(create: static () => Books.Create().Book);
        var sheet = bench.View.Sheet;
        bench.App.Run(() =>
        {
            sheet.Write(CellName.OfColumn(Sheet.ColumnCount - 1) + "1", "1\n2\n3");
            bench.Grid.Selection.Set(new CellRange(0, Sheet.ColumnCount - 1, 3, 1));
            bench.View.AddChart();
        });
        var place = sheet.Charts.Single().Place;
        Assert.AreEqual(place, place.Clamp(sheet.Rows, sheet.Columns));
        Assert.IsGreaterThan(2, place.ColumnCount);
        Assert.IsNull(place.Intersect(new CellRange(0, Sheet.ColumnCount - 1, 3, 1)));
    }

    private static CellGrid Show(Sheet sheet, string selected)
    {
        var grid = new CellGrid(new SheetSource(sheet));
        grid.Selection.Set(Books.Range(selected));
        return grid;
    }
}
