// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

/// <summary>Rows in the order of a column.</summary>
[TestClass]
public sealed class SortTests
{
    private static string Column(Sheet sheet, char column, int count) => string.Join(' ', Enumerable.Range(1, count).Select(row => sheet.Read($"{column}{row}") is { Length: > 0 } text ? text : "-"));

    [TestMethod]
    public void Rows_GoTogether_AndCanComeBack()
    {
        var (book, sheet) = Books.Create("Name  Age\nCarl  30\nanna  41\nBob  7");
        var range = SheetSort.WithoutTitles(sheet, SheetSort.FindRegion(sheet, Books.At("A3")));
        Assert.AreEqual(new CellRange(1, 0, 3, 2), range);
        Assert.IsNull(SheetSort.Sort(sheet, range, 0, isDescending: false));
        Assert.AreEqual("Name anna Bob Carl", Column(sheet, 'A', 4));
        Assert.AreEqual("Age 41 7 30", Column(sheet, 'B', 4));
        Assert.IsNull(SheetSort.Sort(sheet, range, 1, isDescending: true));
        Assert.AreEqual("Name anna Carl Bob", Column(sheet, 'A', 4));
        book.History.Undo();
        book.History.Undo();
        Assert.AreEqual("Name Carl anna Bob", Column(sheet, 'A', 4));
    }

    [TestMethod]
    public void NumbersComeBeforeTexts_AndEmptyCellsAreAlwaysLast()
    {
        var (_, sheet) = Books.Create("b  1\n.  2\n3  3\nTRUE  4\n=1/0  5\n-2  6");
        sheet.Write("B2", "2");
        using (var edit = sheet.Book.Edit("Empty"))
        {
            edit.Set(sheet, Books.At("A2"), default(CellValue));
            edit.Commit();
        }

        var range = new CellRange(0, 0, 6, 2);
        SheetSort.Sort(sheet, range, 0, isDescending: false);
        Assert.AreEqual("-2 3 b TRUE #DIV/0! -", Column(sheet, 'A', 6));
        SheetSort.Sort(sheet, range, 0, isDescending: true);
        Assert.AreEqual("#DIV/0! TRUE b 3 -2 -", Column(sheet, 'A', 6));
    }

    [TestMethod]
    public void AFormula_ReadsItsOwnRow_AndLinesStay()
    {
        var (_, sheet) = Books.Create("3  =A1*10\n1  =A2*10\n2  =A3*10");
        using (var edit = sheet.Book.Edit("Look"))
        {
            edit.SetLook(sheet, Books.At("A1"), CellLook.Default with { IsBold = true, Edges = CellEdges.Top });
            edit.Commit();
        }

        SheetSort.Sort(sheet, new CellRange(0, 0, 3, 2), 0, isDescending: false);
        Assert.AreEqual("10 20 30", Column(sheet, 'B', 3));
        Assert.AreEqual("=A3*10", sheet.GetEditText(Books.At("B3")));
        Assert.IsTrue(sheet.GetLook(Books.At("A3")) is { IsBold: true, Edges: CellEdges.None });
        Assert.IsTrue(sheet.GetLook(Books.At("A1")) is { IsBold: false, Edges: CellEdges.Top });
    }

    [TestMethod]
    public void MergedCells_AreLeftAlone()
    {
        var (_, sheet) = Books.Create("3\n1\n2");
        using (var edit = sheet.Book.Edit("Merge"))
        {
            edit.SetMerged(sheet, new CellRange(1, 0, 1, 2), isMerged: true);
            edit.Commit();
        }

        Assert.IsNotNull(SheetSort.Sort(sheet, new CellRange(0, 0, 3, 1), 0, isDescending: false));
        Assert.AreEqual("3 1 2", Column(sheet, 'A', 3));
    }

    [TestMethod]
    public void AListOfTexts_HasNoTitles_AndANameWithoutANumberIsNone()
    {
        var (_, sheet) = Books.Create("b\na");
        Assert.AreEqual(new CellRange(0, 0, 2, 1), SheetSort.WithoutTitles(sheet, new CellRange(0, 0, 2, 1)));
        (_, sheet) = Books.Create("Anna\nBob  3");
        Assert.AreEqual(new CellRange(0, 0, 2, 2), SheetSort.WithoutTitles(sheet, new CellRange(0, 0, 2, 2)));
    }
}
