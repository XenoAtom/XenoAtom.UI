// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text;
using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Input;
using XenoAtom.UI.Testing;
using XenoAtom.UI.Tests;

namespace Sheets.Tests;

/// <summary>What somebody does with whole rows, sheets and files in the window.</summary>
[TestClass]
public sealed class SheetsWorkTests
{
    private static SheetsBench Open(string block) => new(create: () => Books.Create(block).Book);

    private static void Run(SheetsBench bench, Command command)
    {
        Assert.IsTrue(command.IsEnabled, command.Text);
        bench.App.Run(() => _ = command.Execute(bench.Grid));
    }

    [TestMethod]
    public void AsManyRowsAsAreSelected_ComeBeforeThem_AndGo()
    {
        using var bench = Open("1\n2\n3\n=SUM(A1:A3)");
        var (sheet, actions) = (bench.View.Sheet, bench.Window.Actions);
        bench.App.Run(() => bench.Grid.Selection.Set(new CellRange(1, 0, 2, 1)));
        Run(bench, actions.InsertRows);
        Assert.AreEqual("=SUM(A1:A5)", sheet.GetEditText(Books.At("A6")));
        Assert.AreEqual(CellRange.Rows(1, 2), bench.Grid.Selection.Ranges.Single());
        bench.App.Type("10");
        bench.App.PressKey(Key.Enter);
        Assert.AreEqual("16", sheet.Read("A6"));

        bench.App.Run(() => bench.Grid.Selection.Set(new CellRange(1, 0, 3, 1)));
        Run(bench, actions.RemoveRows);
        Assert.AreEqual("=SUM(A1:A2)", sheet.GetEditText(Books.At("A3")));
        Assert.AreEqual("4", sheet.Read("A3"));
        for (var i = 0; i < 3; i++)
        {
            bench.App.PressKey(Key.Z, KeyModifiers.Control);
        }

        Assert.AreEqual("=SUM(A1:A3)", sheet.GetEditText(Books.At("A4")));

        // Whole columns are no rows that can go.
        bench.App.Run(() => bench.Grid.Selection.Set(CellRange.Columns(0, 1)));
        Assert.IsFalse(actions.RemoveRows.IsEnabled);
        Run(bench, actions.InsertColumns);
        Assert.AreEqual("3", sheet.Read("B3"));
    }

    [TestMethod]
    public void AColumn_IsDraggedByItsTitle_AndAStepBackBringsIt()
    {
        using var bench = Open("1  2  3  =A1*10");
        var sheet = bench.View.Sheet;
        bench.App.Run(() => bench.Grid.Selection.Set(CellRange.Columns(0, 1)));
        var (from, to) = (bench.Grid.GetBounds(new CellRange(0, 0, 1, 1))!.Value, bench.Grid.GetBounds(new CellRange(0, 2, 1, 1))!.Value);
        var origin = bench.Grid.GetPositionInWindow();
        bench.App.MovePointer(new PointF64(origin.X + from.Center.X, origin.Y + 10));
        bench.App.PointerDown();
        bench.App.MovePointer(new PointF64(origin.X + to.Center.X, origin.Y + 10));
        bench.App.MovePointer(new PointF64(origin.X + to.Right - 12, origin.Y + 10));
        bench.App.PointerUp();
        Assert.AreEqual("2 3 1 10", string.Join(' ', ((string[])["A1", "B1", "C1", "D1"]).Select(sheet.Read)));
        Assert.AreEqual("=C1*10", sheet.GetEditText(Books.At("D1")));
        Assert.AreEqual("Move a column", bench.Book.History.UndoName);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("=A1*10", sheet.GetEditText(Books.At("D1")));
    }

    [TestMethod]
    public void OneCellOfAList_SortsAllOfIt()
    {
        using var bench = Open("Name  Age\nCarl  30\nAnna  41\nBob  7\n\nApart  1");
        bench.App.Run(() => bench.View.GoTo("B3"));
        Run(bench, bench.Window.Actions.SortUp);
        var sheet = bench.View.Sheet;
        Assert.AreEqual("Name Bob Carl Anna Apart", string.Join(' ', ((string[])["A1", "A2", "A3", "A4", "A6"]).Select(sheet.Read)));
    }

    [TestMethod]
    public void ASheet_GetsAnotherName_AndFormulasFollow()
    {
        using var bench = Open("5");
        bench.App.Run(bench.View.AddSheet);
        bench.View.Sheet.Write("A1", "=Main!A1*2");
        var main = bench.Book.Sheets[0];
        bench.App.Run(() => _ = bench.View.RenameAsync(main));
        bench.App.FinishMotion();
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.Type(bench.View.Sheet.Name);
        Assert.IsFalse(bench.App.Find(Role.Button, "Rename").IsEnabled);
        bench.App.PressKey(Key.A, KeyModifiers.Control);
        bench.App.Type("My plan");
        bench.App.PressKey(Key.Enter);
        bench.App.FinishMotion();
        Assert.AreEqual("My plan", main.Name);
        Assert.AreEqual("='My plan'!A1*2", bench.View.Sheet.GetEditText(default));
        Assert.AreEqual("10", bench.View.Sheet.Read("A1"));
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreEqual("=Main!A1*2", bench.Book.Sheets[1].GetEditText(default));
    }

    [TestMethod]
    public void ADeletedSheet_ComesBack()
    {
        using var bench = new SheetsBench();
        var (book, first) = (bench.Book, bench.Book.Sheets[0]);
        bench.App.Run(() => bench.View.RemoveSheet(first));
        Assert.AreEqual(2, bench.Window.Tabs.Tabs.Count);
        Assert.AreSame(book.Sheets[0], bench.View.Sheet);
        bench.App.PressKey(Key.Z, KeyModifiers.Control);
        Assert.AreSame(first, bench.View.Sheet);
        Assert.AreEqual(3, bench.Window.Tabs.Tabs.Count);
        bench.App.PressKey(Key.Z, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.IsFalse(book.Sheets.Contains(bench.View.Sheet) && ReferenceEquals(bench.View.Sheet, first));
        bench.App.Run(() => bench.View.RemoveSheet(book.Sheets[0]));
        bench.App.Run(() => bench.View.RemoveSheet(book.Sheets[0]));
        Assert.AreEqual(1, book.Sheets.Count);
    }

    [TestMethod]
    public void AFile_BecomesASheet_AndASheetBecomesAFile()
    {
        var folder = Directory.CreateTempSubdirectory("sheets-");
        try
        {
            using var bench = Open("1");
            var file = Path.Combine(folder.FullName, "trips.csv");
            File.WriteAllText(file, "From,To,Distance\nParis,\"Lyon, Part-Dieu\",465.5\nLyon,Turin,311\n");
            Run(bench, bench.Window.Actions.Open);
            bench.App.Run(() => bench.App.System.Dialogs.Answer(file));
            bench.App.WaitUntil(() => bench.Book.Sheets.Count == 2);
            Assert.AreEqual("trips", bench.View.Sheet.Name);
            Assert.AreEqual(465.5, bench.View.Sheet.GetValue(Books.At("C2")).Number);

            bench.View.Sheet.Write("D2", "=C2*2");
            Run(bench, bench.Window.Actions.Save);
            bench.App.FinishMotion();
            bench.App.PressKey(Key.Enter);
            bench.App.FinishMotion();
            var saved = Path.Combine(folder.FullName, "saved.csv");
            bench.App.WaitUntil(() => bench.App.System.Dialogs.Open.Count == 1);
            bench.App.Run(() => bench.App.System.Dialogs.Answer(saved));
            bench.App.WaitUntil(() => !bench.Window.Actions.Save.IsRunning);
            Assert.AreEqual("From,To,Distance,\r\nParis,\"Lyon, Part-Dieu\",465.5,931\r\nLyon,Turin,311,\r\n", File.ReadAllText(saved, Encoding.UTF8));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void TheMenuOfACell_LooksRight()
    {
        using var bench = new SheetsBench(new SizeF64(1100, 760), Theme.Aubade);
        bench.App.Run(() =>
        {
            bench.Grid.Selection.Set(new CellRange(6, 2, 2, 2));
            bench.Window.Actions.CreateMenu().Open(bench.Grid, new PointF64(330, 190));
        });
        bench.App.FinishMotion();
        bench.App.Verify();
    }

    [TestMethod]
    public void TheDialogForAFile_LooksRight()
    {
        using var bench = new SheetsBench(new SizeF64(1100, 760));
        Run(bench, bench.Window.Actions.Save);
        bench.App.FinishMotion();
        bench.App.Verify();
    }

    [TestMethod]
    public void TheMenuOfATab_LooksRight()
    {
        using var bench = new SheetsBench(new SizeF64(1100, 760));
        bench.App.Run(() => bench.Window.Actions.CreateMenu(bench.Book.Sheets[1]).Open(bench.Window.Tabs.Tabs[1]));
        bench.App.FinishMotion();
        bench.App.Verify();
    }
}
