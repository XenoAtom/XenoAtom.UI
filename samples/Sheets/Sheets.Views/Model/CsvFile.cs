// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Text;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>How a CSV file writes its cells.</summary>
/// <param name="Separator">What stands between two cells: a comma, a semicolon or a tab.</param>
/// <param name="IsAsShown">Whether numbers are written as the sheet shows them, such as €1,200.00, and not as plain ones with all their decimals.</param>
public readonly record struct CsvLook(char Separator, bool IsAsShown);

/// <summary>Reads and writes CSV files: cells as texts, with the same sign between them.</summary>
internal static class CsvFile
{
    private const double LetterWidth = 7.6;

    // 15 digits are what a number keeps. A longer one is a name, such as the one of an account.
    private const int MostDigits = 15;

    /// <summary>Reads the bytes of a file. Any thread can do this.</summary>
    /// <param name="data">The bytes.</param>
    /// <param name="separator">What stands between its cells. It is the sign that gives the same number of cells in most rows.</param>
    /// <returns>The cells of each row.</returns>
    public static List<string[]> Read(byte[] data, out char separator)
    {
        var text = Decode(data);
        separator = GuessSeparator(text);
        return Split(text, separator, int.MaxValue);
    }

    /// <summary>Makes a sheet of cells. Formulas stay texts: a file from somewhere else calculates nothing.</summary>
    /// <param name="book">The document.</param>
    /// <param name="name">The name of the sheet.</param>
    /// <param name="rows">The cells of each row.</param>
    /// <param name="culture">How the file writes numbers and dates.</param>
    /// <returns>The sheet, which is not in the document yet.</returns>
    /// <exception cref="InvalidDataException">There are more cells than a sheet has.</exception>
    public static Sheet Create(Workbook book, string name, List<string[]> rows, CultureInfo culture)
    {
        var columns = rows.Count == 0 ? 0 : rows.Max(static row => row.Length);
        if (rows.Count > Sheet.RowCount || columns > Sheet.ColumnCount)
        {
            throw new InvalidDataException(string.Create(CultureInfo.CurrentCulture, $"The file has {rows.Count:N0} rows and {columns:N0} columns. A sheet has {Sheet.RowCount:N0} and {Sheet.ColumnCount:N0}."));
        }

        var sheet = new Sheet(book, name, SheetColor.Grey);
        var looks = new Dictionary<NumberLook, CellLook>();
        var widths = new int[columns];
        for (var row = 0; row < rows.Count; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                var text = rows[row][column];
                if (text.Length == 0)
                {
                    continue;
                }

                var (value, number) = IsName(text) ? (text, null) : InputReader.Read(text, culture);
                CellLook? look = null;
                if (number is { } written && !looks.TryGetValue(written, out look))
                {
                    looks.Add(written, look = new CellLook { Number = written });
                }

                sheet.Cells.Set(new CellPosition(row, column), new CellContent(value, null, look));
                widths[column] = Math.Max(widths[column], Math.Min(text.Length, 40));
            }
        }

        for (var column = 0; column < columns; column++)
        {
            sheet.Columns.SetSize(column, 1, Math.Max(sheet.Columns.DefaultSize, (widths[column] * LetterWidth) + 20));
        }

        // A first row with titles stays in view.
        var used = new CellRange(0, 0, Math.Max(1, rows.Count), Math.Max(1, columns));
        if (SheetSort.WithoutTitles(sheet, used).Row is > 0 and <= 3 and var titles)
        {
            for (var row = 0; row < titles; row++)
            {
                sheet.RowLooks[row] = new CellLook { IsBold = true };
            }

            sheet.SetFrozen(new CellPanes(Rows: titles));
        }

        return sheet;
    }

    /// <summary>Finds out how a file writes its numbers: 1.5 or 1,5.</summary>
    /// <param name="rows">The cells of each row.</param>
    /// <param name="separator">What stands between them.</param>
    public static CultureInfo GuessCulture(List<string[]> rows, char separator)
    {
        var (points, commas) = (0, 0);
        foreach (var text in rows.Take(1000).SelectMany(static row => row))
        {
            // 1,234 can be both, so it says nothing.
            var at = text.AsSpan().LastIndexOfAny('.', ',');
            if (at > 0 && text.Length - at != 4 && !text.AsSpan(at + 1).ContainsAnyExceptInRange('0', '9') && !text.AsSpan(0, at).ContainsAnyExcept("0123456789.,-"))
            {
                // 1.2.2026 is a day.
                (points, commas) = text.AsSpan(0, at).Contains(text[at]) ? (points, commas) : text[at] == '.' ? (points + 1, commas) : (points, commas + 1);
            }
        }

        var own = CultureInfo.CurrentCulture;
        var hasComma = own.NumberFormat.NumberDecimalSeparator == ",";
        return commas > points ? hasComma ? own : CultureInfo.GetCultureInfo("de-DE")
            : points > 0 || separator == ',' ? hasComma ? CultureInfo.InvariantCulture : own
            : own;
    }

    /// <summary>Writes the cells of a sheet, in UTF-8.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <param name="look">How they are written.</param>
    /// <param name="culture">How numbers are written. Between commas they always have a point.</param>
    public static byte[] Write(Sheet sheet, CsvLook look, CultureInfo culture)
    {
        var text = new StringBuilder();
        var used = sheet.UsedRange ?? default;
        culture = look.Separator == ',' ? CultureInfo.InvariantCulture : culture;
        var (row, column) = (0, 0);
        foreach (var (cell, content) in sheet.Cells.GetCells(new CellRange(0, 0, used.RowEnd, used.ColumnEnd)).Where(static pair => pair.Content.IsFilled).OrderBy(static pair => pair.Cell.Row).ThenBy(static pair => pair.Cell.Column))
        {
            for (; row < cell.Row; row++, column = 0)
            {
                EndRow();
            }

            text.Append(look.Separator, cell.Column - column);
            column = cell.Column;
            var value = content.Value;
            Append(look.IsAsShown ? sheet.GetText(cell)
                : value.Kind != CellValueKind.Number ? value.ToString()
                : sheet.GetLook(cell).Number.Kind == NumberKind.Date && NumberLook.TryGetDate(value.Number, out var date) ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : value.Number.ToString(culture));
        }

        if (used.ColumnEnd > 0)
        {
            EndRow();
        }

        // Without this sign at the start, other spreadsheets take the letters for those of an old code page.
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ToString())];

        // All rows have the same number of cells.
        void EndRow() => text.Append(look.Separator, used.ColumnEnd - 1 - column).Append("\r\n");

        void Append(string one)
        {
            if (one.AsSpan().ContainsAny("\"\r\n") || one.Contains(look.Separator) || (one.Length > 0 && (one[0] == ' ' || one[^1] == ' ')))
            {
                text.Append('"').Append(one.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
            else
            {
                text.Append(one);
            }
        }
    }

    /// <summary>Gets whether digits are a name and no number: 007, or the number of an account. As a number they would lose some.</summary>
    private static bool IsName(string text) => text[0] is '\'' or '=' || (!text.AsSpan().ContainsAnyExceptInRange('0', '9') && (text.Length > MostDigits || (text[0] == '0' && text.Length > 1)));

    private static string Decode(byte[] data)
    {
        try
        {
            // It reads the signs at the start that say UTF-8 or UTF-16.
            using var reader = new StreamReader(new MemoryStream(data), new UTF8Encoding(false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(data);
        }
    }

    private static char GuessSeparator(string text)
    {
        // A comma comes last: in 1,5;2,5 both signs give equal rows, and the comma is the one in the numbers.
        var (best, most) = (',', 0);
        foreach (var separator in (ReadOnlySpan<char>)['\t', ';', ','])
        {
            // The rows that have as many cells as most others, when these are more than one.
            var rows = Split(text, separator, 50);
            var same = rows.Where(static row => row.Length > 1).GroupBy(static row => row.Length).Select(static group => group.Count()).DefaultIfEmpty().Max();
            if (same > most)
            {
                (best, most) = (separator, same);
            }
        }

        return best;
    }

    private static List<string[]> Split(string text, char separator, int most)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var quoted = new StringBuilder();
        var at = 0;
        while (at < text.Length && rows.Count < most)
        {
            if (text[at] == '"')
            {
                quoted.Clear();
                for (at++; at < text.Length; at++)
                {
                    if (text[at] != '"')
                    {
                        quoted.Append(text[at]);
                    }
                    else if (at + 1 < text.Length && text[at + 1] == '"')
                    {
                        quoted.Append('"');
                        at++;
                    }
                    else
                    {
                        at++;
                        break;
                    }
                }
            }

            // What stands behind the last quote belongs to the cell too, and nothing is lost.
            var rest = text.AsSpan(at);
            var end = rest.IndexOfAny(separator, '\r', '\n');
            var plain = end < 0 ? rest : rest[..end];
            row.Add(quoted.Length > 0 ? quoted.Append(plain).ToString() : plain.ToString());
            quoted.Clear();
            at += plain.Length;
            if (at >= text.Length)
            {
                break;
            }

            if (text[at] == separator)
            {
                at++;

                // A separator at the very end has an empty cell behind it.
                if (at == text.Length)
                {
                    row.Add("");
                }

                continue;
            }

            at += text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? 2 : 1;
            rows.Add([.. row]);
            row.Clear();
        }

        if (row.Count > 0)
        {
            rows.Add([.. row]);
        }

        return rows;
    }
}
