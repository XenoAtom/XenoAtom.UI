// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Writes and reads the names of cells, such as B7 and A1:C9.</summary>
public static class CellName
{
    /// <summary>Gets the letters of a column.</summary>
    public static string OfColumn(int column)
    {
        Span<char> text = stackalloc char[8];
        var at = text.Length;
        for (var rest = column + 1; rest > 0; rest = (rest - 1) / 26)
        {
            text[--at] = (char)('A' + ((rest - 1) % 26));
        }

        return text[at..].ToString();
    }

    /// <summary>Gets the name of a cell.</summary>
    public static string Of(CellPosition cell) => string.Create(CultureInfo.InvariantCulture, $"{OfColumn(cell.Column)}{cell.Row + 1}");

    /// <summary>Gets the name of a range.</summary>
    public static string Of(CellRange range)
    {
        if (range.IsWholeColumns)
        {
            return range.IsWholeRows ? "All" : $"{OfColumn(range.Column)}:{OfColumn(range.ColumnEnd - 1)}";
        }

        return range.IsWholeRows ? string.Create(CultureInfo.InvariantCulture, $"{range.Row + 1}:{range.RowEnd}")
            : range.IsOneCell ? Of(range.Start)
            : $"{Of(range.Start)}:{Of(new CellPosition(range.RowEnd - 1, range.ColumnEnd - 1))}";
    }

    /// <summary>Gets the name of a sheet as a formula writes it.</summary>
    public static string OfSheet(string name)
    {
        var isPlain = name.Length > 0 && char.IsLetter(name[0]) && name.All(static c => char.IsLetterOrDigit(c) || c == '_') && !FormulaReference.TryRead(name, 0, out _);
        return isPlain ? name : $"'{name.Replace("'", "''", StringComparison.Ordinal)}'";
    }
}
