// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Files.Model;

/// <summary>
/// The groups of files by their date: today, yesterday, this week and so on. The borders between them are counted once, so that a comparison of two files needs no time zone.
/// </summary>
public sealed class DateSteps
{
    /// <summary>The number of the group for what has a date after today, such as a file from a camera with a wrong clock.</summary>
    private const int Later = 0;

    /// <summary>The number of the group for today.</summary>
    internal const int TodayGroup = 1;

    /// <summary>The number of the group for yesterday.</summary>
    internal const int YesterdayGroup = 2;

    /// <summary>The number of the first group that is a whole year.</summary>
    internal const int Years = 6;

    private static readonly string[] s_names = ["Later", "Today", "Yesterday", "This week", "This month", "This year"];

    private readonly DateTime[] _starts;
    private readonly DateTime _tomorrow;
    private readonly TimeZoneInfo _zone;
    private readonly int _year;

    // The app asks for them on one thread, and there are not many years.
    private readonly Dictionary<int, string> _years = [];

    /// <summary>Initializes a new instance of the <see cref="DateSteps"/> class.</summary>
    /// <param name="today">The date of today.</param>
    /// <param name="zone">The time zone of the user.</param>
    /// <param name="culture">Says on which day a week begins.</param>
    /// <exception cref="ArgumentNullException"><paramref name="zone"/> or <paramref name="culture"/> is <see langword="null"/>.</exception>
    public DateSteps(DateOnly today, TimeZoneInfo zone, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(culture);
        (_zone, _year) = (zone, today.Year);
        var week = today.AddDays(-(((int)today.DayOfWeek - (int)culture.DateTimeFormat.FirstDayOfWeek + 7) % 7));
        _tomorrow = GetStart(today.AddDays(1));
        _starts = [GetStart(today), GetStart(today.AddDays(-1)), GetStart(week), GetStart(new DateOnly(today.Year, today.Month, 1)), GetStart(new DateOnly(today.Year, 1, 1))];
    }

    /// <summary>Gets when this day has begun, in UTC.</summary>
    public DateTime Today => _starts[0];

    /// <summary>Gets when the last seven days have begun, in UTC.</summary>
    public DateTime LastDays => _starts[0].AddDays(-6);

    /// <summary>Gets the number of the group of a date. The newest group has the smallest number.</summary>
    /// <param name="date">The date in UTC.</param>
    public int GetGroup(DateTime date)
    {
        if (date >= _tomorrow)
        {
            return Later;
        }

        for (var i = 0; i < _starts.Length; i++)
        {
            if (date >= _starts[i])
            {
                return i + 1;
            }
        }

        return Years + _year - TimeZoneInfo.ConvertTimeFromUtc(date, _zone).Year - 1;
    }

    /// <summary>Gets the name of a group.</summary>
    /// <param name="group">The number of the group.</param>
    public string GetName(int group)
    {
        if (group < Years)
        {
            return s_names[group];
        }

        if (!_years.TryGetValue(group, out var name))
        {
            _years.Add(group, name = (_year - (group - Years) - 1).ToString(CultureInfo.InvariantCulture));
        }

        return name;
    }

    /// <summary>Finds the number of a group by its name.</summary>
    internal int FindGroup(string name)
        => Array.IndexOf(s_names, name) is >= 0 and var index ? index : int.TryParse(name, CultureInfo.InvariantCulture, out var year) ? Years + _year - year - 1 : int.MaxValue;

    private DateTime GetStart(DateOnly day)
    {
        // A clock that is put forward at midnight has no such time. Then the day begins an hour later.
        var start = day.ToDateTime(TimeOnly.MinValue);
        return TimeZoneInfo.ConvertTimeToUtc(_zone.IsInvalidTime(start) ? start.AddHours(1) : start, _zone);
    }
}
