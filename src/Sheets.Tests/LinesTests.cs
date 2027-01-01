// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

/// <summary>Rows and columns that come and go.</summary>
[TestClass]
public sealed class LinesTests
{
    private static void Insert(Sheet sheet, bool isRow, int first, int count)
    {
        using var edit = sheet.Book.Edit("Insert");
        Assert.IsNull(edit.InsertLines(sheet, isRow, first, count));
        edit.Commit();
    }

    private static void Remove(Sheet sheet, bool isRow, int first, int count)
    {
        using var edit = sheet.Book.Edit("Delete");
        edit.RemoveLines(sheet, isRow, first, count);
        edit.Commit();
    }

    private static void Move(Sheet sheet, bool isRow, int first, int count, int newIndex)
    {
        using var edit = sheet.Book.Edit("Move");
        edit.MoveLines(sheet, isRow, first, count, newIndex);
        edit.Commit();
    }

    private static string Formula(Sheet sheet, string cell) => sheet.GetEditText(Books.At(cell));

    [TestMethod]
    [DataRow("=A3", "=A5")]
    [DataRow("=A1", "=A1")]
    [DataRow("=$A$3*2", "=$A$5*2")]
    [DataRow("=SUM(A1:A3)", "=SUM(A1:A5)")]
    [DataRow("=SUM(A3:A4)", "=SUM(A5:A6)")]
    [DataRow("=SUM(A1:A2)", "=SUM(A1:A2)")]
    [DataRow("=SUM(A:A)", "=SUM(A:A)")]
    [DataRow("=SUM(2:3)", "=SUM(2:5)")]
    [DataRow("=A1000000", "=#REF!")]
    public void AFormula_ReadsTheSameCells_AfterNewRows(string before, string after)
    {
        var (book, sheet) = Books.Create("1\n2\n3\n4");
        sheet.Write("F1", before);
        Insert(sheet, isRow: true, 2, 2);
        Assert.AreEqual(after, Formula(sheet, "F1"));
        book.History.Undo();
        Assert.AreEqual(before, Formula(sheet, "F1"));
        book.History.Redo();
        Assert.AreEqual(after, Formula(sheet, "F1"));
    }

    [TestMethod]
    [DataRow("=E1", "=C1")]
    [DataRow("=A1", "=A1")]
    [DataRow("=B1", "=#REF!")]
    [DataRow("=SUM(A1:E1)", "=SUM(A1:C1)")]
    [DataRow("=SUM(B1:D1)", "=SUM(B1:B1)")]
    [DataRow("=SUM(B1:C1)", "=SUM(#REF!)")]
    [DataRow("=SUM(C:D)", "=SUM(B:B)")]
    [DataRow("=SUM(1:1)", "=SUM(1:1)")]
    public void AFormula_ReadsWhatIsLeft_AfterColumnsHaveGone(string before, string after)
    {
        var (book, sheet) = Books.Create("1  2  3  4  5");
        sheet.Write("A9", before);
        var value = sheet.Read("A9");
        Remove(sheet, isRow: false, 1, 2);
        Assert.AreEqual(after, Formula(sheet, "A9"));
        book.History.Undo();
        Assert.AreEqual(before, Formula(sheet, "A9"));
        Assert.AreEqual(value, sheet.Read("A9"));
    }

    /// <summary>Row 2 goes behind row 4.</summary>
    [TestMethod]
    [DataRow("=A2", "=A4")]
    [DataRow("=A3", "=A2")]
    [DataRow("=A1+A5", "=A1+A5")]
    [DataRow("=SUM(A1:A3)", "=SUM(A1:A2)")]
    [DataRow("=SUM(A3:A5)", "=SUM(A2:A5)")]
    [DataRow("=SUM(A2:A2)", "=SUM(A4:A4)")]
    [DataRow("=SUM(A1:A5)", "=SUM(A1:A5)")]
    [DataRow("=SUM(A:A)", "=SUM(A:A)")]
    public void AFormula_ReadsTheSameCells_AfterARowHasMoved(string before, string after)
    {
        var (book, sheet) = Books.Create("1\n2\n3\n4\n5");
        sheet.Write("F1", before);
        Move(sheet, isRow: true, 1, 1, 3);
        Assert.AreEqual(after, Formula(sheet, "F1"));
        Assert.AreEqual("1 3 4 2 5", string.Join(' ', Enumerable.Range(1, 5).Select(row => sheet.Read($"A{row}"))));
        book.History.Undo();
        Assert.AreEqual(before, Formula(sheet, "F1"));
        Assert.AreEqual("2", sheet.Read("A2"));
        book.History.Redo();
        Assert.AreEqual(after, Formula(sheet, "F1"));
    }

    [TestMethod]
    public void FormulasOfOtherSheets_FollowToo_AndThoseOfTheirOwnCellsStay()
    {
        var (book, sheet) = Books.Create("1\n2\n3");
        Sheet other;
        using (var edit = book.Edit("New"))
        {
            other = edit.AddSheet("Other", SheetColor.Red, 1);
            edit.Commit();
        }

        other.Write("A1", "=Main!A3\n=A3\n7");
        Insert(sheet, isRow: true, 0, 1);
        Assert.AreEqual("=Main!A4", Formula(other, "A1"));
        Assert.AreEqual("=A3", Formula(other, "A2"));
        Assert.AreEqual("3 7", $"{other.Read("A1")} {other.Read("A2")}");

        // The values go on from the new places.
        sheet.Write("A4", "30");
        Assert.AreEqual("30", other.Read("A1"));
    }

    [TestMethod]
    public void SizesLooksMergesAndFrozenRows_Follow_AndComeBack()
    {
        var (book, sheet) = Books.Create("1\n2\n3\n4\n5\n6");
        using (var edit = book.Edit("Look"))
        {
            edit.SetSize(sheet.Rows, 2, 1, 70);
            edit.SetMerged(sheet, new CellRange(1, 2, 4, 2), isMerged: true);
            edit.ChangeLook(sheet, CellRange.Rows(3, 1), static (_, look) => look with { IsBold = true, Edges = CellEdges.Bottom });
            edit.Freeze(sheet, new CellPanes(Rows: 3));
            edit.Commit();
        }

        var before = Describe();
        Remove(sheet, isRow: true, 2, 1);
        Assert.AreEqual("1 2 4 5 6|24|C2:D4|3|2", Describe());
        book.History.Undo();
        Assert.AreEqual(before, Describe());
        Remove(sheet, isRow: true, 1, 4);
        Assert.AreEqual(0, sheet.Merges.Count);
        book.History.Undo();
        Assert.AreEqual(before, Describe());

        // New rows look like the one before them, without its line.
        Insert(sheet, isRow: true, 4, 2);
        Assert.IsTrue(sheet.GetLook(Books.At("B6")) is { IsBold: true, Edges: CellEdges.None });
        Assert.IsFalse(sheet.GetLook(Books.At("B7")).IsBold);
        Assert.AreEqual(new CellRange(1, 2, 6, 2), sheet.Merges.Find(Books.At("C2")));
        book.History.Undo();
        Assert.AreEqual(before, Describe());

        string Describe()
        {
            var merged = sheet.Merges.Find(Books.At("C2")) is { } range ? CellName.Of(range) : "none";
            var values = string.Join(' ', Enumerable.Range(0, 6).Select(row => sheet.GetValue(new CellPosition(row, 0)).ToString()).Where(static text => text.Length > 0));
            return FormattableString.Invariant($"{values}|{sheet.Rows.GetSize(2)}|{merged}|{Enumerable.Range(0, 6).First(row => sheet.GetLook(new CellPosition(row, 1)).IsBold) + 1}|{sheet.Frozen.Rows}");
        }
    }

    [TestMethod]
    public void RowsInTheLastOnes_LeaveNoRoom()
    {
        var (book, sheet) = Books.Create("1");
        sheet.Write("A999999", "9");
        using var edit = book.Edit("Insert");
        Assert.IsNotNull(edit.InsertLines(sheet, isRow: true, 0, 2));
        Assert.IsFalse(edit.Commit());
        Assert.AreEqual("9", sheet.Read("A999999"));
    }

    [TestMethod]
    public void ARandomWalk_AndAllOfItTakenBack_GivesTheSameSheet()
    {
        var random = new Random(30);
        var (book, sheet) = Books.Create("1  2  3  =A1+C2\n4  5  6  =SUM(A1:C2)\n7  8  9  =SUM(A:A)\n=A1  =B2  =SUM(A1:C3)  =D3*2");
        var states = new List<string> { Describe() };
        for (var i = 0; i < 60; i++)
        {
            var (isRow, first, count) = (random.Next(2) == 0, random.Next(5), random.Next(1, 3));
            if (random.Next(3) == 0)
            {
                Move(sheet, isRow, first, count, random.Next(7));
            }
            else if (random.Next(5) < 3)
            {
                Insert(sheet, isRow, first, count);
            }
            else
            {
                Remove(sheet, isRow, first, count);
            }

            states.Add(Describe());

            // What was calculated in steps is what a new calculation gives.
            book.Calculator.Rebuild();
            Assert.AreEqual(states[^1], Describe(), $"step {i}");
        }

        for (var i = states.Count - 2; i >= 0; i--)
        {
            book.History.Undo();
            Assert.AreEqual(states[i], Describe(), $"back to {i}");
        }

        string Describe() => string.Join('\n', sheet.Cells.GetCells(CellRange.All).Where(static pair => pair.Content.IsFilled).OrderBy(static pair => (pair.Cell.Row, pair.Cell.Column)).Select(pair => $"{CellName.Of(pair.Cell)} {sheet.GetEditText(pair.Cell)} {pair.Content.Value}"));
    }
}
