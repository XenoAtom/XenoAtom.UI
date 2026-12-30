// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Numerics;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

/// <summary>What a person writes for a number, in different cultures, and steps from one number to the next.</summary>
[TestClass]
public sealed class NumberReaderTests
{
    [TestMethod]
    [DataRow("", "42", 42d)]
    [DataRow("", " -42 ", -42d)]
    [DataRow("", "+.5", .5)]
    [DataRow("", "5.", 5d)]
    [DataRow("", "1,234,567.25", 1234567.25)]
    [DataRow("", "1e3", 1000d)]
    [DataRow("", "2.5E-3", .0025)]
    [DataRow("", "\u22125", -5d)]
    [DataRow("en-US", "1,024", 1024d)]
    [DataRow("de-DE", "1,5", 1.5)]
    [DataRow("de-DE", "1.024,5", 1024.5)]
    [DataRow("fr-FR", "1 024,5", 1024.5)]
    [DataRow("fr-FR", "1\u202F024,5", 1024.5)]
    [DataRow("fr-FR", "1.5", 1.5)]
    [DataRow("de-CH", "1'024.5", 1024.5)]
    [DataRow("hi-IN", "12,34,567", 1234567d)]
    [DataRow("sv-SE", "\u22121,5", -1.5)]
    [DataRow("ar-EG", "\u061C-5", -5d)]
    public void ANumber_IsReadInTheCulture(string culture, string text, double expected) => Assert.AreEqual(expected, Read<double>(text, culture));

    [TestMethod]
    [DataRow("", "")]
    [DataRow("", " ")]
    [DataRow("", "-")]
    [DataRow("", ".")]
    [DataRow("", "a")]
    [DataRow("", "1a")]
    [DataRow("", "1 2")]
    [DataRow("", "1.2.3")]
    [DataRow("", "1e")]
    [DataRow("", "1e999")]
    [DataRow("", "NaN")]
    [DataRow("", "Infinity")]
    [DataRow("en-US", "1,5")]
    [DataRow("en-US", "1,23,456")]
    [DataRow("en-US", "1234,567")]
    [DataRow("en-US", "1,234567")]
    [DataRow("en-US", ",123")]
    [DataRow("en-US", "1.5,000")]
    [DataRow("de-DE", "1.5")]
    [DataRow("hi-IN", "1,234,567")]
    public void WhatIsNoNumber_IsNotOne(string culture, string text) => Assert.IsNull(Read<double>(text, culture));

    [TestMethod]
    [DataRow("256/2", 128d)]
    [DataRow("0.1+0.2", .3)]
    [DataRow("2+3*4", 14d)]
    [DataRow("(2+3)*4", 20d)]
    [DataRow("20/2/5", 2d)]
    [DataRow("5--3", 8d)]
    [DataRow("-(1+2)", -3d)]
    [DataRow("6\u00F72\u00D73", 9d)]
    [DataRow("1,024 / 4", 256d)]
    [DataRow("(5)", 5d)]
    public void AFormula_IsCalculated(string text, double expected) => Assert.AreEqual(expected, Read<double>(text));

    [TestMethod]
    [DataRow("1/0")]
    [DataRow("1/(2-2)")]
    [DataRow("0/0")]
    [DataRow("1+")]
    [DataRow("*2")]
    [DataRow("1//2")]
    [DataRow("(1+2")]
    [DataRow("1+2)")]
    [DataRow("()")]
    [DataRow("2(3)")]
    [DataRow("1+1,5")]
    [DataRow("9999999999999999999999999999*9999999999999999999999999999")]
    [DataRow("1/0.0000000000000000000000000001/0.0000000000000000000000000001")]
    public void AWrongFormula_IsNoNumber(string text) => Assert.IsNull(Read<double>(text, "en-US"));

    [TestMethod]
    public void AFormula_IsRoundedForAnInteger_AndAWrittenNumberIsNot()
    {
        Assert.AreEqual(341, Read<int>("1024/3"));
        Assert.AreEqual(3, Read<int>("5/2"));
        Assert.AreEqual(2, Read<int>("1/2*4"));
        Assert.IsNull(Read<int>("1.5"));
        Assert.AreEqual(10, Read<int>("10.0"));
        Assert.AreEqual(1024 / 3d, Read<double>("1024/3")!.Value, 1e-12);
        Assert.AreEqual(1024 / 3f, Read<float>("1024/3"));
    }

    [TestMethod]
    public void TheEndsOfATypes_AreReached_AndNotMore()
    {
        Assert.AreEqual(int.MaxValue, Read<int>("2147483647"));
        Assert.IsNull(Read<int>("2147483648"));
        Assert.IsNull(Read<int>("2147483647+1"));
        Assert.AreEqual(int.MinValue, Read<int>("-2147483648"));
        Assert.AreEqual(ulong.MaxValue, Read<ulong>("18446744073709551615"));
        Assert.AreEqual(ulong.MaxValue, Read<ulong>("18446744073709551614+1"));
        Assert.IsNull(Read<byte>("-1"));
        Assert.IsNull(Read<byte>("255+1"));
        Assert.AreEqual(double.MaxValue, Read<double>("1.7976931348623157E308"));
        Assert.AreEqual(decimal.MaxValue, Read<decimal>("79228162514264337593543950335"));
        Assert.IsNull(Read<decimal>("79228162514264337593543950335+1"));
        Assert.AreEqual(Int128.MaxValue, Read<Int128>(Int128.MaxValue.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Somebody drops a whole file into the field.</summary>
    [TestMethod]
    public void AVeryLongText_EndsSoon()
    {
        Assert.IsNull(Read<double>(new string('(', 1_000_000)));
        Assert.IsNull(Read<double>(new string('9', 1_000_000)));
        Assert.IsNull(Read<double>(new string('-', 1_000_000)));
        Assert.IsNull(Read<double>(string.Concat(Enumerable.Repeat("1,111", 100_000)), "en-US"));
        Assert.AreEqual(100_001, Read<double>("1" + string.Concat(Enumerable.Repeat("+1", 100_000))));
        Assert.AreEqual(7, Read<double>(new string('(', 32) + "7" + new string(')', 32)));
        Assert.IsNull(Read<double>(new string('(', 33) + "7" + new string(')', 33)));
    }

    [TestMethod]
    public void TheUnit_CanBeWrittenToo()
    {
        Assert.AreEqual(256, Read<int>("256 MiB", unit: "MiB"));
        Assert.AreEqual(256, Read<int>("512/2mib", unit: "MiB"));
        Assert.AreEqual(50, Read<int>("50%", unit: "%"));
        Assert.IsNull(Read<int>("256 KiB", unit: "MiB"));
        Assert.IsNull(Read<int>("MiB", unit: "MiB"));
    }

    /// <summary>Windows has a culture like this, mn-Mong-MN. The last separator is the one of the decimals.</summary>
    [TestMethod]
    [DataRow("1,5", 1.5)]
    [DataRow("1,234", 1.234)]
    [DataRow("5,", 5d)]
    [DataRow(",5", .5)]
    [DataRow("1234567,25", 1234567.25)]
    [DataRow("-1,234,567,25", -1234567.25)]
    [DataRow("1,234.5", 1234.5)]
    [DataRow("1,234,5+1", 1235.5)]
    [DataRow("1,5,5", null)]
    [DataRow("1234,567,25", null)]
    [DataRow("1,,5", null)]
    [DataRow(",5,5", null)]
    [DataRow("1.234,5", null)]
    public void OneSeparatorForGroupsAndDecimals_IsReadAsBoth(string text, double? expected)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSeparator = ",";
        culture.NumberFormat.NumberDecimalSeparator = ",";
        Assert.AreEqual(expected, NumberReader.TryRead<double>(text, unit: null, culture, out var value) ? value : null);
    }

    /// <summary>What the field writes, it reads again.</summary>
    [TestMethod]
    public void EachCulture_ReadsWhatItWrites()
    {
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            foreach (var value in new[] { 0, 1.5, -1234567.25, 1e-7, 1e21 })
            {
                foreach (var format in new[] { null, "N2" })
                {
                    var text = value.ToString(format, culture);
                    Assert.IsTrue(NumberReader.TryRead<double>(text, unit: null, culture, out var read), $"{culture.Name}: {text}");
                    Assert.AreEqual(value, read, .005, $"{culture.Name}: {text}");
                }
            }
        }
    }

    [TestMethod]
    public void Steps_AreExact_AndStopAtTheEnds()
    {
        Assert.AreEqual(.3, NumberMath.StepBy(.2, 1, 0, 1, .1));
        Assert.AreEqual(.7f, NumberMath.StepBy(.6f, 1, 0, 1, .1f));
        Assert.AreEqual(5.5, NumberMath.StepBy(4.5, 1, double.MinValue, double.MaxValue, 1));
        Assert.AreEqual(10, NumberMath.StepBy(9, 10, 0, 10, 1));
        Assert.AreEqual(int.MaxValue, NumberMath.StepBy(int.MaxValue, 1, int.MinValue, int.MaxValue, 1));
        Assert.AreEqual(int.MinValue, NumberMath.StepBy(int.MinValue + 5, -10, int.MinValue, int.MaxValue, 1));
        Assert.AreEqual((byte)0, NumberMath.StepBy<byte>(3, -10, 0, 255, 1));
        Assert.AreEqual((byte)255, NumberMath.StepBy<byte>(3, 10, 0, 255, 100));
        Assert.AreEqual(ulong.MaxValue, NumberMath.StepBy(ulong.MaxValue - 1, 10, 0UL, ulong.MaxValue, 1UL));
        Assert.AreEqual(UInt128.MinValue, NumberMath.StepBy(UInt128.One, -10, UInt128.MinValue, UInt128.MaxValue, UInt128.One));
        Assert.AreEqual(Int128.MaxValue, NumberMath.StepBy(Int128.MaxValue - 1, 10, Int128.MinValue, Int128.MaxValue, Int128.One));
        Assert.AreEqual(decimal.MaxValue, NumberMath.StepBy(decimal.MaxValue - 1, 10, decimal.MinValue, decimal.MaxValue, 1m));
        Assert.AreEqual(double.MaxValue, NumberMath.StepBy(double.MaxValue, 10, double.MinValue, double.MaxValue, double.MaxValue));
        Assert.AreEqual(1, NumberMath.StepBy(double.NaN, 1, 0, 10, 1));
        Assert.AreEqual(1d / 3 + 1, NumberMath.StepBy(1d / 3, 1, 0, 10, 1));
        Assert.AreEqual(2, NumberMath.StepBy(2, 1, 0, 10, 0));
        Assert.AreEqual(5, NumberMath.StepBy(2, 1, 5, 0, 1));
    }

    private static T? Read<T>(string text, string culture = "", string? unit = null) where T : struct, INumber<T>
        => NumberReader.TryRead<T>(text, unit, CultureInfo.GetCultureInfo(culture), out var value) ? value : null;
}
