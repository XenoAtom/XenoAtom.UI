// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Tests;

[TestClass]
public class DateTextTests
{
    private static readonly DateOnly s_today = new(2026, 12, 30);

    // Each culture that people asked for, and the other calendars that .NET lets a culture have.
    public static IEnumerable<object?[]> Cultures =>
    [
        ["en-US", null], ["en-GB", null], ["de-DE", null], ["ja-JP", null], ["th-TH", null], ["fa-IR", null], ["ar-SA", null], ["he-IL", null],
        ["", null], ["bg-BG", null], ["hu-HU", null], ["ko-KR", null], ["lt-LT", null], ["ps-AF", null], ["vi-VN", null], ["zh-CN", null],
        ["ja-JP", typeof(JapaneseCalendar)], ["zh-TW", typeof(TaiwanCalendar)], ["ko-KR", typeof(KoreanCalendar)], ["he-IL", typeof(HebrewCalendar)], ["ar-SA", typeof(HijriCalendar)],
    ];

    [TestMethod]
    [DynamicData(nameof(Cultures))]
    public void Each_text_is_read_back(string name, Type? calendar)
    {
        var text = Create(name, calendar);
        DateOnly[] dates =
        [
            text.First, text.First.AddDays(1), text.First.AddDays(40), text.Last, text.Last.AddDays(-1), text.Last.AddDays(-40),
            new(1989, 1, 7), new(1989, 1, 8), new(2000, 2, 29), new(2019, 4, 30), new(2019, 5, 1), new(2027, 1, 7), new(2028, 2, 29), new(2026, 12, 31), new(2027, 12, 11),
        ];
        var some = Enumerable.Range(0, 800).Select(i => new DateOnly(2026, 1, 1).AddDays(i));
        foreach (var date in dates.Concat(some))
        {
            foreach (var written in new[] { text.Write(date), text.WriteLong(date) })
            {
                Assert.IsTrue(text.TryRead(written, s_today, isFinished: true, out var read), $"{Iso(date)}: {written}");
                Assert.AreEqual(Iso(date), Iso(read), written);
            }

            // It is whole, so it counts while somebody writes.
            Assert.IsTrue(text.TryRead(text.Write(date), s_today, isFinished: false, out _), text.Write(date));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Cultures))]
    public void The_months_of_a_calendar_have_no_gap(string name, Type? calendar)
    {
        var text = Create(name, calendar);
        foreach (var start in new[] { text.First, text.Clamp(new DateOnly(2024, 1, 1)), text.Last.AddDays(-1000) })
        {
            var month = text.GetMonth(start);
            Assert.AreEqual(month, text.GetMonth(month.Last));
            for (var i = 0; i < 40; i++)
            {
                var next = text.AddMonths(month, 1);
                if (month.Last == text.Last)
                {
                    Assert.AreEqual(month, next);
                    break;
                }

                Assert.AreEqual(month.Last.AddDays(1), next.First);
                Assert.AreEqual(1, text.GetDay(next.First));
                Assert.AreEqual(month, text.AddMonths(next, -1));
                Assert.IsTrue(next.Last.DayNumber - next.First.DayNumber is >= 27 and <= 30 || next.Last == text.Last);
                month = next;
            }
        }

        Assert.AreEqual(text.GetMonth(text.First), text.AddMonths(text.GetMonth(text.First), -1));
        Assert.AreEqual(text.GetMonth(text.First), text.AddYears(text.GetMonth(text.First), -1));
        Assert.AreEqual(text.GetMonth(text.Last), text.AddYears(text.GetMonth(text.Last), 1));
    }

    [TestMethod]
    public void The_first_and_the_last_month_of_a_date_can_be_shown()
    {
        var text = Create("en-US");
        Assert.AreEqual(DateOnly.MinValue, text.First);
        Assert.AreEqual(DateOnly.MaxValue, text.Last);
        Assert.AreEqual(new CalendarMonth(0, DateOnly.MinValue, new DateOnly(1, 1, 31)), text.GetMonth(DateOnly.MinValue));
        Assert.AreEqual(new DateOnly(9999, 12, 1), text.GetMonth(DateOnly.MaxValue).First);
        Assert.AreEqual(DateOnly.MaxValue, text.GetMonth(DateOnly.MaxValue).Last);
        Assert.AreEqual(DateOnly.MinValue, text.Step(DateOnly.MinValue, DatePart.Day, -1, 1));
        Assert.AreEqual(DateOnly.MaxValue, text.Step(DateOnly.MaxValue, DatePart.Year, 1, 31));
    }

    [TestMethod]
    // The order of the culture, and its signs or others.
    [DataRow("en-US", "1/7/2027", "2027-01-07")]
    [DataRow("en-GB", "1/7/2027", "2027-07-01")]
    [DataRow("de-DE", "1.7.2027", "2027-07-01")]
    [DataRow("de-DE", "1-7-2027", "2027-07-01")]
    [DataRow("ja-JP", "2027/1/7", "2027-01-07")]
    [DataRow("ja-JP", "2027年1月7日", "2027-01-07")]
    // The year in front has the month after it everywhere.
    [DataRow("en-GB", "2027-01-07", "2027-01-07")]
    [DataRow("de-DE", "2027-01-07", "2027-01-07")]
    // The year at the end does not say what a Japanese means with the others.
    [DataRow("ja-JP", "1/7/2027", null)]
    // Two digits, and none for this year.
    [DataRow("en-US", "1/7/27", "2027-01-07")]
    [DataRow("de-DE", "7.1.", "2026-01-07")]
    [DataRow("en-US", "1/7/7", null)]
    [DataRow("en-US", "1/7/207", null)]
    // Names of months, with and without a day of the week.
    [DataRow("en-US", "Jan 7, 2027", "2027-01-07")]
    [DataRow("en-US", "7 january 2027", "2027-01-07")]
    [DataRow("en-US", "Thursday, January 7, 2027", "2027-01-07")]
    [DataRow("en-US", "may 1", "2026-05-01")]
    [DataRow("de-DE", "7. März 2027", "2027-03-07")]
    [DataRow("he-IL", "7 בינואר 2027", "2027-01-07")]
    // Years of other calendars.
    [DataRow("th-TH", "7/1/2570", "2027-01-07")]
    [DataRow("th-TH", "7/1/70", "2027-01-07")]
    [DataRow("fa-IR", "1405/10/17", "2027-01-07")]
    [DataRow("fa-IR", "۱۴۰۵/۱۰/۱۷", "2027-01-07")]
    [DataRow("fa-IR", "05/10/17", "2027-01-07")]
    // 29 February, with a leap year and without one.
    [DataRow("en-US", "2/29/2028", "2028-02-29")]
    [DataRow("en-US", "2/29/2027", null)]
    [DataRow("en-US", "2/29", null)]
    [DataRow("th-TH", "29/2/2571", "2028-02-29")]
    // No date.
    [DataRow("en-US", "", null)]
    [DataRow("en-US", "7", null)]
    [DataRow("en-US", "hello", null)]
    [DataRow("en-US", "13/1/2027", null)]
    [DataRow("en-US", "1/7/2027/3", null)]
    [DataRow("en-US", "Jan Feb 2027", null)]
    [DataRow("en-US", "1+7+2027", null)]
    [DataRow("en-US", "0/7/2027", null)]
    [DataRow("en-US", "1/7/0000", null)]
    [DataRow("en-US", "1/7/99999999999999999999", null)]
    [DataRow("en-US", "Janx 7 2027", null)]
    public void A_text_is_a_date_or_nothing(string culture, string written, string? expected)
        => Assert.AreEqual(expected, Create(culture).TryRead(written, s_today, isFinished: true, out var date) ? Iso(date) : null);

    [TestMethod]
    [DataRow("1/7", false)]
    [DataRow("1/7/2", false)]
    [DataRow("1/7/20", false)]
    [DataRow("1/7/202", false)]
    [DataRow("1/7/2027", true)]
    public void A_year_that_is_not_whole_counts_only_at_the_end(string written, bool isDate)
        => Assert.AreEqual(isDate, Create("en-US").TryRead(written, s_today, isFinished: false, out _));

    [TestMethod]
    public void An_era_says_which_year_it_is()
    {
        var text = Create("ja-JP", typeof(JapaneseCalendar));
        var heisei = text.Write(new DateOnly(1997, 1, 7));
        var reiwa = text.Write(new DateOnly(2027, 1, 7));
        Assert.AreEqual("平成 09/01/07", heisei);
        Assert.AreEqual("令和 09/01/07", reiwa);
        Assert.IsTrue(text.TryRead("9/1/7", s_today, isFinished: true, out var date));
        Assert.AreEqual(new DateOnly(2027, 1, 7), date);
    }

    [TestMethod]
    public void A_Hebrew_year_keeps_the_month_with_its_name()
    {
        var text = Create("he-IL", typeof(HebrewCalendar));
        var calendar = new HebrewCalendar();

        // Nisan is month 7 of a common year and month 8 of a leap year.
        Assert.AreEqual(Date(5787, 8, 14), text.Step(Date(5786, 7, 14), DatePart.Year, 1, 14));
        Assert.AreEqual(Date(5786, 7, 14), text.Step(Date(5787, 8, 14), DatePart.Year, -1, 14));
        Assert.AreEqual(Date(5787, 1, 1), text.Step(Date(5786, 1, 1), DatePart.Year, 1, 1));

        // Both Adars of a leap year are the one of a common year, which is the second one of a leap year.
        Assert.AreEqual(Date(5788, 6, 14), text.Step(Date(5787, 6, 14), DatePart.Year, 1, 14));
        Assert.AreEqual(Date(5788, 6, 14), text.Step(Date(5787, 7, 14), DatePart.Year, 1, 14));
        Assert.AreEqual(Date(5787, 7, 14), text.Step(Date(5786, 6, 14), DatePart.Year, 1, 14));

        // Only a leap year has the first one.
        Assert.IsTrue(text.TryRead(text.Write(Date(5787, 6, 3)), s_today, isFinished: true, out var adar));
        Assert.AreEqual(Date(5787, 6, 3), adar);
        Assert.IsFalse(text.TryRead(text.Write(Date(5787, 6, 3)).Replace("תשפ\"ז", "תשפ\"ח", StringComparison.Ordinal), s_today, isFinished: true, out _));

        DateOnly Date(int year, int month, int day) => DateOnly.FromDateTime(calendar.ToDateTime(year, month, day, 0, 0, 0, 0));
    }

    [TestMethod]
    public void A_date_outside_of_the_calendar_is_written_as_everywhere()
    {
        var text = Create("ar-SA");
        Assert.IsFalse(text.Contains(new DateOnly(1899, 12, 31)));
        Assert.AreEqual("1899-12-31", text.Write(new DateOnly(1899, 12, 31)));
        Assert.AreEqual("9999-12-31", text.Write(DateOnly.MaxValue));
        Assert.AreEqual(text.First, text.Clamp(DateOnly.MinValue));
        Assert.AreEqual(text.Last, text.Step(DateOnly.MaxValue, DatePart.Day, 1, 1));
    }

    [TestMethod]
    public void A_step_keeps_the_day_that_somebody_wants()
    {
        var text = Create("en-US");
        var date = text.Step(new DateOnly(2027, 1, 31), DatePart.Month, 1, 31);
        Assert.AreEqual(new DateOnly(2027, 2, 28), date);
        Assert.AreEqual(new DateOnly(2027, 3, 31), text.Step(date, DatePart.Month, 1, 31));
        Assert.AreEqual(new DateOnly(2027, 2, 28), text.Step(new DateOnly(2028, 2, 29), DatePart.Year, -1, 29));
        Assert.AreEqual(new DateOnly(2027, 2, 1), text.Step(new DateOnly(2027, 1, 31), DatePart.Day, 1, 31));
    }

    [TestMethod]
    [DataRow("en-US", "MMDDYYYY")]
    [DataRow("en-GB", "DDDMMMYYYY")]
    [DataRow("ja-JP", "YYYYYMMMDD")]
    public void Each_place_belongs_to_a_part(string culture, string expected)
    {
        var text = Create(culture);
        var written = text.Write(new DateOnly(2027, 1, 7));
        var parts = string.Concat(Enumerable.Range(0, written.Length).Select(i => text.FindPart(written, i).ToString()[0]));
        Assert.AreEqual(expected[..written.Length], parts, written);
        Assert.AreEqual("2027", written[text.FindPlace(written, DatePart.Year)]);
        Assert.AreEqual("7", written[text.FindPlace(written, DatePart.Day)].TrimStart('0'));
    }

    [TestMethod]
    public void Nothing_that_somebody_writes_fails()
    {
        var random = new Random(7);
        const string letters = "0123456789 /.-'\"\\janfebmarאדרתשפ״ז令和年月日٠١٢۷\u200F\u0301\uD83D\uDE00";
        foreach (var (name, calendar) in new[] { ("en-US", null), ("ja-JP", typeof(JapaneseCalendar)), ("he-IL", typeof(HebrewCalendar)), ("ar-SA", null), ("fa-IR", null) })
        {
            var text = Create(name, calendar);
            for (var i = 0; i < 4000; i++)
            {
                var written = string.Create(random.Next(14), random, static (span, random) =>
                {
                    foreach (ref var letter in span)
                    {
                        letter = letters[random.Next(letters.Length)];
                    }
                });
                if (text.TryRead(written, s_today, isFinished: true, out var date))
                {
                    Assert.IsTrue(text.Contains(date));
                }

                _ = text.FindPart(written, random.Next(20));
            }
        }
    }

    private static DateText Create(string name, Type? calendar = null)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
        if (calendar is not null)
        {
            culture.DateTimeFormat.Calendar = culture.OptionalCalendars.First(each => each.GetType() == calendar);
        }

        return new DateText(culture);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
