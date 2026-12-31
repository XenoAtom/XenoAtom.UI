// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>The signs of a text at the places of a mask.</summary>
[TestClass]
public sealed class InputMaskTests
{
    private const string Serial = ">AAAA-AAAA-AAAA", Address = "099.099.099.099", Phone = "(000) 000-0000", World = @"+\4\9 0000 099999";

    [TestMethod]
    [DataRow(Serial, "ab12cd34ef56", "AB12-CD34-EF56", true)]
    [DataRow(Serial, "ab12 cd34 ef56", "AB12-CD34-EF56", true)]
    [DataRow(Serial, "AB12-CD34", "AB12-CD34", false)]
    [DataRow(Serial, "ab12cd34ef56gh", "AB12-CD34-EF56", false)]
    [DataRow(Address, "192.168.1.20", "192.168.1.20", true)]
    [DataRow(Address, "192,168,1,20", "192.168.1.20", true)]
    [DataRow(Address, "192 168 1 20", "192.168.1.20", true)]
    [DataRow(Address, "10.0.0", "10.0.0", false)]
    [DataRow(Address, "1..2", "1.2", false)]
    [DataRow(Address, "abc", "", false)]
    [DataRow(Phone, "0301234567", "(030) 123-4567", true)]
    [DataRow(Phone, "030/123 45 67", "(030) 123-4567", true)]
    [DataRow(Phone, "(030) 1", "(030) 1", false)]
    [DataRow(Phone, "\u0660\u0663\u0660", "(030", false)]
    [DataRow(World, "+49 (30) 1234", "+49 3012 34", true)]
    [DataRow(World, "4012", "+49 4012", false)]
    [DataRow("HH:HH:HH", "0a-1B-ff", "0a:1B:ff", true)]
    [DataRow("HH:HH:HH", "0g", "0", false)]
    [DataRow("99/99/99", "1 / 2 / 3", "1/2/3", true)]
    [DataRow("LL-00 kg", "ab12", "ab-12 kg", true)]
    [DataRow(@"\100", "23", "123", true)]
    [DataRow(@"\100", "123", "123", true)]
    [DataRow("", "", "", false)]
    public void AText_GetsTheForm(string mask, string text, string expected, bool isComplete)
    {
        if (mask.Length == 0)
        {
            Assert.ThrowsExactly<ArgumentException>(static () => new InputMask(""));
            Assert.ThrowsExactly<ArgumentException>(static () => new InputMask("--"));
            Assert.ThrowsExactly<ArgumentException>(static () => new InputMask(@"0\"));
            Assert.ThrowsExactly<ArgumentNullException>(static () => new InputMask(null!));
            return;
        }

        var form = new InputMask(mask);
        Assert.AreEqual((expected, isComplete), (form.Format(text, keepsSeparators: true), form.IsComplete(text)));

        // The form of a form is itself.
        Assert.AreEqual(expected, form.Format(expected, keepsSeparators: true));
    }

    [TestMethod]
    [DataRow(Serial, "AB12-CD34", "AB12CD34")]
    [DataRow(Phone, "(030) 123-4567", "0301234567")]
    [DataRow(World, "+49 3012 34", "301234")]
    public void WithoutSeparators_OnlyTheSignsAreThere(string mask, string text, string expected)
        => Assert.AreEqual(expected, new InputMask(mask).Format(text, keepsSeparators: false));

    /// <summary>A caret stands at the <c>|</c>, and what is selected is between two of them. <c>&lt;</c> is backspace and <c>&gt;</c> is delete.</summary>
    [TestMethod]
    [DataRow(Serial, "|", "a", "A|")]
    [DataRow(Serial, "AB12|", "c", "AB12-C|")]
    [DataRow(Serial, "AB12-|", "<", "AB12|")]
    [DataRow(Serial, "AB12-|CD", "<", "AB12|-CD")]
    [DataRow(Serial, "AB1|2-CD", ">", "AB1|C-D")]
    [DataRow(Serial, "AB12|-CD", ">", "AB12|-CD")]
    [DataRow(Serial, "A|B12-CD", "x", "AX|B1-2CD")]
    [DataRow(Serial, "AB1|2-CD34-EF56", "x", null)]
    [DataRow(Serial, "|AB12-CD34-EF56|", "x", "X|")]
    [DataRow(Serial, "AB|12|-CD34-EF56", "xyz", "ABXY|-CD34-EF56")]
    [DataRow(Serial, "A|", "-", null)]
    [DataRow(Serial, "|AB|", "-", null)]
    [DataRow(Address, "10|", ".", "10.|")]
    [DataRow(Address, "10.|", ".", null)]
    [DataRow(Address, "192|", "1", "192.1|")]
    [DataRow(Address, "19|2.168.1.1", "<", "1|2.168.1.1")]
    [DataRow(Address, "1|.168.1.1", "<", "|168.1.1")]
    [DataRow(Phone, "(|0", "<", "|(0")]
    [DataRow(Phone, "(0|", "<", "|")]
    [DataRow(Phone, "|", "(", "(|")]
    [DataRow(World, "|", "4", "+49 4|")]
    [DataRow(World, "+4|", "9", "+49|")]
    [DataRow("00 %", "4|", "2", "42 %|")]
    [DataRow("00 %", "42 %|", "<", "42 |%")]
    [DataRow("00 %", "42| %", "<", "4|")]
    [DataRow("LL-00", "|AB-12", ">", null)]
    [DataRow("LL-00", "|AB|-12", "<", null)]
    [DataRow("LL-00", "|AB-12|", "<", "|")]
    [DataRow(@"+\4\9 0000", "|+49 1234", ">", "|+49 1234")]
    [DataRow(@"+\4\9 0000", "|+49 1|234", "5", "+49 5|234")]
    [DataRow(@"+\4\9 0000", "+4|9 |9123", "<", "+4|9 9123", DisplayName = "A digit of the user is none of the mask")]
    [DataRow(@"+\4\9 0000", "+|49 |4912", "<", "+|49 4912")]
    [DataRow(@"+\4\9 0000", "+4|9 |912", "5", "+49 5|912")]
    [DataRow(@"+\4\9 0000", "+4|9 |9123", "5", null)]
    [DataRow(@"0-\100", "2-|1|13", "<", "2-|113")]
    [DataRow(@"\100", "|", "2", "12|")]
    [DataRow(@"\100", "12|", "3", "123|")]
    [DataRow(@"\100", "12|", "<", "|")]
    [DataRow("99x99", "1|2|x3", "<", "1|x3", DisplayName = "A letter that ends a group early")]
    [DataRow(Address, "1.|2|.3.4", "192.168", "1.192.|3.4")]
    [DataRow(Address, "1.|2|.3.4", "192", "1.192|.3.4")]
    [DataRow(Address, "1.|2|.3", "192.168", "1.192.168|.3")]
    [DataRow(Address, "1.|2|.3.4", "<", "1.|3.4")]
    [DataRow(Serial, "AB12-C|", "<", "AB12|")]
    [DataRow(Address, "10.7|", "<", "10.|")]
    [DataRow("00 / 00", "12 / 3|", "<", "12|")]
    public void AChange_KeepsTheForm(string mask, string text, string act, string? expected)
    {
        var (first, last) = (text.IndexOf('|'), text.LastIndexOf('|') - 1);
        var (before, start, length) = (text.Replace("|", ""), first, Math.Max(0, last - first));
        (start, length) = act switch { "<" when length == 0 => (start - 1, 1), ">" when length == 0 => (start, 1), _ => (start, length) };
        var form = new InputMask(mask);
        var result = new char[form.MaxLength];
        var changed = form.Change(before, start, length, act is "<" or ">" ? "" : act, int.MaxValue, result, out var end, out var caret);
        Assert.AreEqual(expected, changed ? new string(result, 0, end).Insert(caret, "|") : null);
    }

    /// <summary>While somebody writes, the field shows what is still missing.</summary>
    [TestMethod]
    [DataRow(Serial, "AB12", "-____-____")]
    [DataRow(Address, "10", "_.___.___.___")]
    [DataRow(Address, "10.", "___.___.___")]
    [DataRow(Address, "10.0.0.7", null)]
    public void TheRest_IsWhatIsMissing(string mask, string text, string? expected)
    {
        var form = new InputMask(mask);
        Assert.AreEqual(expected, form.FindRest(text) is >= 0 and var rest ? form.Picture[rest..] : null);
    }

    /// <summary>A pasted file takes no time.</summary>
    [TestMethod]
    public void AVeryLongText_IsNoProblem()
    {
        var form = new InputMask(Serial);
        var result = new char[form.MaxLength];
        Assert.IsTrue(form.Change("AB", 2, 0, new string('x', 10_000_000), int.MaxValue, result, out var length, out _));
        Assert.AreEqual("ABXX-XXXX-XXXX", new string(result, 0, length));
    }
}
