// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Sheets.Model;

/// <summary>How a number is written.</summary>
public enum NumberKind
{
    /// <summary>As it is, with as many digits as it needs.</summary>
    General,

    /// <summary>With separators and a fixed number of decimals.</summary>
    Number,

    /// <summary>With the sign of a currency. What is below zero is red.</summary>
    Money,

    /// <summary>As a part of a hundred.</summary>
    Percent,

    /// <summary>As a date.</summary>
    Date,
}

/// <summary>How the number of a cell is written.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Decimals">The digits behind the point.</param>
/// <param name="Symbol">The sign of the currency.</param>
public readonly record struct NumberLook(NumberKind Kind, int Decimals = 0, string? Symbol = null)
{
    /// <summary>The most digits behind the point.</summary>
    public const int MostDecimals = 9;

    private static readonly string[] s_formats = [.. Enumerable.Range(0, MostDecimals + 1).Select(static count => $"N{count}")];

    /// <summary>The first day of a date as a number. Day 1 is the last one of 1899.</summary>
    private static readonly DateOnly s_start = new(1899, 12, 30);

    /// <summary>Gets a date as a number.</summary>
    public static double GetNumber(DateOnly date) => date.DayNumber - s_start.DayNumber;

    /// <summary>Gets the date of a number.</summary>
    public static bool TryGetDate(double number, out DateOnly date)
    {
        var day = Math.Floor(number) + s_start.DayNumber;
        var isDate = day >= 0 && day <= DateOnly.MaxValue.DayNumber;
        date = isDate ? DateOnly.FromDayNumber((int)day) : default;
        return isDate;
    }

    /// <summary>Gets the same look with more or fewer digits behind the point.</summary>
    public NumberLook WithDecimals(int change) => Kind switch
    {
        NumberKind.Date => this,
        NumberKind.General => new NumberLook(NumberKind.Number, Math.Clamp(2 + change, 0, MostDecimals)),
        _ => this with { Decimals = Math.Clamp(Decimals + change, 0, MostDecimals) },
    };

    /// <summary>Writes a value for the cell.</summary>
    /// <param name="value">The value.</param>
    /// <param name="culture">How numbers and dates are written.</param>
    /// <param name="text">Gets the text.</param>
    /// <returns>The length, or -1 when it does not fit. A text never goes through here.</returns>
    public int Write(double value, CultureInfo culture, Span<char> text)
    {
        var length = 0;
        switch (Kind)
        {
            case NumberKind.Number:
                return value.TryFormat(text, out length, s_formats[Decimals], culture) ? length : -1;
            case NumberKind.Percent:
                return AppendNumber(value * 100, culture, text, ref length) && Append(culture.NumberFormat.PercentSymbol, text, ref length) ? length : -1;
            case NumberKind.Money:
                // A number that is rounded to zero has no sign.
                var rounded = Math.Round(value, Decimals, MidpointRounding.AwayFromZero);
                return Append(rounded < 0 ? culture.NumberFormat.NegativeSign : "", text, ref length) && Append(Symbol, text, ref length) && AppendNumber(Math.Abs(rounded), culture, text, ref length) ? length : -1;
            case NumberKind.Date when TryGetDate(value, out var date):
                return date.TryFormat(text, out length, "d", culture) ? length : -1;
            default:
                var size = Math.Abs(value);
                return value.TryFormat(text, out length, size is 0 or (>= 1e-6 and < 1e15) ? "0.#########" : "0.######E+0", culture) ? length : -1;
        }
    }

    private bool AppendNumber(double value, CultureInfo culture, Span<char> text, ref int length)
    {
        var fits = value.TryFormat(text[length..], out var count, s_formats[Decimals], culture);
        length += count;
        return fits;
    }

    private static bool Append(string? part, Span<char> text, ref int length)
    {
        var fits = part.AsSpan().TryCopyTo(text[length..]);
        length += fits ? part?.Length ?? 0 : 0;
        return fits;
    }
}
