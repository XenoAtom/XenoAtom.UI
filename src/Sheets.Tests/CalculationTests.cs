// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics;
using Sheets.Model;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

[TestClass]
public class CalculationTests
{
    [TestMethod]
    public void OnlyWhatDependsOnAChange_IsCalculated()
    {
        var (book, sheet) = Books.Create("1  =A1*2  =B1+1\n5  =A2*2  =SUM(B1:B2)");
        Assert.AreEqual("12", sheet.Read("C2"));
        var changed = new List<string>();
        sheet.Changed += range => changed.Add(CellName.Of(range));
        sheet.Write("A2", "6");
        Assert.AreEqual(2, book.LastCalculated);
        Assert.AreEqual("14", sheet.Read("C2"));
        CollectionAssert.AreEquivalent(new[] { "A2", "B2", "C2" }, changed.Distinct().ToArray());
        sheet.Write("D9", "1");
        Assert.AreEqual(0, book.LastCalculated);
    }

    [TestMethod]
    public void ACircle_IsNamed_AndGoesAway()
    {
        var (_, sheet) = Books.Create("1  =C4  .\n.  .  .\n.  .  .\n.  .  =B1+A1\n=C4*2");
        Assert.AreEqual("#CIRCLE!", sheet.Read("B1"));
        Assert.AreEqual("#CIRCLE!", sheet.Read("C4"));
        Assert.AreEqual("#CIRCLE!", sheet.Read("A5"), "It reads one of them.");
        var reason = sheet.GetValue(Books.At("B1")).Error!.Reason;
        Assert.IsTrue(reason is "These cells need each other: B1 \u2192 C4 \u2192 B1." or "These cells need each other: C4 \u2192 B1 \u2192 C4.", reason);
        sheet.Write("B1", "3");
        Assert.AreEqual("4", sheet.Read("C4"));
        Assert.AreEqual("8", sheet.Read("A5"));
        sheet.Write("B2", "=SUM(B1:B3)");
        Assert.AreEqual("These cells need each other: B2 \u2192 B2.", sheet.GetValue(Books.At("B2")).Error!.Reason);
    }

    [TestMethod]
    public void AStep_GoesBackAndForth()
    {
        var (book, sheet) = Books.Create("1  =A1+1");
        sheet.Write("A1", "10\n20");
        using (var edit = book.Edit("Bold"))
        {
            edit.ChangeLook(sheet, new CellRange(0, 0, 2, 2), static (_, look) => look with { IsBold = true });
            edit.Commit();
        }

        Assert.IsTrue(book.History.IsChanged);
        Assert.AreEqual("Bold", book.History.UndoName);
        book.History.Undo();
        Assert.IsFalse(sheet.GetLook(Books.At("A1")).IsBold);
        book.History.Undo();
        Assert.AreEqual("2", sheet.Read("B1"));
        Assert.AreEqual("", sheet.Read("A2"));
        Assert.IsFalse(book.History.IsChanged);
        Assert.IsNull(book.History.Undo());
        book.History.Redo();
        book.History.Redo();
        Assert.AreEqual("11", sheet.Read("B1"));
        Assert.IsTrue(sheet.GetLook(Books.At("B2")).IsBold);
        Assert.IsNull(book.History.Redo());
    }

    [TestMethod]
    public void WhatIsNotCommitted_IsNotThere()
    {
        var (book, sheet) = Books.Create("1  =A1+1");
        using (var edit = book.Edit("Nothing"))
        {
            edit.Set(sheet, default, 5);
            edit.AddSheet("More", SheetColor.Red, 1);
        }

        Assert.AreEqual("2", sheet.Read("B1"));
        Assert.HasCount(1, book.Sheets);
        Assert.IsNull(book.History.UndoName);
    }

    [TestMethod]
    public void Sheets_ReadEachOther_AlsoWithAnotherName()
    {
        var (book, sheet) = Books.Create("=Rates!A1*2");
        Assert.AreEqual("#REF!", sheet.Read("A1"));
        Assert.AreEqual("There is no sheet \u201cRates\u201d.", sheet.GetValue(default).Error!.Reason);
        var edit = book.Edit("Add");
        var rates = edit.AddSheet("rates", SheetColor.Red, 1);
        edit.Set(rates, default, 4);
        edit.Commit();
        Assert.AreEqual("8", sheet.Read("A1"));
        rates.Write("A1", "5");
        Assert.AreEqual("10", sheet.Read("A1"));

        edit = book.Edit("Rename");
        edit.Rename(rates, "My rates");
        edit.Commit();
        Assert.AreEqual("='My rates'!A1*2", sheet.GetEditText(default));
        Assert.AreEqual("10", sheet.Read("A1"));
        edit = book.Edit("Remove");
        edit.RemoveSheet(rates);
        edit.Commit();
        Assert.AreEqual("#REF!", sheet.Read("A1"));
        book.History.Undo();
        Assert.AreEqual("10", sheet.Read("A1"));
        book.History.Undo();
        Assert.AreEqual("=Rates!A1*2", sheet.GetEditText(default));
        Assert.AreEqual("10", sheet.Read("A1"));
    }

    [TestMethod]
    public void AWholeColumn_HasALook_AndCostsNothing()
    {
        var (book, sheet) = Books.Create("1  2");
        using var edit = book.Edit("Look");
        edit.SetLook(sheet, Books.At("A1"), CellLook.Default with { IsBold = true });
        edit.ChangeLook(sheet, CellRange.Rows(4, 1), static (_, look) => look with { Ground = SheetColor.Yellow });
        edit.ChangeLook(sheet, CellRange.Columns(0, 1), static (_, look) => look with { Number = new NumberLook(NumberKind.Percent) });
        edit.Commit();
        Assert.AreEqual("100%", sheet.GetText(default));
        Assert.IsTrue(sheet.GetLook(default).IsBold);
        Assert.AreEqual(NumberKind.Percent, sheet.GetLook(new CellPosition(900_000, 0)).Number.Kind);
        var crossing = sheet.GetLook(new CellPosition(4, 0));
        Assert.AreEqual((SheetColor.Yellow, NumberKind.Percent), (crossing.Ground, crossing.Number.Kind));
        Assert.AreEqual(SheetColor.Yellow, sheet.GetLook(new CellPosition(4, 500)).Ground);
        Assert.AreEqual(3, sheet.Count);
        book.History.Undo();
        Assert.AreEqual(CellLook.Default, sheet.GetLook(new CellPosition(900_000, 0)));
        Assert.AreEqual(2, sheet.Count);
    }

    [TestMethod]
    public void TheStore_AgreesWithAPlainTable()
    {
        const int Rows = 130;
        const int Columns = 50;
        var random = new Random(30);
        var store = new CellStore();
        var table = new bool[Rows, Columns];
        for (var step = 0; step < 4000; step++)
        {
            var cell = new CellPosition(random.Next(Rows), random.Next(Columns) / (random.Next(3) + 1));
            var isFilled = random.Next(step % 1000 < 500 ? 2 : 6) == 0;
            store.Set(cell, isFilled ? new CellContent(step, null, null) : random.Next(4) == 0 ? new CellContent(default, null, CellLook.Default) : default);
            table[cell.Row, cell.Column] = isFilled;
            var start = new CellPosition(random.Next(Rows), random.Next(Columns));
            foreach (var direction in Enum.GetValues<CellDirection>())
            {
                foreach (var toFilled in new[] { true, false })
                {
                    Assert.AreEqual(Find(start, direction, toFilled), store.FindEdge(start, direction, toFilled, direction is CellDirection.Up or CellDirection.Down ? Rows : Columns), $"{step}: {start} {direction} {toFilled}");
                }
            }

            if (step % 100 == 0)
            {
                var range = new CellRange(random.Next(60), random.Next(20), random.Next(1, 60), random.Next(1, 30));
                var expected = from row in Enumerable.Range(range.Row, range.RowCount) from column in Enumerable.Range(range.Column, range.ColumnCount) where table[row, column] select new CellPosition(row, column);
                CollectionAssert.AreEquivalent(expected.ToArray(), store.GetCells(range).Where(static pair => pair.Content.IsFilled).Select(static pair => pair.Cell).ToArray());
                var filled = (from row in Enumerable.Range(0, Rows) from column in Enumerable.Range(0, Columns) where table[row, column] select (row, column)).ToArray();
                Assert.AreEqual(filled.Length == 0 ? null : new CellRange(0, 0, filled.Max(static cell => cell.row) + 1, filled.Max(static cell => cell.column) + 1), store.UsedRange);
            }
        }

        CellPosition? Find(CellPosition start, CellDirection direction, bool toFilled)
        {
            var (row, column) = direction switch { CellDirection.Up => (-1, 0), CellDirection.Down => (1, 0), CellDirection.Start => (0, -1), _ => (0, 1) };
            for (var (r, c) = (start.Row + row, start.Column + column); r >= 0 && r < Rows && c >= 0 && c < Columns; r += row, c += column)
            {
                if (table[r, c] == toFilled)
                {
                    return new CellPosition(r, c);
                }
            }

            return null;
        }
    }

    [TestMethod]
    public void ALongChain_NeedsNoDeepStack_AndRunningSumsAreFastEnough()
    {
        var (book, sheet) = Books.Create("1");
        using (var edit = book.Edit("Fill"))
        {
            for (var row = 1; row < 20_000; row++)
            {
                Assert.IsTrue(Formula.TryParse($"A{row}+1", out var formula, out _));
                edit.Set(sheet, new CellPosition(row, 0), default, formula);
            }

            for (var row = 0; row < 2_000; row++)
            {
                Assert.IsTrue(Formula.TryParse($"SUM(A$1:A{row + 1})", out var formula, out _));
                edit.Set(sheet, new CellPosition(row, 1), default, formula);
            }

            edit.Commit();
        }

        Assert.AreEqual("20000", sheet.Read("A20000"));
        var clock = Stopwatch.StartNew();
        sheet.Write("A1", "2");
        Console.WriteLine($"{book.LastCalculated} formulas in {clock.Elapsed.TotalMilliseconds:0} ms");
        Assert.AreEqual(21_999, book.LastCalculated);
        Assert.AreEqual("20001", sheet.Read("A20000"));
        Assert.AreEqual((2000d * 2003 / 2).ToString(System.Globalization.CultureInfo.InvariantCulture), sheet.Read("B2000"));
    }

    [TestMethod]
    [DoNotParallelize]
    public void AnEmptySheet_CostsNothing_AndAFilledOneLittle()
    {
        var (book, sheet) = Books.Create();
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var large = new Sheet(book, "Large", SheetColor.None);
        var empty = GC.GetTotalMemory(forceFullCollection: true) - before;
        for (var i = 0; i < 100_000; i++)
        {
            large.Cells.Set(new CellPosition(i / 10, i % 10), new CellContent(i, null, null));
        }

        var filled = GC.GetTotalMemory(forceFullCollection: true) - before;
        Console.WriteLine($"Empty: {empty:N0} bytes. 100,000 numbers: {filled / 1e6:0.0} MB");
        Assert.IsLessThan(100_000, empty);
        Assert.IsLessThan(15_000_000, filled);
        GC.KeepAlive(large);
        GC.KeepAlive(sheet);
    }
}
