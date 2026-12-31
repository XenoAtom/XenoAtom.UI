// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Tests;

/// <summary>Texts that somebody else has written.</summary>
[TestClass]
public class VisibleTextTests
{
    [TestMethod]
    [DataRow("photo\u202Egpj.exe", "photo\uFFFDgpj.exe")]
    [DataRow("\u2066a\u2069\u202Ab\u202C", "\uFFFDa\uFFFD\uFFFDb\uFFFD")]
    [DataRow("a\nb\r\tc\0", "a\u240Ab\u240D\u2409c\u2400")]
    [DataRow("a\u007F\u0085\u009F\u2028b\u2029", "a\u2421\uFFFD\uFFFD\uFFFDb\uFFFD")]
    public void ASignThatNobodySees_CanBeSeenInAName(string name, string shown) => Assert.AreEqual(shown, VisibleText.Of(name));

    [TestMethod]
    public void ATextKeepsItsLines() => Assert.AreEqual("Delete a\uFFFDb?\n\tIt is\u240D gone.", VisibleText.OfLines("Delete a\u202Eb?\n\tIt is\r gone."));

    [TestMethod]
    public void TheEndOfALineOnWindows_IsNoSign()
    {
        Assert.AreEqual("A\r\nB\uFFFD\r\n\r\n\u240DC", VisibleText.OfLines("A\r\nB\u202E\r\n\r\n\rC"));
        Assert.AreEqual("A\u240D\u240AB", VisibleText.Of("A\r\nB"));
        const string plain = "A\r\nB\r\n";
        Assert.AreSame(plain, VisibleText.OfLines(plain));
    }

    [TestMethod]
    [DataRow("abcde", 5, "abcde")]
    [DataRow("abcdef", 5, "abcd…")]
    [DataRow("ab", 1, "…")]
    [DataRow("a\nb\u202Ec", 4, "a\u240Ab…")]
    [DataRow("abc👩‍🚀d", 6, "abc…")]
    [DataRow("abc👩‍🚀d", 9, "abc👩‍🚀d")]
    [DataRow("abc👩‍🚀de", 9, "abc👩‍🚀…")]
    [DataRow("abce\u0301fg", 5, "abc…")]
    [DataRow("e\u0301\u0301\u0301\u0301", 3, "…")]
    public void ALongText_EndsWithDots(string text, int maxLength, string shown) => Assert.AreEqual(shown, VisibleText.Of(text, maxLength));

    [TestMethod]
    public void ALengthOfNothing_IsRefused() => Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () => VisibleText.Of("a", 0));

    [TestMethod]
    [DataRow("")]
    [DataRow("Letter to Ada (2).txt")]
    [DataRow("שלום\u200F.txt")]
    [DataRow("👩‍🚀 \u00A0é")]
    public void AnotherText_StaysTheSame(string text)
    {
        Assert.AreSame(text, VisibleText.Of(text));
        Assert.AreSame(text, VisibleText.OfLines(text));
    }
}
