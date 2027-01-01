// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>One end of a reference.</summary>
/// <param name="Row">The row, or -1 for a whole column.</param>
/// <param name="Column">The column, or -1 for a whole row.</param>
/// <param name="IsRowFixed">Whether the row stays when the formula goes to another cell, as in A$1.</param>
/// <param name="IsColumnFixed">Whether the column stays.</param>
public readonly record struct ReferenceEnd(int Row, int Column, bool IsRowFixed, bool IsColumnFixed)
{
    internal void Write(System.Text.StringBuilder text)
    {
        if (Column >= 0)
        {
            text.Append(IsColumnFixed ? "$" : "").Append(CellName.OfColumn(Column));
        }

        if (Row >= 0)
        {
            text.Append(IsRowFixed ? "$" : "").Append(CultureInfo.InvariantCulture, $"{Row + 1}");
        }
    }
}

/// <summary>The cells to which a formula refers: A1, $A$1, A1:B9, A:C, 2:4, each also with a sheet before it.</summary>
/// <param name="Sheet">The name of the sheet, or <see langword="null"/> for the one of the formula.</param>
/// <param name="From">One end.</param>
/// <param name="To">The other one, or the same for a single cell.</param>
/// <param name="IsRange">Whether it is written with two ends.</param>
public sealed record FormulaReference(string? Sheet, ReferenceEnd From, ReferenceEnd To, bool IsRange)
{
    // No sheet is larger.
    private const int MostRows = 10_000_000;
    private const int MostColumns = 18_278;

    /// <summary>Gets where it stands in the formula.</summary>
    public int Start { get; init; }

    /// <summary>Gets how many characters it has there.</summary>
    public int Length { get; init; }

    /// <summary>Gets the cells.</summary>
    public CellRange Range { get; } = From.Row < 0 ? CellRange.Columns(Math.Min(From.Column, To.Column), Math.Abs(From.Column - To.Column) + 1)
        : From.Column < 0 ? CellRange.Rows(Math.Min(From.Row, To.Row), Math.Abs(From.Row - To.Row) + 1)
        : CellRange.Between(new CellPosition(From.Row, From.Column), new CellPosition(To.Row, To.Column));

    /// <summary>Makes a reference to a range that somebody points at.</summary>
    public static FormulaReference Of(string? sheet, CellRange range)
    {
        var (row, column) = (range.IsWholeColumns ? -1 : range.Row, range.IsWholeRows ? -1 : range.Column);
        var (lastRow, lastColumn) = (range.IsWholeColumns ? -1 : range.RowEnd - 1, range.IsWholeRows ? -1 : range.ColumnEnd - 1);
        return new FormulaReference(sheet, new ReferenceEnd(row, column, false, false), new ReferenceEnd(lastRow, lastColumn, false, false), !range.IsOneCell);
    }

    /// <summary>Gets the reference of the same formula in another cell.</summary>
    /// <returns>It, or <see langword="null"/> when there is no such cell.</returns>
    public FormulaReference? Shift(int rows, int columns)
    {
        return Shift(From) is { } begin && Shift(To) is { } end ? new FormulaReference(Sheet, begin, end, IsRange) { Start = Start, Length = Length } : null;

        ReferenceEnd? Shift(ReferenceEnd old)
        {
            var row = old.Row < 0 || old.IsRowFixed ? old.Row : old.Row + rows;
            var column = old.Column < 0 || old.IsColumnFixed ? old.Column : old.Column + columns;
            return (old.Row >= 0 && row is < 0 or >= MostRows) || (old.Column >= 0 && column is < 0 or >= MostColumns) ? null : old with { Row = row, Column = column };
        }
    }

    /// <summary>Gets the same kind of reference to another range, such as after a row was inserted.</summary>
    public FormulaReference WithRange(CellRange range)
    {
        var (begin, end) = (From, To);
        if (From.Row >= 0)
        {
            var (first, last) = From.Row <= To.Row ? (range.Row, range.RowEnd - 1) : (range.RowEnd - 1, range.Row);
            (begin, end) = (begin with { Row = first }, end with { Row = last });
        }

        if (From.Column >= 0)
        {
            var (first, last) = From.Column <= To.Column ? (range.Column, range.ColumnEnd - 1) : (range.ColumnEnd - 1, range.Column);
            (begin, end) = (begin with { Column = first }, end with { Column = last });
        }

        return new FormulaReference(Sheet, begin, end, IsRange) { Start = Start, Length = Length };
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        var text = new System.Text.StringBuilder();
        if (Sheet is not null)
        {
            text.Append(CellName.OfSheet(Sheet)).Append('!');
        }

        From.Write(text);
        if (IsRange)
        {
            To.Write(text.Append(':'));
        }

        return text.ToString();
    }

    /// <summary>Reads a reference at a place in a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The place.</param>
    /// <param name="reference">Gets it, with its length.</param>
    /// <returns>Whether there is one, and no longer name that only begins like one.</returns>
    public static bool TryRead(ReadOnlySpan<char> text, int start, out FormulaReference? reference)
    {
        reference = null;
        var at = start;
        string? sheet = null;
        if (TryReadSheet(text, ref at, out var name))
        {
            sheet = name;
        }

        if (!TryReadEnd(text, ref at, out var from))
        {
            return false;
        }

        // A letter alone or a number alone is only the first half of A:C or 2:4.
        var (to, isRange) = (from, false);
        var second = at + 1;
        if (at < text.Length && text[at] == ':' && TryReadEnd(text, ref second, out var end) && end.Row < 0 == from.Row < 0 && end.Column < 0 == from.Column < 0)
        {
            (to, at, isRange) = (end, second, true);
        }
        else if (from.Row < 0 || from.Column < 0)
        {
            return false;
        }

        if (at < text.Length && (char.IsLetterOrDigit(text[at]) || text[at] is '_' or '(' or '!'))
        {
            return false;
        }

        reference = new FormulaReference(sheet, from, to, isRange) { Start = start, Length = at - start };
        return true;
    }

    /// <summary>Reads the name of a sheet with its exclamation mark.</summary>
    private static bool TryReadSheet(ReadOnlySpan<char> text, ref int at, out string name)
    {
        name = "";
        var i = at;
        if (i < text.Length && text[i] == '\'')
        {
            var found = new System.Text.StringBuilder();
            for (i++; i < text.Length; i++)
            {
                if (text[i] != '\'')
                {
                    found.Append(text[i]);
                }
                else if (i + 1 < text.Length && text[i + 1] == '\'')
                {
                    found.Append(text[i++]);
                }
                else
                {
                    break;
                }
            }

            name = found.ToString();
            i++;
        }
        else
        {
            while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
            {
                i++;
            }

            name = text[at..i].ToString();
        }

        if (name.Length == 0 || i >= text.Length || text[i] != '!')
        {
            return false;
        }

        at = i + 1;
        return true;
    }

    private static bool TryReadEnd(ReadOnlySpan<char> text, ref int at, out ReferenceEnd end)
    {
        var i = at;
        var (row, column) = (-1, -1);
        var isColumnFixed = i < text.Length && text[i] == '$';
        i += isColumnFixed ? 1 : 0;
        var letters = i;
        var number = 0;
        for (; i < text.Length && char.IsAsciiLetter(text[i]) && i - letters < 4; i++)
        {
            number = (number * 26) + (text[i] & ~0x20) - 'A' + 1;
        }

        var hasColumn = i > letters;
        column = hasColumn ? number - 1 : -1;

        // The sign of $2:$4 belongs to the row.
        var isRowFixed = hasColumn ? i < text.Length && text[i] == '$' : isColumnFixed;
        i += hasColumn && isRowFixed ? 1 : 0;
        var digits = i;
        long value = 0;
        for (; i < text.Length && char.IsAsciiDigit(text[i]) && i - digits < 9; i++)
        {
            value = (value * 10) + text[i] - '0';
        }

        row = i > digits ? (int)value - 1 : -1;
        end = new ReferenceEnd(row, column, isRowFixed, hasColumn && isColumnFixed);
        if ((!hasColumn && i == digits) || (hasColumn && i == digits && isRowFixed) || (i > digits && row < 0) || row >= MostRows || column >= MostColumns)
        {
            return false;
        }

        at = i;
        return true;
    }
}
