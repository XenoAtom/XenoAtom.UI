// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using Sheets.Model;

namespace Sheets.Tests;

/// <summary>Files with cells as texts.</summary>
[TestClass]
public sealed class CsvTests
{
    private static Sheet Open(byte[] data, out char separator)
    {
        var (book, _) = Books.Create();
        var rows = CsvFile.Read(data, out separator);
        return CsvFile.Create(book, "File", rows, CsvFile.GuessCulture(rows, separator));
    }

    private static Sheet Open(string text) => Open(Encoding.UTF8.GetBytes(text), out _);

    [TestMethod]
    [DataRow("a,b\n1.5,x\n", ',')]
    [DataRow("a;b\n1,5;x\n", ';')]
    [DataRow("a\tb\r\n1,5\tx, y and z\r\n2,5\tx", '\t')]
    public void TheSeparatorAndTheNumbers_AreFound(string text, char expected)
    {
        var sheet = Open(Encoding.UTF8.GetBytes(text), out var separator);
        Assert.AreEqual(expected, separator);
        Assert.AreEqual(1.5, sheet.GetValue(Books.At("A2")).Number);
        Assert.AreEqual("b", sheet.Read("B1"));
    }

    [TestMethod]
    public void QuotedCells_CanHaveEverything()
    {
        var sheet = Open("name,note\n\"Smith, Anna\",\"She said \"\"yes\"\"\nand left\"\n\"\",\"open, to the end");
        Assert.AreEqual("Smith, Anna", sheet.Read("A2"));
        Assert.AreEqual("She said \"yes\"\nand left", sheet.Read("B2"));
        Assert.IsTrue(sheet.GetContent(Books.At("A3")).IsEmpty);
        Assert.AreEqual("open, to the end", sheet.Read("B3"));
    }

    [TestMethod]
    public void WhatIsNoNumber_StaysAsItIs()
    {
        var sheet = Open("zip,account,sum,day,code\n01234,12345678901234567,=1+1,2026-03-01,'x");
        Assert.AreEqual("01234", sheet.GetValue(Books.At("A2")).Text);
        Assert.AreEqual("12345678901234567", sheet.GetValue(Books.At("B2")).Text);
        Assert.AreEqual("=1+1", sheet.GetValue(Books.At("C2")).Text);
        Assert.IsNull(sheet.GetFormula(Books.At("C2")));
        Assert.AreEqual(NumberKind.Date, sheet.GetLook(Books.At("D2")).Number.Kind);
        Assert.AreEqual("'x", sheet.GetValue(Books.At("E2")).Text);
        Assert.AreEqual(1, sheet.Frozen.Rows);
    }

    [TestMethod]
    public void OtherEncodings_AreRead()
    {
        Assert.AreEqual("Zürich", Open([.. Encoding.Unicode.Preamble, .. Encoding.Unicode.GetBytes("Zürich,1")], out _).Read("A1"));
        Assert.AreEqual("Zürich", Open(Encoding.Latin1.GetBytes("Zürich,1"), out _).Read("A1"));
        Assert.AreEqual("Zürich", Open([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes("Zürich,1")], out _).Read("A1"));
    }

    [TestMethod]
    public void AnEmptyFile_IsAnEmptySheet() => Assert.AreEqual(0, Open("").Count);

    [TestMethod]
    [DataRow(',', "en-US")]
    [DataRow(';', "de-DE")]
    [DataRow('\t', "fr-FR")]
    public void WhatIsWritten_IsReadAgain(char separator, string culture)
    {
        var (_, sheet) = Books.Create("Name  Sum\nSmith, \"A\"; B  1234.5678\n.  .  =B2*2\n2026-03-01");
        var data = CsvFile.Write(sheet, new CsvLook(separator, IsAsShown: false), CultureInfo.GetCultureInfo(culture));
        var read = Open(data, out var found);
        Assert.AreEqual(separator, found);
        foreach (var cell in (string[])["A1", "B1", "A2", "B2", "C2", "A3", "C3", "A4"])
        {
            Assert.AreEqual(sheet.GetValue(Books.At(cell)), read.GetValue(Books.At(cell)), cell);
        }
    }

    [TestMethod]
    public void AllRows_HaveTheSameNumberOfCells()
    {
        var (_, sheet) = Books.Create(".  1\n\n.  .  3");
        var text = Encoding.UTF8.GetString(CsvFile.Write(sheet, new CsvLook(',', IsAsShown: true), CultureInfo.InvariantCulture)).TrimStart('\uFEFF');
        Assert.AreEqual(",1,\r\n,,\r\n,,3\r\n", text);
    }
}
