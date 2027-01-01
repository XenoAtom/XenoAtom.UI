// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>The titles that a <see cref="CellGrid"/> has by itself: A, B, C for the columns and 1, 2, 3 for the rows.</summary>
internal sealed class CellTitles : CellSource
{
    private static readonly CellTextStyle s_style = new() { Color = ThemeColor.InkSoft, Kind = TextKind.Numeric, Align = TextAlign.Center };

    private readonly CellArea _area;

    private CellTitles(CellAxis rows, CellAxis columns, CellArea area) : base(rows, columns) => _area = area;

    /// <summary>Makes the titles of columns.</summary>
    public static CellTitles ForColumns(CellAxis columns) => new(new CellAxis(1, 24), columns, CellArea.ColumnTitles);

    /// <summary>Makes the titles of rows.</summary>
    public static CellTitles ForRows(CellAxis rows) => new(rows, new CellAxis(1, 40), CellArea.RowTitles);

    /// <summary>Makes the empty cells above the titles of the rows.</summary>
    public static CellTitles ForCorner(CellAxis rows, CellAxis columns) => new(rows, columns, CellArea.Corner);

    /// <summary>Gives the titles of rows room for the largest number.</summary>
    public void MakeRoom()
    {
        var digits = 1;
        for (var count = Rows.Count; count >= 10; count /= 10)
        {
            digits++;
        }

        // Who shows the titles reads the size after this.
        using var untracked = Run.Untracked();
        var width = Math.Max(40, 20 + (8 * digits));
        if (Columns.GetSize(0) != width)
        {
            Columns.SetSize(0, 1, width);
        }
    }

    /// <inheritdoc/>
    internal override bool HasLongTexts => false;

    /// <inheritdoc/>
    public override void Show(CellPosition cell, in CellWriter writer)
    {
        Span<char> text = stackalloc char[12];
        writer.Text(text[..Write(cell, text)], s_style);
    }

    /// <inheritdoc/>
    public override string GetText(CellPosition cell)
    {
        Span<char> text = stackalloc char[12];
        return new string(text[..Write(cell, text)]);
    }

    private int Write(CellPosition cell, Span<char> text) => _area switch
    {
        CellArea.ColumnTitles => WriteLetters(cell.Column, text),
        CellArea.RowTitles => WriteNumber(cell.Row, text),
        _ => 0,
    };

    /// <summary>Writes the name of a column: A to Z, then AA, AB.</summary>
    public static int WriteLetters(int column, Span<char> text)
    {
        var length = 0;
        for (var rest = (long)column + 1; rest > 0; rest = (rest - 1) / 26)
        {
            text[length++] = (char)('A' + ((rest - 1) % 26));
        }

        text[..length].Reverse();
        return length;
    }

    private static int WriteNumber(int row, Span<char> text) => ((long)row + 1).TryFormat(text, out var length, default, System.Globalization.CultureInfo.InvariantCulture) ? length : 0;
}
