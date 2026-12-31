// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Controls;

/// <summary>
/// An axis with moments. Its labels are round times and dates, in the culture and in the time zone of the app. The first one of a day says the date, and the first one of a year the year.
/// </summary>
/// <remarks>
/// <code>
/// new LineChart { XAxis = new TimeAxis(), … }
/// </code>
/// The places of the points are those of <see cref="ChartPoint.GetX"/>.
/// </remarks>
public sealed class TimeAxis : ChartAxis
{
    private const double Minute = 60;
    private const double Hour = 60 * Minute;
    private const double Day = 24 * Hour;

    private static readonly (StepUnit Unit, int Count, double Seconds)[] s_steps =
    [
        (StepUnit.Second, 0, .001), (StepUnit.Second, 0, .002), (StepUnit.Second, 0, .005), (StepUnit.Second, 0, .01), (StepUnit.Second, 0, .02), (StepUnit.Second, 0, .05),
        (StepUnit.Second, 0, .1), (StepUnit.Second, 0, .2), (StepUnit.Second, 0, .5),
        (StepUnit.Second, 1, 1), (StepUnit.Second, 2, 2), (StepUnit.Second, 5, 5), (StepUnit.Second, 10, 10), (StepUnit.Second, 15, 15), (StepUnit.Second, 30, 30),
        (StepUnit.Minute, 1, Minute), (StepUnit.Minute, 2, 2 * Minute), (StepUnit.Minute, 5, 5 * Minute), (StepUnit.Minute, 10, 10 * Minute), (StepUnit.Minute, 15, 15 * Minute),
        (StepUnit.Minute, 30, 30 * Minute),
        (StepUnit.Hour, 1, Hour), (StepUnit.Hour, 2, 2 * Hour), (StepUnit.Hour, 3, 3 * Hour), (StepUnit.Hour, 6, 6 * Hour), (StepUnit.Hour, 12, 12 * Hour),
        (StepUnit.Day, 1, Day), (StepUnit.Day, 2, 2 * Day), (StepUnit.Week, 1, 7 * Day), (StepUnit.Week, 2, 14 * Day),
        (StepUnit.Month, 1, 31 * Day), (StepUnit.Month, 2, 61 * Day), (StepUnit.Month, 3, 91.5 * Day), (StepUnit.Month, 6, 183 * Day),
        (StepUnit.Year, 1, 365.25 * Day), (StepUnit.Year, 2, 730.5 * Day), (StepUnit.Year, 5, 1826.25 * Day), (StepUnit.Year, 10, 3652.5 * Day), (StepUnit.Year, 20, 7305 * Day),
        (StepUnit.Year, 50, 18262.5 * Day), (StepUnit.Year, 100, 36525 * Day), (StepUnit.Year, 200, 73050 * Day), (StepUnit.Year, 500, 182625 * Day), (StepUnit.Year, 1000, 365250 * Day),
    ];

    // How the culture of the last label writes dates.
    private CultureInfo? _culture;
    private string _dayPattern = "";
    private string _fractionPattern = "";

    private enum StepUnit
    {
        Second,
        Minute,
        Hour,
        Day,
        Week,
        Month,
        Year,
    }

    /// <inheritdoc/>
    internal override ValueRange Ends => ValueRange.None;

    /// <inheritdoc/>
    internal override int FindStep(double range, double count)
    {
        var size = range / Math.Max(1, count);
        var step = 0;
        while (step < s_steps.Length - 1 && s_steps[step].Seconds < size * (1 - 1e-9))
        {
            step++;
        }

        return step;
    }

    /// <inheritdoc/>
    internal override int GetMarks(double from, double to, int step, TimeZoneInfo zone, Span<double> marks)
    {
        var (_, _, seconds) = GetStep(step);
        var count = 0;
        if (seconds <= Hour)
        {
            // By the clock of the world, from a round time at the place of the app. When the clocks there change, the hours go on, and one of them is there twice or never.
            var shift = zone.GetUtcOffset(ChartPoint.GetTime(from)).TotalSeconds;
            for (var index = Math.Ceiling(((from + shift) / seconds) - 1e-6); count < marks.Length; index++)
            {
                var mark = (index * seconds) - shift;
                if (mark > to + (seconds * 1e-6))
                {
                    break;
                }

                marks[count++] = mark;
            }

            return count;
        }

        // By the calendar at the place of the app.
        var calendar = GetCulture().Calendar;
        for (var time = GetStart(GetLocal(from, zone, calendar), step, calendar); count < marks.Length && time is { } local; time = GetNext(local, step, calendar))
        {
            // Midnight is missing on the day when the clocks change there: the day begins an hour later.
            // In ticks, because a date near the end of the calendar has no place in a DateTimeOffset.
            var offset = zone.IsInvalidTime(local) ? zone.BaseUtcOffset : zone.GetUtcOffset(local);
            var mark = (local.Ticks - offset.Ticks - DateTimeOffset.UnixEpoch.Ticks) / (double)TimeSpan.TicksPerSecond;
            if (mark > to)
            {
                break;
            }

            if (mark >= from && (count == 0 || mark > marks[count - 1]))
            {
                marks[count++] = mark;
            }
        }

        return count;
    }

    /// <inheritdoc/>
    internal override int WriteMark(double value, int step, TimeZoneInfo zone, Span<char> text)
    {
        var (unit, _, seconds) = GetStep(step);
        var culture = GetCulture();
        var (time, before) = (GetLocal(value, zone, culture.Calendar), GetLocal(value - Math.Min(seconds, 28 * Day), zone, culture.Calendar));
        var (format, calendar) = (culture.DateTimeFormat, culture.Calendar);
        var isNewYear = calendar.GetYear(time) != calendar.GetYear(before);
        var pattern = unit switch
        {
            StepUnit.Year => "yyyy",
            StepUnit.Month => isNewYear ? "yyyy" : "MMM",
            StepUnit.Day or StepUnit.Week => isNewYear ? format.ShortDatePattern : _dayPattern,
            _ when time.Date != before.Date => isNewYear ? format.ShortDatePattern : _dayPattern,
            StepUnit.Second when seconds < 1 => _fractionPattern,
            StepUnit.Second => format.LongTimePattern,
            _ => format.ShortTimePattern,
        };
        return Write(time, pattern, culture, text);
    }

    /// <inheritdoc/>
    internal override int WriteValue(double value, double resolution, TimeZoneInfo zone, Span<char> text)
    {
        var culture = GetCulture();
        var (time, format) = (GetLocal(value, zone, culture.Calendar), culture.DateTimeFormat);
        var length = Write(time, resolution >= Day / 8 ? format.ShortDatePattern : _dayPattern, culture, text);
        if (resolution >= Day / 8 || length + 1 >= text.Length)
        {
            return length;
        }

        text[length++] = ' ';
        return length + Write(time, resolution < .1 ? _fractionPattern : resolution < Minute / 4 ? format.LongTimePattern : format.ShortTimePattern, culture, text[length..]);
    }

    /// <summary>Gets the time between two labels. After the last step of the table each one is twice as long, so in the narrowest chart one label is left.</summary>
    private static (StepUnit Unit, int Count, double Seconds) GetStep(int step)
    {
        var last = s_steps.Length - 1;
        var (unit, count, seconds) = s_steps[Math.Min(step, last)];
        var times = 1 << Math.Clamp(step - last, 0, 8);
        return (unit, count * times, seconds * times);
    }

    /// <summary>Gets the round time from which on the labels go, not after a time.</summary>
    private static DateTime? GetStart(DateTime time, int step, Calendar calendar)
    {
        var (unit, count, _) = GetStep(step);
        var day = time.Date;
        try
        {
            switch (unit)
            {
                case StepUnit.Hour:
                    return day.AddHours(time.Hour / count * count);
                case StepUnit.Day:
                    return day.AddDays(-(day.Ticks / TimeSpan.TicksPerDay % count));
                case StepUnit.Week:
                    // Day 0 was a Monday. Two weeks are always the same two.
                    var first = ((int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek + 6) % 7;
                    return day.AddDays(-(((day.Ticks / TimeSpan.TicksPerDay) - first + (7 * count)) % (7 * count)));
                default:
                    day = calendar.AddDays(day, 1 - calendar.GetDayOfMonth(day));
                    day = calendar.AddMonths(day, -(unit == StepUnit.Year ? calendar.GetMonth(day) - 1 : (calendar.GetMonth(day) - 1) % count));
                    return unit == StepUnit.Year ? calendar.AddYears(day, -Math.Min(calendar.GetYear(day) % count, calendar.GetYear(day) - 1)) : day;
            }
        }
        catch (ArgumentException)
        {
            // It is before the first day of the calendar.
            return day;
        }
    }

    private static DateTime? GetNext(DateTime time, int step, Calendar calendar)
    {
        var (unit, count, _) = GetStep(step);
        try
        {
            return unit switch
            {
                StepUnit.Hour => time.AddHours(count),
                StepUnit.Day => time.AddDays(count),
                StepUnit.Week => time.AddDays(7 * count),
                StepUnit.Month => calendar.AddMonths(time, count),
                _ => calendar.AddYears(time, count - (calendar.GetYear(time) % count)),
            };
        }
        catch (ArgumentException)
        {
            // There is no later day in the calendar.
            return null;
        }
    }

    /// <summary>Gets the time at the place of the app, or the nearest one that the calendar knows.</summary>
    private static DateTime GetLocal(double value, TimeZoneInfo zone, Calendar calendar)
    {
        // The nearest thousandth: a double is a little beside the round time.
        var time = ChartPoint.GetTime(value + .0005);
        time = new DateTimeOffset(time.Ticks - (time.Ticks % TimeSpan.TicksPerMillisecond), TimeSpan.Zero);
        var local = time.UtcDateTime < DateTime.MinValue.AddDays(1) || time.UtcDateTime > DateTime.MaxValue.AddDays(-1) ? time.UtcDateTime : TimeZoneInfo.ConvertTime(time, zone).DateTime;
        return local < calendar.MinSupportedDateTime ? calendar.MinSupportedDateTime : local > calendar.MaxSupportedDateTime ? calendar.MaxSupportedDateTime : local;
    }

    private static int Write(DateTime time, string pattern, CultureInfo culture, Span<char> text)
        => time.TryFormat(text, out var length, pattern, culture) ? length : 0;

    /// <summary>Gets the culture of the app, or the one without a country when its calendar does not know all days, such as the one of Saudi Arabia.</summary>
    private CultureInfo GetCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        if (culture.Calendar is not GregorianCalendar and not PersianCalendar and not ThaiBuddhistCalendar)
        {
            culture = CultureInfo.InvariantCulture;
        }

        if (!ReferenceEquals(culture, _culture))
        {
            _culture = culture;
            var format = culture.DateTimeFormat;
            _dayPattern = format.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
            _fractionPattern = format.LongTimePattern.Replace("ss", $"ss'{culture.NumberFormat.NumberDecimalSeparator}'fff", StringComparison.Ordinal);
        }

        return culture;
    }
}
