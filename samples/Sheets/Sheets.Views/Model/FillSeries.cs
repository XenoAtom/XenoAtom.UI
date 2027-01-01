// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Sheets.Model;

/// <summary>Goes on with what is in some cells: 1, 3 with 5, a date with the next day or the next month, and Jan with Feb.</summary>
internal sealed class FillSeries
{
    private static readonly CellError s_noDate = new("#NUM!", "There is no such date. The last one is in the year 9999.");

    private readonly Func<int, CellValue> _get;

    private FillSeries(Func<int, CellValue> get) => _get = get;

    /// <summary>Finds how some cells go on.</summary>
    /// <param name="seeds">Their values, from the first one to the last.</param>
    /// <param name="isDate">Whether their numbers are dates.</param>
    /// <param name="culture">The language of the months and the days.</param>
    /// <returns>It, or <see langword="null"/> when the cells are only repeated.</returns>
    public static FillSeries? Find(IReadOnlyList<CellValue> seeds, bool isDate, CultureInfo culture)
    {
        if (seeds.Count == 0)
        {
            return null;
        }

        if (seeds.All(static seed => seed.Kind == CellValueKind.Number))
        {
            return isDate ? FindDates(seeds) : FindNumbers(seeds);
        }

        if (!seeds.All(static seed => seed.Kind == CellValueKind.Text))
        {
            return null;
        }

        var format = culture.DateTimeFormat;
        string[][] lists = [format.AbbreviatedMonthNames[..12], format.MonthNames[..12], format.AbbreviatedDayNames, format.DayNames];
        foreach (var names in lists)
        {
            var places = seeds.Select(seed => Array.FindIndex(names, name => name.Equals(seed.Text, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (places.Contains(-1))
            {
                continue;
            }

            var step = places.Length == 1 ? 1 : Wrap(places[1] - places[0], names.Length);
            if (Enumerable.Range(1, places.Length - 1).All(i => Wrap(places[i] - places[i - 1], names.Length) == step))
            {
                return new FillSeries(at => names[Wrap(places[0] + (step * at), names.Length)]);
            }
        }

        return null;
    }

    /// <summary>Gets a value.</summary>
    /// <param name="at">Its place, 0 for the first cell. Before it are those below zero.</param>
    /// <returns>The value. It is an error when the calendar ends before it.</returns>
    public CellValue Get(int at) => _get(at);

    private static int Wrap(int value, int count) => ((value % count) + count) % count;

    private static FillSeries? FindNumbers(IReadOnlyList<CellValue> seeds)
    {
        // With decimals 0.1, 0.2 goes on with 0.3, and not with 0.30000000000000004.
        if (seeds.Any(static seed => Math.Abs(seed.Number) > 1e15))
        {
            return null;
        }

        var (first, step) = ((decimal)seeds[0].Number, seeds.Count == 1 ? 1 : (decimal)seeds[1].Number - (decimal)seeds[0].Number);
        return Enumerable.Range(1, seeds.Count - 1).All(i => (decimal)seeds[i].Number - (decimal)seeds[i - 1].Number == step) ? new FillSeries(at => (double)(first + (step * at))) : null;
    }

    private static FillSeries? FindDates(IReadOnlyList<CellValue> seeds)
    {
        var dates = new DateOnly[seeds.Count];
        for (var i = 0; i < dates.Length; i++)
        {
            if (!NumberLook.TryGetDate(seeds[i].Number, out dates[i]))
            {
                return null;
            }
        }

        var months = dates.Length < 2 ? 0 : GetMonth(dates[1]) - GetMonth(dates[0]);
        if (months != 0 && Enumerable.Range(1, dates.Length - 1).All(i => AddMonths(dates[0], (long)months * i) == dates[i]))
        {
            return new FillSeries(at => AddMonths(dates[0], (long)months * at) is { } date ? NumberLook.GetNumber(date) : s_noDate);
        }

        return FindNumbers(seeds) is { } days ? new FillSeries(at => days.Get(at) is var day && NumberLook.TryGetDate(day.Number, out _) ? day : s_noDate) : null;

        static DateOnly? AddMonths(DateOnly date, long months)
            => GetMonth(date) + months is >= 12 + 1 and <= (9999 * 12) + 12 ? date.AddMonths((int)months) : null;

        static int GetMonth(DateOnly date) => (date.Year * 12) + date.Month;
    }
}
