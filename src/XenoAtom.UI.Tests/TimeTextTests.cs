// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

[TestClass]
public class TimeTextTests
{
    public static IEnumerable<object[]> Cultures
        => new[] { "", "en-US", "en-GB", "de-DE", "ja-JP", "th-TH", "fa-IR", "ar-SA", "he-IL", "zh-TW", "ko-KR", "fi-FI", "hu-HU", "hi-IN", "es-MX", "el-GR", "dz-BT", "hsb-DE" }.Select(static name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Cultures))]
    public void Each_text_is_read_back(string name)
    {
        var text = new TimeText(CultureInfo.GetCultureInfo(name));
        for (var minute = 0; minute < 24 * 60; minute += 7)
        {
            foreach (var second in new[] { 0, 5 })
            {
                var time = new TimeOnly(minute / 60, minute % 60, second);
                var written = text.Write(time);
                Assert.IsTrue(text.TryRead(written, isFinished: written.EndsWith(":0", StringComparison.Ordinal), out var read), written);
                Assert.AreEqual(time, read, written);
            }
        }
    }

    [TestMethod]
    [DataRow("en-US", "3:05 PM", "15:05:00")]
    [DataRow("en-US", "3:05pm", "15:05:00")]
    [DataRow("en-US", "3:05 p.m.", "15:05:00")]
    [DataRow("en-US", "3pm", "15:00:00")]
    [DataRow("en-US", "12 am", "00:00:00")]
    [DataRow("en-US", "12:30 PM", "12:30:00")]
    [DataRow("en-US", "15:05", "15:05:00")]
    [DataRow("en-US", "15:05 PM", null)]
    [DataRow("en-US", "0:05 AM", null)]
    [DataRow("en-US", "AM", null)]
    [DataRow("en-US", "3 am pm", null)]
    [DataRow("de-DE", "9", "09:00:00")]
    [DataRow("de-DE", "9.5", "09:05:00")]
    [DataRow("de-DE", "905", "09:05:00")]
    [DataRow("de-DE", "1505", "15:05:00")]
    [DataRow("de-DE", "15:05:59", "15:05:59")]
    [DataRow("de-DE", "24:00", null)]
    [DataRow("de-DE", "2360", null)]
    [DataRow("de-DE", "15:60", null)]
    [DataRow("de-DE", "15:05:60", null)]
    [DataRow("de-DE", "15:05:06:07", null)]
    [DataRow("de-DE", "15:005", null)]
    [DataRow("de-DE", "15050", null)]
    [DataRow("de-DE", "", null)]
    [DataRow("de-DE", "-", null)]
    [DataRow("de-DE", "noon", null)]
    [DataRow("fa-IR", "۱۵:۰۵", "15:05:00")]
    public void A_text_is_a_time_or_nothing(string culture, string written, string? expected)
        => Assert.AreEqual(expected, new TimeText(CultureInfo.GetCultureInfo(culture)).TryRead(written, isFinished: true, out var time) ? time.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : null);

    [TestMethod]
    [DataRow("de-DE", "1", false)]
    [DataRow("de-DE", "15:0", false)]
    [DataRow("de-DE", "1505", false)]
    [DataRow("de-DE", "15:05", true)]
    [DataRow("de-DE", "15:05:3", false)]
    [DataRow("en-US", "3:05", false)]
    [DataRow("en-US", "3:05 P", false)]
    [DataRow("en-US", "3:05 PM", true)]
    public void A_short_form_counts_only_at_the_end(string culture, string written, bool isTime)
        => Assert.AreEqual(isTime, new TimeText(CultureInfo.GetCultureInfo(culture)).TryRead(written, isFinished: false, out _));

    [TestMethod]
    public void A_step_stays_in_the_day()
    {
        Assert.AreEqual(new TimeOnly(10, 0), TimeText.Step(new TimeOnly(9, 59), DatePart.Minute, 1));
        Assert.AreEqual(new TimeOnly(10, 59), TimeText.Step(new TimeOnly(9, 59), DatePart.Hour, 1));
        Assert.AreEqual(new TimeOnly(23, 30), TimeText.Step(new TimeOnly(23, 30), DatePart.Hour, 1));
        Assert.AreEqual(new TimeOnly(0, 0), TimeText.Step(new TimeOnly(0, 0), DatePart.Minute, -1));
        Assert.AreEqual(new TimeOnly(21, 30), TimeText.Step(new TimeOnly(9, 30), DatePart.Half, -1));
        Assert.AreEqual(new TimeOnly(9, 30), TimeText.Step(new TimeOnly(21, 30), DatePart.Half, 1));
    }

    [TestMethod]
    public void A_culture_without_words_for_the_halves_has_24_hours()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
        (culture.DateTimeFormat.AMDesignator, culture.DateTimeFormat.PMDesignator) = ("", "");
        Assert.AreEqual("15:05", new TimeText(culture).Write(new TimeOnly(15, 5)));
    }

    [TestMethod]
    public void Each_place_belongs_to_a_part()
    {
        var text = new TimeText(CultureInfo.GetCultureInfo("en-US"));
        var written = text.Write(new TimeOnly(15, 5, 7));
        Assert.AreEqual("HHMMMSSSHH", string.Concat(Enumerable.Range(0, written.Length).Select(i => text.FindPart(written, i).ToString()[0])), written);
        Assert.AreEqual("PM", written[text.FindPlace(written, DatePart.Half)]);
        Assert.AreEqual("05", written[text.FindPlace(written, DatePart.Minute)]);
    }
}
