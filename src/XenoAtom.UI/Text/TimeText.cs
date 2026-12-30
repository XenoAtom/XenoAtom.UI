// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Text;

/// <summary>Reads and writes times as people do in a culture, with 12 or 24 hours.</summary>
internal sealed class TimeText
{
    private readonly CultureInfo _culture;
    private readonly string _pattern;
    private readonly string _longPattern;
    private readonly (string Name, bool IsAfternoon)[] _halves;
    private readonly string[] _words;

    /// <summary>Initializes a new instance of the <see cref="TimeText"/> class.</summary>
    /// <param name="culture">The culture.</param>
    public TimeText(CultureInfo culture)
    {
        _culture = culture;
        var format = culture.DateTimeFormat;
        var (am, pm) = (Fold(format.AMDesignator), Fold(format.PMDesignator));

        // Without a word for each half of the day, 12 hours would leave open which one is meant.
        var hasHalves = am.Length > 0 && pm.Length > 0 && am != pm;
        _pattern = IsWhole(format.ShortTimePattern, hasSeconds: false, hasHalves) ? format.ShortTimePattern : "HH:mm";
        _longPattern = IsWhole(format.LongTimePattern, hasSeconds: true, hasHalves) ? format.LongTimePattern : "HH:mm:ss";
        Has12Hours = Has(_pattern, 'h');

        // The longest is first, so that none hides one that begins with it. The English words are on many keyboards and work everywhere.
        var halves = new List<(string Name, bool IsAfternoon)>();
        if (hasHalves)
        {
            halves.AddRange([(am, false), (pm, true)]);
        }

        halves.AddRange([("am", false), ("pm", true)]);
        halves.Sort(static (a, b) => b.Name.Length - a.Name.Length);
        _halves = [.. halves];
        var words = new List<string>();
        foreach (var pattern in (ReadOnlySpan<string>)[format.ShortTimePattern, format.LongTimePattern])
        {
            foreach (var part in DatePattern.Split(pattern))
            {
                if (!part.IsField && Fold(part.Text) is { Length: > 0 } word && !words.Contains(word))
                {
                    words.Add(word);
                }
            }
        }

        words.Sort(static (a, b) => b.Length - a.Length);
        _words = [.. words];
    }

    /// <summary>Gets the culture.</summary>
    public CultureInfo Culture => _culture;

    /// <summary>Gets whether the text has a word for the half of the day.</summary>
    public bool Has12Hours { get; }

    /// <summary>Writes a time as it stands in a field: with seconds when it has some.</summary>
    public string Write(TimeOnly time) => time.ToString(time.Second != 0 ? _longPattern : _pattern, _culture);

    /// <summary>Reads a time.</summary>
    /// <param name="text">The text.</param>
    /// <param name="isFinished">Whether somebody has written all. Before that, a short form such as <c>9</c> can become another time.</param>
    /// <param name="time">The time.</param>
    /// <returns>Whether the text is one time, and only one.</returns>
    public bool TryRead(ReadOnlySpan<char> text, bool isFinished, out TimeOnly time) => TryRead(text, isFinished, out time, out _);

    /// <summary>Finds the part of a time at a place in its text.</summary>
    public DatePart FindPart(ReadOnlySpan<char> text, int index)
    {
        if (!TryRead(text, isFinished: true, out _, out var places))
        {
            return DatePart.Hour;
        }

        var (part, distance) = (DatePart.Hour, int.MaxValue);
        ReadOnlySpan<(DatePart, Range)> all = [(DatePart.Hour, places.Hour), (DatePart.Minute, places.Minute), (DatePart.Second, places.Second), (DatePart.Half, places.Half)];
        foreach (var (candidate, place) in all)
        {
            var away = index < place.Start.Value ? place.Start.Value - index : Math.Max(0, index - place.End.Value);
            if (place.End.Value > 0 && away < distance)
            {
                (part, distance) = (candidate, away);
            }
        }

        return part;
    }

    /// <summary>Finds the place of a part in the text of a time.</summary>
    public Range FindPlace(ReadOnlySpan<char> text, DatePart part)
        => !TryRead(text, isFinished: true, out _, out var places) ? .. : part switch
        {
            DatePart.Minute => places.Minute,
            DatePart.Second => places.Second,
            DatePart.Half => places.Half,
            _ => places.Hour,
        };

    /// <summary>Changes a part of a time. A time never goes to another day: there it stays as it is.</summary>
    public static TimeOnly Step(TimeOnly time, DatePart part, int steps)
    {
        var ticks = part switch
        {
            // There are only two halves, so both ways lead to the other one.
            DatePart.Half => time.Hour < 12 ? 12 * TimeSpan.TicksPerHour : -12 * TimeSpan.TicksPerHour,
            DatePart.Minute => steps * TimeSpan.TicksPerMinute,
            DatePart.Second => steps * TimeSpan.TicksPerSecond,
            _ => steps * TimeSpan.TicksPerHour,
        };
        ticks += time.Ticks;
        return ticks is >= 0 and < TimeSpan.TicksPerDay ? new TimeOnly(ticks) : time;
    }

    private static bool Has(string pattern, char field)
    {
        foreach (var part in DatePattern.Split(pattern))
        {
            if (part.IsField && part.Text[0] == field)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWhole(string pattern, bool hasSeconds, bool hasHalves)
        => Has(pattern, 'm') && Has(pattern, 's') == hasSeconds && (Has(pattern, 'H') || (Has(pattern, 'h') && Has(pattern, 't') && hasHalves));

    /// <summary>Leaves only the letters of a word, so <c>a.m.</c> and <c>AM</c> are one.</summary>
    private static string Fold(string word) => string.Concat(word.Where(DatePattern.IsLetter));

    private bool TryRead(ReadOnlySpan<char> text, bool isFinished, out TimeOnly time, out Places places)
    {
        (time, places) = (default, default);
        Span<int> values = stackalloc int[3];
        Span<Range> ranges = stackalloc Range[3];
        ranges.Clear();
        var (count, digits, lastDigits) = (0, 0, 0);
        bool? isAfternoon = null;
        for (var i = 0; i < text.Length;)
        {
            var rest = text[i..];
            var length = 0;
            if (char.IsDigit(rest[0]))
            {
                var value = 0;
                for (; length < rest.Length && char.IsDigit(rest[length]); length++)
                {
                    if (length == 4)
                    {
                        return false;
                    }

                    value = (value * 10) + CharUnicodeInfo.GetDecimalDigitValue(rest[length]);
                }

                if (count == values.Length)
                {
                    return false;
                }

                (values[count], ranges[count]) = (value, i..(i + length));
                digits = Math.Max(digits, length);
                lastDigits = length;
                count++;
            }
            else if (!DatePattern.IsLetter(rest[0]))
            {
                if (!char.IsWhiteSpace(rest[0]) && !char.IsPunctuation(rest[0]) && char.GetUnicodeCategory(rest[0]) != UnicodeCategory.Format)
                {
                    return false;
                }

                length = 1;
            }
            else if (FindHalf(rest, out length, out var found))
            {
                if (isAfternoon is not null)
                {
                    return false;
                }

                (isAfternoon, places) = (found, places with { Half = i..(i + length) });
            }
            else if (!FindWord(rest, out length))
            {
                return false;
            }

            i += length;
        }

        if (count == 0)
        {
            return false;
        }

        // 1505 is a time that somebody writes fast.
        var isShort = count == 1 || lastDigits == 1;
        if (count == 1 && digits > 2)
        {
            values[1] = values[0] % 100;
            values[0] /= 100;
        }
        else if (digits > 2)
        {
            return false;
        }

        // With 12 hours the word is needed too. Without it the hour is one of 24, as it can still become while somebody writes.
        if (!isFinished && (isShort || (Has12Hours && isAfternoon is null)))
        {
            return false;
        }

        var hour = values[0];
        if (isAfternoon is { } half)
        {
            if (hour is < 1 or > 12)
            {
                return false;
            }

            hour = (hour % 12) + (half ? 12 : 0);
        }

        if (hour > 23 || values[1] > 59 || values[2] > 59)
        {
            return false;
        }

        time = new TimeOnly(hour, values[1], values[2]);
        places = places with { Hour = ranges[0], Minute = ranges[1], Second = ranges[2] };
        return true;
    }

    private bool FindHalf(ReadOnlySpan<char> text, out int length, out bool isAfternoon)
    {
        foreach (var (name, half) in _halves)
        {
            length = Match(text, name);
            if (length > 0 && (length == text.Length || !DatePattern.IsLetter(text[length])))
            {
                isAfternoon = half;
                return true;
            }
        }

        (length, isAfternoon) = (0, false);
        return false;
    }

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

    /// <summary>Gets how much of a text is a word, whatever stands between its letters, or 0.</summary>
    private int Match(ReadOnlySpan<char> text, string word)
    {
        var (i, found) = (0, 0);
        for (; i < text.Length && found < word.Length; i++)
        {
            if (DatePattern.IsLetter(text[i]))
            {
                if (char.ToUpper(text[i], _culture) != char.ToUpper(word[found], _culture))
                {
                    return 0;
                }

                found++;
            }
            else if (char.IsDigit(text[i]))
            {
                return 0;
            }
        }

        return found == word.Length ? i : 0;
    }

    /// <summary>Where the parts are in the text.</summary>
    private readonly record struct Places(Range Hour, Range Minute, Range Second, Range Half);
}
