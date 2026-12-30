// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Text;

/// <summary>A part of a date or of a time that a person changes on its own.</summary>
internal enum DatePart
{
    Day,
    Month,
    Year,
    Hour,
    Minute,
    Second,

    /// <summary>The word for the half of the day.</summary>
    Half,
}

/// <summary>A month of a calendar, with the days of it that the calendar can say.</summary>
/// <param name="Start">The <see cref="DateOnly.DayNumber"/> of its day 1. It can be before the first day that there is.</param>
/// <param name="First">Its first day.</param>
/// <param name="Last">Its last day.</param>
internal readonly record struct CalendarMonth(int Start, DateOnly First, DateOnly Last);

/// <summary>Reads and writes dates as people do in a culture, and counts in the months and years of its calendar.</summary>
/// <remarks>
/// It writes the short pattern of the culture with all digits of the year, and with the era where the calendar has more than one. Else a date could mean another one. It
/// never guesses which number is the day and which is the month: the culture says it, or the year in front.
/// </remarks>
internal sealed class DateText
{
    // The months of a common year of the Hebrew calendar have other numbers than those of a leap year: from the 6th on it is one less.
    private const int HebrewAdar = 6;

    // All fields of an app share it, because an app has one culture. It never changes, so another thread can have it too.
    private static DateText? s_current;

    private readonly CultureInfo _culture;
    private readonly Calendar _calendar;
    private readonly string _pattern;
    private readonly string _longPattern;
    private readonly string _titlePattern;
    private readonly string _order;
    private readonly bool _hasEras;
    private readonly bool _isHebrew;
    private readonly string?[] _days = new string?[32];

    // What can stand in a date beside its numbers. The longest is first, so that no name hides one that begins with it.
    private readonly string[] _monthNames;
    private readonly (string Name, int Era)[] _eras;
    private readonly string[] _weekdays;
    private readonly string[] _words;

    /// <summary>Initializes a new instance of the <see cref="DateText"/> class.</summary>
    /// <param name="culture">The culture.</param>
    /// <exception cref="NotSupportedException">The culture has a calendar whose months have no name that .NET knows.</exception>
    public DateText(CultureInfo culture)
    {
        var format = culture.DateTimeFormat;
        (_culture, _calendar) = (culture, format.Calendar);
        if (_calendar is EastAsianLunisolarCalendar)
        {
            throw new NotSupportedException($"A date cannot be shown in the {_calendar.GetType().Name}: .NET knows no names for its leap months. Use a culture with another calendar.");
        }

        _isHebrew = _calendar is HebrewCalendar;
        _hasEras = _calendar.Eras.Length > 1;
        First = Max(DateOnly.MinValue, FirstWholeDay(_calendar.MinSupportedDateTime));
        Last = DateOnly.FromDateTime(_calendar.MaxSupportedDateTime);
        (_pattern, _order) = GetPattern(format.ShortDatePattern);
        _longPattern = AddEra(format.LongDatePattern);
        _titlePattern = AddEra(format.YearMonthPattern);

        // Three years have a leap year and a common one among them, also in the Hebrew calendar.
        var months = new HashSet<string>(StringComparer.Ordinal);
        var month = GetMonth(Clamp(new DateOnly(2026, 6, 1)));
        for (var i = 0; i < 37; i++)
        {
            AddMonthNames(months, month.First);
            month = AddMonths(month, 1);
        }

        _monthNames = Sort(months);
        _weekdays = Sort(new HashSet<string>([.. format.DayNames, .. format.AbbreviatedDayNames, .. format.ShortestDayNames], StringComparer.Ordinal));
        var eras = new List<(string, int)>();
        foreach (var era in _calendar.Eras)
        {
            eras.Add((format.GetEraName(era), era));
            eras.Add((format.GetAbbreviatedEraName(era), era));
        }

        eras.RemoveAll(static era => string.IsNullOrWhiteSpace(era.Item1));
        eras.Sort(static (a, b) => b.Item1.Length - a.Item1.Length);
        _eras = [.. eras];
        var words = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pattern in (ReadOnlySpan<string>)[format.ShortDatePattern, format.LongDatePattern, format.YearMonthPattern, format.MonthDayPattern])
        {
            AddWords(words, pattern);
        }

        _words = Sort(words);
    }

    /// <summary>Gets the one for the culture of now.</summary>
    /// <exception cref="NotSupportedException">The culture has a calendar whose months have no name that .NET knows.</exception>
    public static DateText Current
    {
        get
        {
            var (current, culture) = (Volatile.Read(ref s_current), CultureInfo.CurrentCulture);
            if (current is null || !ReferenceEquals(current._culture, culture))
            {
                Volatile.Write(ref s_current, current = new DateText(culture));
            }

            return current;
        }
    }

    /// <summary>Gets the first day that the calendar knows.</summary>
    public DateOnly First { get; }

    /// <summary>Gets the last day that the calendar knows.</summary>
    public DateOnly Last { get; }

    /// <summary>Gets the culture.</summary>
    public CultureInfo Culture => _culture;

    /// <summary>Gets the day with which a week begins.</summary>
    public DayOfWeek FirstDayOfWeek => _culture.DateTimeFormat.FirstDayOfWeek;

    /// <summary>Gets whether the calendar can say a date.</summary>
    public bool Contains(DateOnly date) => date >= First && date <= Last;

    /// <summary>Gets the nearest date that the calendar can say.</summary>
    public DateOnly Clamp(DateOnly date) => date < First ? First : date > Last ? Last : date;

    /// <summary>Writes a date as it stands in a field. One that the calendar cannot say is written as in ISO 8601.</summary>
    public string Write(DateOnly date) => Write(date, _pattern);

    /// <summary>Writes a date with the name of its day and of its month.</summary>
    public string WriteLong(DateOnly date) => Write(date, _longPattern);

    /// <summary>Writes the month and the year of a date.</summary>
    public string WriteMonth(DateOnly date) => Write(date, _titlePattern);

    /// <summary>Writes the day of the month of a date.</summary>
    public string WriteDay(DateOnly date) => _days[GetDay(date)] ??= date.ToString("%d", _culture);

    /// <summary>Gets the short name of a day of the week.</summary>
    public string GetWeekday(DayOfWeek day) => _culture.DateTimeFormat.ShortestDayNames[(int)day];

    /// <summary>Gets the month of a date.</summary>
    public CalendarMonth GetMonth(DateOnly date)
    {
        date = Clamp(date);
        var start = date.DayNumber + 1 - GetDay(date);

        // Each month has 28 days at least. The calendars do not all tell the length of their first and last month right.
        var last = Math.Max(date.DayNumber, start + 27);
        while (last < Last.DayNumber && GetDay(DateOnly.FromDayNumber(last + 1)) != 1)
        {
            last++;
        }

        return new CalendarMonth(start, DateOnly.FromDayNumber(Math.Max(start, First.DayNumber)), DateOnly.FromDayNumber(Math.Min(last, Last.DayNumber)));
    }

    /// <summary>Gets another month. At the ends of the calendar it is the first or the last one.</summary>
    public CalendarMonth AddMonths(CalendarMonth month, int count)
    {
        for (; count > 0 && month.Last < Last; count--)
        {
            month = GetMonth(month.Last.AddDays(1));
        }

        for (; count < 0 && month.First > First; count++)
        {
            month = GetMonth(month.First.AddDays(-1));
        }

        return month;
    }

    /// <summary>Gets the month with the same name in another year. A leap month of a year without it is the one that has its place.</summary>
    public CalendarMonth AddYears(CalendarMonth month, int count)
    {
        if (!_isHebrew)
        {
            // All others have 12 months in each year. This also goes from one era to the next.
            return AddMonths(month, 12 * count);
        }

        var way = Math.Sign(count);
        for (; count != 0; count -= way)
        {
            var (year, name) = (GetYear(month.First) + way, GetHebrewName(month.First));
            while (way > 0 ? month.Last < Last : month.First > First)
            {
                month = AddMonths(month, way);
                if (GetYear(month.First) == year && (GetHebrewName(month.First) == name || (name == HebrewAdar && !IsLeap(year) && GetHebrewName(month.First) == HebrewAdar + 1)))
                {
                    break;
                }
            }
        }

        return month;
    }

    /// <summary>Gets a day of a month, or the nearest one that it has.</summary>
    public DateOnly GetDate(CalendarMonth month, int day)
    {
        var date = Math.Clamp((long)month.Start + day - 1, month.First.DayNumber, month.Last.DayNumber);
        return DateOnly.FromDayNumber((int)date);
    }

    /// <summary>Gets the day of the month.</summary>
    public int GetDay(DateOnly date) => _calendar.GetDayOfMonth(ToTime(date));

    /// <summary>Changes a part of a date.</summary>
    /// <param name="date">The date.</param>
    /// <param name="part">Its part.</param>
    /// <param name="steps">By how much.</param>
    /// <param name="day">The day of the month that somebody wants, for a month that has it.</param>
    public DateOnly Step(DateOnly date, DatePart part, int steps, int day)
    {
        date = Clamp(date);
        return part switch
        {
            DatePart.Month => GetDate(AddMonths(GetMonth(date), steps), day),
            DatePart.Year => GetDate(AddYears(GetMonth(date), steps), day),
            _ => DateOnly.FromDayNumber((int)Math.Clamp((long)date.DayNumber + steps, First.DayNumber, Last.DayNumber)),
        };
    }

    /// <summary>Reads a date.</summary>
    /// <param name="text">The text.</param>
    /// <param name="today">The day of now, for a text without a year.</param>
    /// <param name="isFinished">Whether somebody has written all. Before that, a year of two digits can be the start of one of four, and none can still come.</param>
    /// <param name="date">The date.</param>
    /// <returns>Whether the text is one date, and only one.</returns>
    public bool TryRead(ReadOnlySpan<char> text, DateOnly today, bool isFinished, out DateOnly date) => TryRead(text, today, isFinished, out date, out _);

    /// <summary>Finds the part of a date at a place in its text.</summary>
    public DatePart FindPart(ReadOnlySpan<char> text, int index)
    {
        if (!TryRead(text, First, isFinished: true, out _, out var places))
        {
            return DatePart.Day;
        }

        var (part, distance) = (DatePart.Day, int.MaxValue);
        Consider(DatePart.Day, places.Day, ref part, ref distance);
        Consider(DatePart.Month, places.Month, ref part, ref distance);
        Consider(DatePart.Year, places.Year, ref part, ref distance);
        return part;

        void Consider(DatePart candidate, Range place, ref DatePart best, ref int least)
        {
            var away = index < place.Start.Value ? place.Start.Value - index : Math.Max(0, index - place.End.Value);
            if (place.End.Value > 0 && away < least)
            {
                (best, least) = (candidate, away);
            }
        }
    }

    /// <summary>Finds the place of a part in the text of a date.</summary>
    public Range FindPlace(ReadOnlySpan<char> text, DatePart part)
        => !TryRead(text, First, isFinished: true, out _, out var places) ? .. : part switch
        {
            DatePart.Day => places.Day,
            DatePart.Month => places.Month,
            _ => places.Year,
        };

    private static DateTime ToTime(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    // The first day of a calendar can begin at noon.
    private static DateOnly FirstWholeDay(DateTime time) => DateOnly.FromDateTime(time.TimeOfDay == default ? time : time.AddDays(1));

    private static string[] Sort(HashSet<string> names)
    {
        names.RemoveWhere(static name => string.IsNullOrWhiteSpace(name));
        var sorted = names.ToArray();
        Array.Sort(sorted, static (a, b) => a.Length != b.Length ? b.Length - a.Length : string.CompareOrdinal(a, b));
        return sorted;
    }

    private string Write(DateOnly date, string pattern) => Contains(date) ? date.ToString(pattern, _culture) : date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private int GetYear(DateOnly date) => _calendar.GetYear(ToTime(date));

    private bool IsLeap(int year) => _calendar.GetMonthsInYear(year) > 12;

    /// <summary>Gets the place of a month in a Hebrew leap year, which has all names. The only Adar of a common year is the second one.</summary>
    private int GetHebrewName(DateOnly date)
    {
        var month = _calendar.GetMonth(ToTime(date));
        return month >= HebrewAdar && !IsLeap(GetYear(date)) ? month + 1 : month;
    }

    /// <summary>Makes the pattern of the field from the one of the culture, and tells the order of its parts.</summary>
    private (string Pattern, string Order) GetPattern(string pattern)
    {
        if (_isHebrew)
        {
            // Its numbers are letters, and so are its months. A name is easier to read than a letter for it.
            return ("d MMMM yyyy", "dMy");
        }

        var parts = DatePattern.Split(pattern);
        var order = "";
        for (var i = 0; i < parts.Count; i++)
        {
            var field = parts[i].IsField ? parts[i].Text : "g";
            switch (field[0])
            {
                case 'd' when field.Length > 2:
                case 'g':
                    break;
                case 'y':
                    // Two digits of a year can mean more than one.
                    order += 'y';
                    parts[i] = field.Length < 4 ? new DatePattern.Part("yyyy", IsField: true) : parts[i];
                    break;
                default:
                    order += field[0];
                    break;
            }
        }

        return order is "dMy" or "Mdy" or "yMd" or "ydM" ? (AddEra(string.Concat(parts.Select(static part => part.Written))), order) : (AddEra("yyyy-MM-dd"), "yMd");
    }

    private string AddEra(string pattern)
    {
        var parts = DatePattern.Split(pattern);
        if (!_hasEras || parts.Exists(static part => part.IsField && part.Text[0] == 'g'))
        {
            return pattern;
        }

        parts.Insert(Math.Max(0, parts.FindIndex(static part => part.IsField && part.Text[0] == 'y')), new DatePattern.Part("g", IsField: true));
        return string.Concat(parts.Select(static part => part.Text == "g" ? "g " : part.Written));
    }

    /// <summary>Adds the words that a pattern has around the numbers, such as the signs for year, month and day in Japanese.</summary>
    private static void AddWords(HashSet<string> words, string pattern)
    {
        // Signs that stand for themselves come one by one.
        var text = string.Concat(DatePattern.Split(pattern).Select(static part => part.IsField ? " " : part.Text));
        for (var i = 0; i < text.Length; i++)
        {
            var start = i;
            while (i < text.Length && DatePattern.IsLetter(text[i]))
            {
                i++;
            }

            words.Add(text[start..i]);
        }
    }

    private void AddMonthNames(HashSet<string> names, DateOnly date)
    {
        // A name can have another form beside a day. The Hebrew names have no short ones, and those of .NET call the only Adar of a common year the first one.
        ReadOnlySpan<string> patterns = ["MMMM", "d\u0001MMMM", "MMM", "d\u0001MMM"];
        foreach (var pattern in _isHebrew ? patterns[..2] : patterns)
        {
            var name = date.ToString(pattern, _culture);
            name = name[(name.IndexOf('\u0001', StringComparison.Ordinal) + 1)..].Trim().TrimEnd('.');

            // A month that is only a number is read as one.
            if (name.Length > 0 && !char.IsDigit(name[0]))
            {
                names.Add(name);
            }
        }
    }

    /// <summary>Gets the length of a name at the start of a text, or 0.</summary>
    private int Match(ReadOnlySpan<char> text, string name)
    {
        if (!_culture.CompareInfo.IsPrefix(text, name, CompareOptions.IgnoreCase, out var length) || length == 0)
        {
            return 0;
        }

        return length;
    }

    /// <summary>Gets whether a name ends at a place, and is not the start of a longer word or number.</summary>
    private static bool IsEnd(ReadOnlySpan<char> text, int index)
        => index >= text.Length || !(char.IsDigit(text[index - 1]) ? char.IsDigit(text[index]) : DatePattern.IsLetter(text[index]));

    private bool TryRead(ReadOnlySpan<char> text, DateOnly today, bool isFinished, out DateOnly date, out Places places)
    {
        (date, places) = (default, default);
        Span<Number> numbers = stackalloc Number[3];
        var count = 0;
        var era = Calendar.CurrentEra;
        Range name = default;
        for (var i = 0; i < text.Length;)
        {
            var rest = text[i..];
            var length = 0;
            if (char.IsDigit(rest[0]))
            {
                var value = 0;
                for (; length < rest.Length && char.IsDigit(rest[length]); length++)
                {
                    if (length == 9)
                    {
                        return false;
                    }

                    value = (value * 10) + CharUnicodeInfo.GetDecimalDigitValue(rest[length]);
                }

                if (!Add(numbers, ref count, new Number(value, length, i..(i + length))))
                {
                    return false;
                }
            }
            else if (!DatePattern.IsLetter(rest[0]))
            {
                // The space and the signs between the parts, and those that turn the direction of the text.
                if (!char.IsWhiteSpace(rest[0]) && !char.IsPunctuation(rest[0]) && char.GetUnicodeCategory(rest[0]) != UnicodeCategory.Format)
                {
                    return false;
                }

                length = 1;
            }
            else if (FindName(rest, _monthNames, out length))
            {
                if (name.End.Value > 0)
                {
                    return false;
                }

                name = i..(i + length);
            }
            else if (FindEra(rest, out length, out var found))
            {
                era = found;
            }
            else if (_hasEras && rest[0] == '元')
            {
                // The first year of an era has a sign of its own.
                length = 1;
                if (!Add(numbers, ref count, new Number(1, 1, i..(i + 1))))
                {
                    return false;
                }
            }
            else if (_isHebrew && TryReadHebrew(rest, out length, out var letters))
            {
                // A year is written without its thousands.
                if (!Add(numbers, ref count, letters > 30 ? new Number(letters < 1000 ? letters + 5000 : letters, 4, i..(i + length)) : new Number(letters, 1, i..(i + length))))
                {
                    return false;
                }
            }
            else if (!FindName(rest, _weekdays, out length) && !FindWord(rest, out length))
            {
                return false;
            }

            i += length;
        }

        return TryMake(text, numbers[..count], name, era, today, isFinished, out date, out places);
    }

    private static bool Add(Span<Number> numbers, ref int count, Number number)
    {
        if (count == numbers.Length)
        {
            return false;
        }

        numbers[count++] = number;
        return true;
    }

    private bool FindName(ReadOnlySpan<char> text, string[] names, out int length)
    {
        foreach (var name in names)
        {
            // A word of the pattern can follow without a space, as in Thai.
            length = Match(text, name);
            if (length > 0 && (IsEnd(text, length) || FindWord(text[length..], out _)))
            {
                return true;
            }
        }

        length = 0;
        return false;
    }

    private bool FindEra(ReadOnlySpan<char> text, out int length, out int era)
    {
        foreach (var (name, number) in _eras)
        {
            length = Match(text, name);
            if (length > 0 && IsEnd(text, length))
            {
                era = number;
                return true;
            }
        }

        (length, era) = (0, 0);
        return false;
    }

    // It can stand at a name without a space, as the "in" of Hebrew does.
    private bool FindWord(ReadOnlySpan<char> text, out int length)
    {
        foreach (var word in _words)
        {
            length = Match(text, word);
            if (length > 0)
            {
                return true;
            }
        }

        length = 0;
        return false;
    }

    /// <summary>Reads a number in Hebrew letters, such as <c>תשפ"ז</c>.</summary>
    private static bool TryReadHebrew(ReadOnlySpan<char> text, out int length, out int value)
    {
        // The thousands of a year can stand in front, with a sign behind them. A year is read without them.
        (length, value) = (text is ['ה', '\'' or '\u05F3', >= 'א' and <= 'ת', ..] ? 2 : 0, 0);
        var last = int.MaxValue;
        for (; length < text.Length; length++)
        {
            var letter = text[length];
            if (letter is '"' or '\'' or '\u05F3' or '\u05F4')
            {
                continue;
            }

            var number = letter switch
            {
                >= 'א' and <= 'ט' => letter - 'א' + 1,
                'י' => 10,
                'כ' => 20,
                'ל' => 30,
                'מ' => 40,
                'נ' => 50,
                'ס' => 60,
                'ע' => 70,
                'פ' => 80,
                'צ' => 90,
                'ק' => 100,
                'ר' => 200,
                'ש' => 300,
                'ת' => 400,
                _ => 0,
            };
            if (number == 0)
            {
                break;
            }

            // From the largest to the smallest. Only the largest letter can come twice, for 800 and 900.
            if (number > last || (number == last && number != 400))
            {
                return false;
            }

            (last, value) = (number, value + number);
        }

        return value > 0 && IsEnd(text, length);
    }

    private bool TryMake(ReadOnlySpan<char> text, ReadOnlySpan<Number> numbers, Range name, int era, DateOnly today, bool isFinished, out DateOnly date, out Places places)
    {
        (date, places) = (default, default);
        Number day, month = default, year = default;
        var hasName = name.End.Value > 0;
        var hasYear = numbers.Length == (hasName ? 2 : 3);
        if (!hasYear && !(isFinished && numbers.Length == (hasName ? 1 : 2)))
        {
            return false;
        }

        // Where the year is, when its digits say so.
        var at = -1;
        for (var i = 0; i < numbers.Length; i++)
        {
            if (numbers[i].Length > 2)
            {
                if (at >= 0 || !hasYear)
                {
                    return false;
                }

                at = i;
            }
        }

        var (yearIsFirst, dayIsFirst) = (_order[0] == 'y', _order.IndexOf('d', StringComparison.Ordinal) < _order.IndexOf('M', StringComparison.Ordinal));
        if (hasName)
        {
            if (hasYear)
            {
                at = at < 0 ? (yearIsFirst ? 0 : 1) : at;
                (year, day) = (numbers[at], numbers[1 - at]);
            }
            else
            {
                day = numbers[0];
            }
        }
        else
        {
            var rest = numbers;
            if (hasYear)
            {
                if (at < 0)
                {
                    at = yearIsFirst ? 0 : 2;
                }
                else if (at == 1 || (at == 2 && yearIsFirst))
                {
                    // Nothing says which one of the others is the day.
                    return false;
                }
                else if (at == 0 && !yearIsFirst)
                {
                    // The year in front, as in ISO 8601, has the month after it everywhere.
                    dayIsFirst = false;
                }

                year = numbers[at];
                rest = at == 0 ? numbers[1..] : numbers[..2];
            }

            (day, month) = dayIsFirst ? (rest[0], rest[1]) : (rest[1], rest[0]);
        }

        if (!TryGetYear(year, hasYear, today, isFinished, ref era, out var yearNumber))
        {
            return false;
        }

        try
        {
            var monthNumber = hasName ? FindMonth(text[name], yearNumber, era) : month.Value;
            if (monthNumber < 1 || monthNumber > _calendar.GetMonthsInYear(yearNumber, era) || day.Value < 1 || day.Value > _calendar.GetDaysInMonth(yearNumber, monthNumber, era))
            {
                return false;
            }

            date = DateOnly.FromDateTime(_calendar.ToDateTime(yearNumber, monthNumber, day.Value, 0, 0, 0, 0, era));
        }
        catch (ArgumentException)
        {
            // The calendar, or its era, does not have this year or this day. There is no way to ask for it.
            return false;
        }

        // The calendar counts on beyond the start of an era: 1 January of the first year of Reiwa was still in Heisei.
        if (_hasEras && _calendar.GetEra(ToTime(date)) != (era == Calendar.CurrentEra ? _calendar.Eras[0] : era))
        {
            return false;
        }

        places = new Places(day.Place, hasName ? name : month.Place, year.Place);
        return Contains(date);
    }

    private bool TryGetYear(Number number, bool hasYear, DateOnly today, bool isFinished, ref int era, out int year)
    {
        year = number.Value;
        if (!hasYear)
        {
            var now = ToTime(Clamp(today));
            (year, era) = (_calendar.GetYear(now), _calendar.GetEra(now));
            return true;
        }

        // An era counts from 1, and Taiwan from 1912. A short number is the whole year there.
        if (_hasEras || _calendar is TaiwanCalendar)
        {
            return isFinished || number.Length > 1;
        }

        if (number.Length == 2 && isFinished)
        {
            year = _calendar.ToFourDigitYear(year);
            return true;
        }

        return number.Length >= 4;
    }

    /// <summary>Finds the month of a year with a name, or 0. A leap month is only in some years.</summary>
    private int FindMonth(ReadOnlySpan<char> name, int year, int era)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var month = _calendar.GetMonthsInYear(year, era); month > 0; month--)
        {
            names.Clear();
            for (var day = 1; day <= 29; day += 14)
            {
                // The calendar can begin or end within the month.
                if (TryGetDate(year, month, day, era, out var date))
                {
                    AddMonthNames(names, date);
                    break;
                }
            }

            foreach (var candidate in names)
            {
                if (Match(name, candidate) == name.Length)
                {
                    return month;
                }
            }
        }

        return 0;
    }

    private bool TryGetDate(int year, int month, int day, int era, out DateOnly date)
    {
        try
        {
            date = DateOnly.FromDateTime(_calendar.ToDateTime(year, month, day, 0, 0, 0, 0, era));
            return Contains(date);
        }
        catch (ArgumentException)
        {
            date = default;
            return false;
        }
    }

    /// <summary>A number in the text, with how many digits it has.</summary>
    private readonly record struct Number(int Value, int Length, Range Place);

    /// <summary>Where the parts are in the text.</summary>
    private readonly record struct Places(Range Day, Range Month, Range Year);
}
