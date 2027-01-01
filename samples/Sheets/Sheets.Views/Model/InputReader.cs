// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace Sheets.Model;

/// <summary>Reads what somebody writes into a cell, and writes a cell so that somebody can go on with it.</summary>
public static class InputReader
{
    private static readonly string[] s_symbols = ["\u20ac", "$", "\u00a3", "\u00a5"];

    /// <summary>Reads a text that is no formula.</summary>
    /// <param name="text">What somebody has written.</param>
    /// <param name="culture">How they write numbers and dates.</param>
    /// <returns>The value, and how it was written: 12 % is a number, and looks like a percentage.</returns>
    public static (CellValue Value, NumberLook? Look) Read(string text, CultureInfo culture)
    {
        if (text.Length == 0)
        {
            return default;
        }

        // A text that looks like a number has this sign before it.
        if (text[0] == '\'')
        {
            return (text[1..], null);
        }

        var part = text.AsSpan().Trim();
        if (part.Length == 0)
        {
            return (text, null);
        }

        if (part.Equals("TRUE", StringComparison.OrdinalIgnoreCase) || part.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
        {
            return (part.Length == 4, null);
        }

        if (TryReadNumber(part, culture, out var number, out _))
        {
            return (number, null);
        }

        if (part is [.., '%'] && TryReadNumber(part[..^1].TrimEnd(), culture, out number, out var decimals))
        {
            return (number / 100, new NumberLook(NumberKind.Percent, decimals));
        }

        foreach (var symbol in s_symbols)
        {
            var isNegative = part[0] == '-';
            var rest = isNegative ? part[1..] : part;
            var amount = rest.StartsWith(symbol, StringComparison.Ordinal) ? rest[symbol.Length..].TrimStart() : rest.EndsWith(symbol, StringComparison.Ordinal) ? rest[..^symbol.Length].TrimEnd() : default;
            if (amount.Length > 0 && TryReadNumber(amount, culture, out number, out decimals))
            {
                return (isNegative ? -number : number, new NumberLook(NumberKind.Money, decimals == 0 ? 0 : Math.Max(2, decimals), symbol));
            }
        }

        if (part.Length >= 6 && (DateOnly.TryParseExact(part, "yyyy-M-d", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) || DateOnly.TryParseExact(part, "d", culture, DateTimeStyles.None, out date)))
        {
            return (NumberLook.GetNumber(date), new NumberLook(NumberKind.Date));
        }

        return (text, null);
    }

    /// <summary>Writes a value as somebody would write it, so that reading it gives the same one.</summary>
    /// <param name="value">The value.</param>
    /// <param name="look">How the cell writes its number.</param>
    /// <param name="culture">How numbers and dates are written.</param>
    /// <returns>The text.</returns>
    public static string Write(CellValue value, NumberLook look, CultureInfo culture)
    {
        switch (value.Kind)
        {
            case CellValueKind.Number when look.Kind == NumberKind.Date && NumberLook.TryGetDate(value.Number, out var date) && Math.Floor(value.Number) == value.Number:
                return date.ToString("d", culture);
            case CellValueKind.Number when look.Kind == NumberKind.Percent:
                // 0.07 * 100 is 7.000000000000001.
                return Math.Round(value.Number * 100, 10).ToString(culture) + "%";
            case CellValueKind.Number:
                return value.Number.ToString(culture);
            case CellValueKind.Text when value.Text is { Length: > 0 } text && (text[0] is '=' or '\'' || Read(text, culture).Value.Kind != CellValueKind.Text):
                return "'" + text;
            default:
                return value.ToString();
        }
    }

    /// <summary>Reads a number. Separators of thousands count only where they stand between three digits, so 1,5 is no 15.</summary>
    private static bool TryReadNumber(ReadOnlySpan<char> text, CultureInfo culture, out double number, out int decimals)
    {
        var format = culture.NumberFormat;
        (number, decimals) = (0, 0);
        if (!double.TryParse(text, NumberStyles.Number | NumberStyles.AllowExponent, culture, out number) || !double.IsFinite(number))
        {
            return false;
        }

        var point = text.IndexOf(format.NumberDecimalSeparator, StringComparison.Ordinal);
        var end = point < 0 ? text.Length : point;
        var digits = 0;
        for (var i = end - 1; i >= 0; i--)
        {
            if (char.IsAsciiDigit(text[i]))
            {
                digits++;
            }
            else if (format.NumberGroupSeparator.Length > 0 && text[i] == format.NumberGroupSeparator[0])
            {
                if (digits != 3)
                {
                    return false;
                }

                digits = 0;
            }
        }

        decimals = point < 0 ? 0 : Math.Min(NumberLook.MostDecimals, text.Length - point - format.NumberDecimalSeparator.Length);
        return digits <= 3 || !text.Contains(format.NumberGroupSeparator, StringComparison.Ordinal);
    }
}
