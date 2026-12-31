// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace XenoAtom.UI.Tests;

[TestClass]
public sealed class ChartAxisTests
{
    [TestMethod]
    [DataRow(0, 100, 4, "0 25 50 75 100")]
    [DataRow(0, 28.7, 4, "0 10 20")]
    [DataRow(0, 1, 5, "0.0 0.2 0.4 0.6 0.8 1.0")]
    [DataRow(-.3, .3, 6, "-0.3 -0.2 -0.1 0.0 0.1 0.2 0.3")]
    [DataRow(0, 10, 4, "0.0 2.5 5.0 7.5 10.0")]
    [DataRow(1_000_000, 4_000_000, 3, "1,000,000 2,000,000 3,000,000 4,000,000")]
    [DataRow(100, 100.004, 4, "100.000 100.001 100.002 100.003 100.004")]
    public void Numbers_AreRound(double from, double to, double count, string expected)
    {
        using var _ = new Culture("en-US");
        var axis = new NumberAxis();
        Assert.AreEqual(expected, Write(axis, from, to, axis.FindStep(to - from, count), TimeZoneInfo.Utc));
    }

    [TestMethod]
    public void AnyRange_HasFewSteps()
    {
        var axis = new NumberAxis();
        foreach (var range in (double[])[double.Epsilon, 1e-300, 1e-9, .3, 1, 7, 99, 1e9, 1e300, double.MaxValue])
        {
            var step = axis.FindStep(range, 5);
            Assert.IsTrue(range < 1e-299 || (range / NumberAxis.GetSize(step) is <= 5.001 and > 1.9), $"{range}: {NumberAxis.GetSize(step)}");
        }

        Assert.AreEqual(.3, NumberAxis.GetMultiple(3, axis.FindStep(1, 10)));
    }

    [TestMethod]
    public void AValue_HasTheDigitsOfAPixel()
    {
        using var _ = new Culture("de-DE");
        var axis = new NumberAxis();
        Assert.AreEqual("1.234,6", WriteValue(axis, 1234.5678, .3));
        Assert.AreEqual("24", WriteValue(axis, 24, .02));
        Assert.AreEqual("0", WriteValue(axis, -0d, 1));
        axis.Format = "0.00";
        Assert.AreEqual("24,00", WriteValue(axis, 24, .02));
    }

    [TestMethod]
    [DataRow("en-US", "2026-12-30T21:00Z", "2026-12-30T21:01Z", 4, "9:00:00 PM|9:00:15 PM|9:00:30 PM|9:00:45 PM|9:01:00 PM")]
    [DataRow("fr-FR", "2026-12-30T21:07Z", "2026-12-31T04:00Z", 4, "22:00|31 déc.|02:00|04:00")]
    [DataRow("de-DE", "2026-12-28T12:00Z", "2027-01-02T12:00Z", 5, "29. Dez.|30. Dez.|31. Dez.|01.01.2027|2. Jan.")]
    [DataRow("en-US", "2026-08-15T00:00Z", "2027-04-01T00:00Z", 8, "Sep|Oct|Nov|Dec|2027|Feb|Mar|Apr")]
    [DataRow("en-GB", "1994-08-15T00:00Z", "2026-04-01T00:00Z", 4, "2000|2010|2020")]
    public void Moments_AreRound(string culture, string from, string to, double count, string expected)
    {
        using var _ = new Culture(culture);
        var axis = new TimeAxis();
        var (first, last) = (Parse(from), Parse(to));
        Assert.AreEqual(expected, Write(axis, first, last, axis.FindStep(last - first, count), TimeZoneInfo.Utc, "|").Replace('\u202f', ' '));
    }

    /// <summary>When the clocks change, no label is missing, none is there twice, and each goes to the right.</summary>
    [TestMethod]
    [DataRow("2026-03-28T20:00Z", "2026-03-29T08:00Z")]
    [DataRow("2026-10-24T20:00Z", "2026-10-25T08:00Z")]
    public void WhenTheClocksChange_LabelsStayRound(string from, string to)
    {
        using var _ = new Culture("fr-FR");
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        var axis = new TimeAxis();
        var (first, last) = (Parse(from), Parse(to));
        Span<double> marks = stackalloc double[64];
        for (var step = 0; axis.FindStep(last - first, 60) is var smallest && step < 12; step++)
        {
            var shown = marks[..axis.GetMarks(first, last, smallest + step, zone, marks)];
            for (var i = 0; i < shown.Length; i++)
            {
                Assert.IsTrue(shown[i] >= first && shown[i] <= last && (i == 0 || shown[i] > shown[i - 1]));
                Assert.AreEqual(0, TimeZoneInfo.ConvertTime(ChartPoint.GetTime(shown[i]), zone).Second);
            }
        }

        var hours = Write(axis, first, last, axis.FindStep(last - first, 12), zone);
        StringAssert.Contains(hours, from.Contains("-03-", StringComparison.Ordinal) ? "01:00 03:00" : "02:00 02:00 03:00");
    }

    /// <summary>No culture and no range fails, whatever its calendar is.</summary>
    [TestMethod]
    [DataRow("ar-SA")]
    [DataRow("fa-IR")]
    [DataRow("th-TH")]
    [DataRow("he-IL")]
    [DataRow("ja-JP")]
    [DataRow("hi-IN")]
    public void EachCulture_HasLabels(string culture)
    {
        using var _ = new Culture(culture);
        var (axis, zone) = (new TimeAxis(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
        var now = Parse("2026-12-30T21:15Z");
        for (var range = .01; range < 1e13; range *= 3)
        {
            var text = Write(axis, now - range, now + range, axis.FindStep(2 * range, 6), zone, "|");
            Assert.IsTrue(range > 1e10 || text.Split('|').Length >= 2, $"{range}: {text}");
            Assert.DoesNotContain("||", text);
        }
    }

    /// <summary>A narrow chart takes larger steps until the labels have room, and this must end.</summary>
    [TestMethod]
    [DataRow("en-US")]
    [DataRow("fa-IR")]
    [DataRow("th-TH")]
    public void LargerSteps_HaveFewerLabels_DownToOne(string culture)
    {
        using var _ = new Culture(culture);
        var (first, last) = (Parse("0001-01-02T00:00Z"), Parse("9999-12-30T00:00Z"));
        Span<double> marks = stackalloc double[64];
        foreach (var axis in _axes)
        {
            var step = axis.FindStep(last - first, 6);
            var (count, before) = (axis.GetMarks(first, last, step, TimeZoneInfo.Utc, marks), int.MaxValue);
            for (var i = 0; i < 24 && count > 1; i++)
            {
                Assert.IsLessThanOrEqualTo(before, count);
                (before, count) = (count, axis.GetMarks(first, last, ++step, TimeZoneInfo.Utc, marks));
            }

            Assert.IsLessThanOrEqualTo(1, count, $"{axis.GetType().Name} still has {count} labels.");
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void Labels_AllocateNothing()
    {
        using var _ = new Culture("en-US");
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        var now = Parse("2026-12-30T21:15Z");
        Measure();
        Assert.AreEqual(0, Measure());

        long Measure()
        {
            Span<double> marks = stackalloc double[32];
            Span<char> text = stackalloc char[64];
            var bytes = 0L;
            foreach (var axis in _axes)
            {
                for (var range = 1d; range < 1e9; range *= 4)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    var step = axis.FindStep(range, 6);
                    foreach (var mark in marks[..axis.GetMarks(now - range, now, step, zone, marks)])
                    {
                        axis.WriteMark(mark, step, zone, text);
                        axis.WriteValue(mark, range / 500, zone, text);
                    }

                    bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                }
            }

            return bytes;
        }
    }

    private readonly ChartAxis[] _axes = [new NumberAxis(), new TimeAxis()];

    private static double Parse(string time) => ChartPoint.GetX(DateTimeOffset.Parse(time, CultureInfo.InvariantCulture));

    private static string WriteValue(ChartAxis axis, double value, double resolution)
    {
        Span<char> text = stackalloc char[64];
        return new string(text[..axis.WriteValue(value, resolution, TimeZoneInfo.Utc, text)]);
    }

    private static string Write(ChartAxis axis, double from, double to, int step, TimeZoneInfo zone, string separator = " ")
    {
        Span<double> marks = stackalloc double[64];
        Span<char> text = stackalloc char[64];
        var labels = new List<string>();
        foreach (var mark in marks[..axis.GetMarks(from, to, step, zone, marks)])
        {
            labels.Add(new string(text[..axis.WriteMark(mark, step, zone, text)]));
        }

        return string.Join(separator, labels);
    }

    private readonly struct Culture : IDisposable
    {
        private readonly CultureInfo _before = CultureInfo.CurrentCulture;

        public Culture(string name) => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);

        public void Dispose() => CultureInfo.CurrentCulture = _before;
    }
}
