// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;

namespace Sheets.Tests;

/// <summary>What somebody does in the cells, with the keys and the pointer.</summary>
[TestClass]
public sealed class WriteTests
{
    private static SheetsBench Open(string block) => new(create: () => Books.Create(block).Book);

    private static void Select(SheetsBench bench, string range)
        => bench.App.Run(() => Assert.IsTrue(bench.View.GoTo(range)));

    private static void Copy(SheetsBench bench, string from, string to, Key key = Key.C)
    {
        Select(bench, from);
        bench.App.PressKey(key, KeyModifiers.Control);
        Select(bench, to);
        bench.App.PressKey(Key.V, KeyModifiers.Control);
    }

    [TestMethod]
    public void WhatIsTyped_IsANumberADateOrAText_AndGetsItsLook()
    {
        using var bench = Open("");
        var sheet = bench.View.Sheet;
        foreach (var text in (string[])["12.5", "€1,200", "12%", "2026-03-01", "Rent", "=A1*2", "=SUM(A1:A2"])
        {
            bench.App.Type(text);
            bench.App.PressKey(Key.Enter);
        }

        Assert.AreEqual("12.5", sheet.GetText(Books.At("A1")));
        Assert.AreEqual("€1,200", sheet.GetText(Books.At("A2")));
        Assert.AreEqual(.12, sheet.GetValue(Books.At("A3")).Number, 1e-9);
        Assert.AreEqual(NumberKind.Date, sheet.GetLook(Books.At("A4")).Number.Kind);
        Assert.AreEqual(CellValueKind.Text, sheet.GetValue(Books.At("A5")).Kind);
        Assert.AreEqual("25", sheet.GetText(Books.At("A6")));

        // The bracket at the end was left out.
        Assert.AreEqual("=SUM(A1:A2)", sheet.GetEditText(Books.At("A7")));
        Assert.AreEqual("1212.5", sheet.Read("A7"));
    }

    [TestMethod]
    public void WhatIsTyped_ReplacesACell_AlsoWhileATool_ListensToTheChanges()
    {
        using var bench = Open("3180");
        using var listening = bench.App.Inspector.Changes.Listen();
        bench.App.Type("3900");
        bench.App.PressKey(Key.Enter);
        Assert.AreEqual("3900", bench.View.Sheet.GetEditText(Books.At("A1")));
    }

    [TestMethod]
    public void AWrongFormula_StaysOpen_AndSaysWhy()
    {
        using var bench = Open("");
        bench.App.Type("=1+*2");
        bench.App.PressKey(Key.Enter);
        Assert.IsTrue(bench.Grid.IsEditing);
        Assert.IsNull(bench.Book.History.UndoName);
        bench.App.PressKey(Key.Escape);
        bench.App.PressKey(Key.Escape);
        Assert.IsFalse(bench.Grid.IsEditing);
        Assert.IsTrue(bench.View.Sheet.GetContent(default).IsEmpty);
    }

    [TestMethod]
    public void Filling_CountsOn_AndFormulasGoAlong()
    {
        using var bench = Open("1  Jan  =A1*10  5\n2  Feb  =A2*10  7");
        bench.App.Run(() =>
        {
            bench.Grid.Selection.Set(new CellRange(0, 0, 2, 4));
            Assert.IsTrue(bench.Grid.Fill(new CellRange(0, 0, 4, 4)));
        });
        var sheet = bench.View.Sheet;
        Assert.AreEqual("3 4", $"{sheet.Read("A3")} {sheet.Read("A4")}");
        Assert.AreEqual("Mar Apr", $"{sheet.Read("B3")} {sheet.Read("B4")}");
        Assert.AreEqual("=A4*10", sheet.GetEditText(Books.At("C4")));
        Assert.AreEqual("9 11", $"{sheet.Read("D3")} {sheet.Read("D4")}");
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.IsTrue(sheet.GetContent(Books.At("A3")).IsEmpty);
        bench.App.PressKey(Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.AreEqual("40", sheet.Read("C4"));
    }

    [TestMethod]
    public void ACopy_TakesTheLookAndTheFormula_WithItsReferencesShifted()
    {
        using var bench = Open("2  3  =A1*B1\n4  5");
        var sheet = bench.View.Sheet;
        Select(bench, "C1");
        bench.App.PressKey(Key.B, KeyModifiers.Control);
        Assert.IsTrue(sheet.GetLook(Books.At("C1")).IsBold);
        Copy(bench, "C1", "C2");
        Assert.AreEqual("=A2*B2", sheet.GetEditText(Books.At("C2")));
        Assert.AreEqual("20", sheet.Read("C2"));
        Assert.IsTrue(sheet.GetLook(Books.At("C2")).IsBold);
    }

    [TestMethod]
    public void TextOfAnotherSpreadsheet_IsRead_AndOursIsWrittenForIt()
    {
        using var bench = Open("Rent  1200\nFood  =B1/2");
        var sheet = bench.View.Sheet;
        Select(bench, "A1:B2");
        bench.App.PressKey(Key.C, KeyModifiers.Control);
        Assert.AreEqual("Rent\t1200\nFood\t600", bench.App.System.Clipboard.Text!.ReplaceLineEndings("\n").TrimEnd('\n'));

        bench.App.System.Clipboard.Text = "Name\t€50\r\n=1+1\t=NOSUCH(\r\n";
        Select(bench, "D1");
        bench.App.PressKey(Key.V, KeyModifiers.Control);
        Assert.AreEqual("Name", sheet.Read("D1"));
        Assert.AreEqual(50, sheet.GetValue(Books.At("E1")).Number);
        Assert.AreEqual(NumberKind.Money, sheet.GetLook(Books.At("E1")).Number.Kind);
        Assert.AreEqual("2", sheet.Read("D2"));
        Assert.AreEqual("=NOSUCH(", sheet.Read("E2"));
    }

    [TestMethod]
    public void WhatIsMoved_IsFollowedByAllFormulas()
    {
        using var bench = Open("1  2  =SUM(A1:B1)  =A1");
        var sheet = bench.View.Sheet;
        Copy(bench, "A1:B1", "A5", Key.X);
        Assert.IsTrue(sheet.GetContent(Books.At("A1")).IsEmpty);
        Assert.AreEqual("=SUM(A5:B5)", sheet.GetEditText(Books.At("C1")));
        Assert.AreEqual("=A5", sheet.GetEditText(Books.At("D1")));
        Assert.AreEqual("3", sheet.Read("C1"));
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("=SUM(A1:B1)", sheet.GetEditText(Books.At("C1")));
        Assert.AreEqual("1", sheet.Read("A1"));
    }

    [TestMethod]
    public void AFormula_MovesToAnotherSheet_AndStillReadsItsCells()
    {
        using var bench = Open("1  2  =A1+B1\n=C1*2");
        var main = bench.View.Sheet;
        Select(bench, "B1:C1");
        bench.App.PressKey(Key.X, KeyModifiers.Control);
        bench.App.Run(bench.View.AddSheet);
        var other = bench.View.Sheet;
        Assert.AreNotSame(main, other);
        bench.App.Run(() => bench.Grid.Focus());
        bench.App.PressKey(Key.V, KeyModifiers.Control);

        // A1 stayed in the first sheet, B1 came along.
        Assert.AreEqual("=Main!A1+A1", other.GetEditText(Books.At("B1")));
        Assert.AreEqual("3", other.Read("B1"));
        Assert.AreEqual("='Sheet 2'!B1*2", main.GetEditText(Books.At("A2")));
        Assert.AreEqual("6", main.Read("A2"));
    }

    [TestMethod]
    public void AFormula_TakesCellsOfAnotherSheet_WithClicks()
    {
        using var bench = Open("3\n4");
        var main = bench.View.Sheet;
        bench.App.Run(bench.View.AddSheet);
        var other = bench.View.Sheet;
        bench.App.Run(() => bench.Grid.Focus());
        bench.App.Type("=SUM(");
        bench.App.Find(XenoAtom.UI.Accessibility.Role.Tab, "Main").Click();
        Assert.IsTrue(bench.Grid.IsEditing);
        Assert.AreSame(main, bench.View.Sheet);
        PointF64 At(CellPosition cell)
        {
            var (bounds, origin) = (bench.Grid.GetBounds(new CellRange(cell))!.Value, bench.Grid.GetPositionInWindow());
            return new PointF64(origin.X + ((bounds.Left + bounds.Right) / 2), origin.Y + ((bounds.Top + bounds.Bottom) / 2));
        }

        bench.App.MovePointer(At(Books.At("A1")));
        bench.App.PointerDown();
        bench.App.MovePointer(At(Books.At("A2")));
        bench.App.PointerUp();
        bench.App.PressKey(Key.Enter);
        Assert.IsFalse(bench.Grid.IsEditing);
        Assert.AreEqual("=SUM(Main!A1:A2)", other.GetEditText(default));
        Assert.AreEqual("7", other.Read("A1"));
        Assert.AreSame(other, bench.View.Sheet, "Who has written goes back to where that was.");
    }

    [TestMethod]
    public void Sum_ReadsTheNumbersAbove_AndASelectionGetsOneBelow()
    {
        using var bench = Open("1  10\n2  20");
        var sheet = bench.View.Sheet;
        Select(bench, "A3");
        bench.App.Run(() => bench.Window.Actions.Sum.Execute());
        Assert.AreEqual("=SUM(A1:A2)", ((CellTextEditor)bench.Grid.Editor!).Text);
        bench.App.PressKey(Key.Escape);
        Select(bench, "A1:B2");
        bench.App.Run(() => bench.Window.Actions.Sum.Execute());
        Assert.AreEqual("3 30", $"{sheet.Read("A3")} {sheet.Read("B3")}");
    }

    [TestMethod]
    public void ASheetThatIsAdded_GoesAwayWithUndo()
    {
        using var bench = Open("1");
        bench.App.Run(bench.View.AddSheet);
        Assert.AreEqual(2, bench.Window.Tabs.Tabs.Count);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual(1, bench.Window.Tabs.Tabs.Count);
        Assert.AreEqual("Main", bench.View.Sheet.Name);
    }

    [TestMethod]
    public void Merging_KeepsTheFirstCell_AndIsTakenBack()
    {
        using var bench = Open("1  2");
        var sheet = bench.View.Sheet;
        Select(bench, "A1:B1");
        bench.App.Run(bench.View.ToggleMerged);
        Assert.IsTrue(bench.View.IsMerged);
        Assert.AreEqual("A1", bench.View.SelectionName);
        Assert.IsTrue(sheet.GetContent(Books.At("B1")).IsEmpty);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("2", sheet.Read("B1"));
        Assert.IsNull(sheet.Merges.Find(default));
    }

    [TestMethod]
    public void TheFieldForNames_GoesToCells_AndSaysWhenThereAreNone()
    {
        using var bench = Open("1");
        var field = bench.App.Find(XenoAtom.UI.Accessibility.Role.TextBox, "Name of the cells");
        field.Click();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.Type("c7:d9");
        bench.App.PressKey(Key.Enter);
        Assert.AreEqual("C7:D9", bench.View.SelectionName);
        Assert.IsTrue(bench.Grid.IsFocused);
        field.Click();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.Type("nowhere");
        bench.App.PressKey(Key.Enter);
        Assert.AreEqual("C7:D9", bench.View.SelectionName);
    }
}
