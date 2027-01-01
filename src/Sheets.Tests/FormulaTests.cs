// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

[TestClass]
public class FormulaTests
{
    [TestMethod]
    [DataRow("1+2*3", "7")]
    [DataRow("(1+2)*3", "9")]
    [DataRow("2^3^2", "64", DisplayName = "From left to right, as in other spreadsheets")]
    [DataRow("-2^2", "4", DisplayName = "The sign belongs to the number, as in other spreadsheets")]
    [DataRow("10-4-3", "3")]
    [DataRow("50%+1", "1.5")]
    [DataRow("1/0", "#DIV/0!")]
    [DataRow(".5*2e2", "100")]
    [DataRow("\"a\"&1+1&\"\"\"\"", "a2\"")]
    [DataRow("1=1", "TRUE")]
    [DataRow("\"a\"=\"A\"", "TRUE")]
    [DataRow("2>10", "FALSE")]
    [DataRow("\"x\"+1", "#VALUE!")]
    [DataRow("\"12\"+1", "13")]
    [DataRow("0.1+0.2", "0.3")]
    [DataRow("SUM(A1:A4)", "6")]
    [DataRow("sum(a1:a4;10)", "16")]
    [DataRow("SUM(A:A)", "6")]
    [DataRow("SUM(1:2)", "10", DisplayName = "Two whole rows")]
    [DataRow("SUM(\"x\")", "#VALUE!")]
    [DataRow("AVERAGE(A1:A4)", "2")]
    [DataRow("AVERAGE(D1:D9)", "#DIV/0!")]
    [DataRow("MIN(A1:B4)", "1")]
    [DataRow("MAX(A1:B4,20)", "20")]
    [DataRow("COUNT(A1:B4)", "6")]
    [DataRow("COUNTA(A1:B4)", "7")]
    [DataRow("COUNTIF(A1:A4,\">1\")", "2")]
    [DataRow("COUNTIF(A1:A4,2)", "1")]
    [DataRow("COUNTIF(A1:A4,\"title\")", "1")]
    [DataRow("SUMIF(A1:A4,\">=2\",B1:B4)", "5")]
    [DataRow("SUMIF(A1:A4,\"<>2\")", "4")]
    [DataRow("IF(A1=1,\"one\",1/0)", "one")]
    [DataRow("IF(A1=2,1)", "FALSE")]
    [DataRow("IFERROR(1/0,\"none\")", "none")]
    [DataRow("AND(TRUE,1,A1:A3)", "TRUE")]
    [DataRow("OR(FALSE,0)", "FALSE")]
    [DataRow("NOT(0)", "TRUE")]
    [DataRow("ROUND(2.5)", "3")]
    [DataRow("ROUND(-1234.567,-2)", "-1200")]
    [DataRow("ABS(-3)", "3")]
    [DataRow("CONCAT(A4,\" \",A1:B2)", "title 1423")]
    [DataRow("C7", "0", DisplayName = "An empty cell alone")]
    [DataRow("A1:A4", "#VALUE!")]
    [DataRow("Other!A1", "#REF!")]
    [DataRow("10^400", "#NUM!")]
    public void AFormula_HasItsResult(string formula, string expected)
    {
        var (_, sheet) = Books.Create("1  4\n2  3\n3  2\ntitle  -");
        Assert.AreEqual(expected, sheet.Calculate(formula));
    }

    [TestMethod]
    [DataRow("", "Write something after the equals sign.")]
    [DataRow("1+", "The end of the formula is missing.")]
    [DataRow("(1+2", "A closing bracket is missing.")]
    [DataRow("1+2)", "There is a closing bracket too many.")]
    [DataRow("SUM()", "SUM is written as SUM(numbers\u2026).")]
    [DataRow("SUMM(A1)", "There is no function SUMM.")]
    [DataRow("food", "\u201cFOOD\u201d is no cell and no function. A text stands between quotes.")]
    [DataRow("SUM", "SUM needs brackets, such as SUM().")]
    [DataRow("\"abc", "The closing quote of a text is missing.")]
    [DataRow("1 2", "Something is missing before \u201c2\u201d.")]
    [DataRow("*2", "A value is missing before \u201c*\u201d.")]
    [DataRow("A1?", "Something is missing before \u201c?\u201d.")]
    public void AMistake_IsSaidInWords(string text, string expected)
    {
        Assert.IsFalse(Formula.TryParse(text, out _, out var error));
        Assert.AreEqual(expected, error);
    }

    [TestMethod]
    [DataRow("sum(a1:b2)+c3", "SUM(A1:B2)+C3")]
    [DataRow("if(true;'my sheet'!$a$1;budget!b2)", "IF(TRUE,'my sheet'!$A$1,budget!B2)")]
    [DataRow("sum( a1 , \"a;b\" )", "SUM( A1 , \"a;b\" )")]
    public void Names_AreWrittenInOneWay(string text, string expected)
    {
        Assert.IsTrue(Formula.TryParse(text, out var formula, out var error), error);
        Assert.AreEqual(expected, formula.Text);
    }

    [TestMethod]
    [DataRow("A1+$A1+A$1+$A$1", 2, 1, "B3+$A3+B$1+$A$1")]
    [DataRow("SUM(A1:B2,C:C,3:3)", 1, 1, "SUM(B2:C3,D:D,4:4)")]
    [DataRow("SUM(B$2:B5)", 1, 0, "SUM(B$2:B6)")]
    [DataRow("B2+A1", -1, 0, "B1+#REF!")]
    [DataRow("'a b'!Z9&\"A1\"", 0, 1, "'a b'!AA9&\"A1\"")]
    public void References_GoWithTheFormula(string text, int rows, int columns, string expected)
    {
        Assert.IsTrue(Formula.TryParse(text, out var formula, out _));
        var shifted = formula.Shift(rows, columns);
        Assert.AreEqual(expected, shifted.Text);
        foreach (var reference in shifted.References)
        {
            Assert.AreEqual(reference.ToString(), shifted.Text.Substring(reference.Start, reference.Length));
            Assert.IsTrue(FormulaReference.TryRead(reference.ToString(), 0, out var again));
            Assert.AreEqual(again!.Range, reference.Range);
        }
    }

    [TestMethod]
    public void ADeepFormula_IsRefused_AndNoStackEnds()
    {
        Assert.IsFalse(Formula.TryParse(new string('(', 50_000) + "1" + new string(')', 50_000), out _, out var error));
        Assert.AreEqual("This formula is too deep.", error);
        Assert.IsFalse(Formula.TryParse(new string('-', 50_000) + "1", out _, out error));
        Assert.AreEqual("This formula is too deep.", error);
        Assert.IsTrue(Formula.TryParse(string.Join('+', Enumerable.Repeat("1", 2000)), out _, out error), error);
    }

    [TestMethod]
    [DataRow("12", CellValueKind.Number, 12, "12")]
    [DataRow("1,234.5", CellValueKind.Number, 1234.5, "1234.5")]
    [DataRow("1,5", CellValueKind.Text, 0, "1,5")]
    [DataRow("-3e2", CellValueKind.Number, -300, "-300")]
    [DataRow("12.5%", CellValueKind.Number, .125, "12.5%")]
    [DataRow("7%", CellValueKind.Number, .07, "7%")]
    [DataRow("$1,200", CellValueKind.Number, 1200, "1200")]
    [DataRow("2027-01-01", CellValueKind.Number, 46388, "01/01/2027")]
    [DataRow("true", CellValueKind.Truth, 1, "TRUE")]
    [DataRow("'12", CellValueKind.Text, 0, "'12")]
    [DataRow("'=x", CellValueKind.Text, 0, "'=x")]
    [DataRow("Rent", CellValueKind.Text, 0, "Rent")]
    [DataRow("NaN", CellValueKind.Text, 0, "NaN")]
    public void AnInput_IsRead_AndWrittenAgain(string text, CellValueKind kind, double number, string written)
    {
        var (value, look) = InputReader.Read(text, CultureInfo.InvariantCulture);
        Assert.AreEqual(kind, value.Kind);
        Assert.AreEqual(number, value.Number, 1e-12);
        var again = InputReader.Write(value, look ?? default, CultureInfo.InvariantCulture);
        Assert.AreEqual(written, again);
        Assert.AreEqual(value, InputReader.Read(again, CultureInfo.InvariantCulture).Value);
    }

    [TestMethod]
    [DataRow(NumberKind.General, 0, 1234567.891, "1234567.891")]
    [DataRow(NumberKind.General, 0, 1e20, "1E+20")]
    [DataRow(NumberKind.Number, 2, -1234.5, "-1,234.50")]
    [DataRow(NumberKind.Money, 2, -1234.5, "-\u20ac1,234.50")]
    [DataRow(NumberKind.Money, 0, -.2, "\u20ac0")]
    [DataRow(NumberKind.Percent, 1, .1234, "12.3%")]
    [DataRow(NumberKind.Date, 0, 46388, "01/01/2027")]
    public void ANumber_IsWrittenAsItsLookSays(NumberKind kind, int decimals, double value, string expected)
    {
        Span<char> text = stackalloc char[64];
        var length = new NumberLook(kind, decimals, "\u20ac").Write(value, CultureInfo.InvariantCulture, text);
        Assert.AreEqual(expected, text[..length].ToString());
    }

    [TestMethod]
    public void NamesOfCells_GoBothWays()
    {
        foreach (var column in new[] { 0, 25, 26, 51, 701, 702, 999 })
        {
            Assert.AreEqual(new CellPosition(6, column), Books.At(CellName.Of(new CellPosition(6, column))));
        }

        Assert.AreEqual("ALL", CellName.OfColumn(999));
        Assert.AreEqual("B:D", CellName.Of(CellRange.Columns(1, 3)));
        Assert.AreEqual("3:3", CellName.Of(CellRange.Rows(2, 1)));
        Assert.AreEqual("B2:C4", CellName.Of(new CellRange(1, 1, 3, 2)));
    }
}
