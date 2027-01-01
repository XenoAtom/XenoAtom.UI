// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Cells in the clipboard, with their formulas and looks. Another program takes the text beside it.</summary>
/// <param name="Cells">The cells that are not empty, or have a look.</param>
internal sealed record ClipboardCells(List<ClipboardCell> Cells)
{
    /// <summary>The name of the format.</summary>
    public const string Format = "application/x-xenoatom-sheets+json";

    /// <summary>Takes the cells of a range, without those of hidden rows and columns.</summary>
    public static ClipboardCells Take(Sheet sheet, CellRange range)
    {
        var (used, all) = (sheet.UsedRange, range.Clamp(sheet.Rows, sheet.Columns));
        var rows = GetShown(sheet.Rows, all.Row, range.IsWholeColumns ? used?.RowEnd ?? 0 : all.RowEnd);
        var columns = GetShown(sheet.Columns, all.Column, range.IsWholeRows ? used?.ColumnEnd ?? 0 : all.ColumnEnd);
        var hasMerges = sheet.Merges.Touches(all);
        var cells = new List<ClipboardCell>();
        foreach (var (row, rowAt) in rows)
        {
            foreach (var (column, columnAt) in columns)
            {
                // What is in merged cells belongs to their first one, and stands in the first one that is shown.
                var cell = new CellPosition(row, column);
                var origin = hasMerges && sheet.Merges.Find(cell) is { } merged && IsFirstShown(merged, cell) ? merged.Start : cell;
                var (value, formula, _) = sheet.GetContent(origin);
                var look = sheet.GetLook(origin);
                if (formula is not null || !value.IsEmpty || look != CellLook.Default)
                {
                    cells.Add(new ClipboardCell(rowAt, columnAt, origin.Row, origin.Column)
                    {
                        Formula = formula?.Text,
                        Number = value.Kind == CellValueKind.Number ? value.Number : null,
                        Text = value.Text,
                        Truth = value.Kind == CellValueKind.Truth ? value.Number != 0 : null,
                        Look = look == CellLook.Default ? null : look,
                    });
                }
            }
        }

        return new ClipboardCells(cells);

        bool IsFirstShown(CellRange merged, CellPosition cell)
            => IsHidden(sheet.Rows, merged.Row, cell.Row) && IsHidden(sheet.Columns, merged.Column, cell.Column);

        static bool IsHidden(CellAxis axis, int first, int end)
        {
            while (first < end && axis.IsHidden(first))
            {
                first++;
            }

            return first == end;
        }
    }

    public byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this, ClipboardJson.Default.ClipboardCells);

    /// <summary>Reads the format.</summary>
    /// <returns>The cells, or <see langword="null"/> when they are none. Any program can write to the clipboard.</returns>
    public static ClipboardCells? Read(ReadOnlySpan<byte> data)
    {
        try
        {
            return JsonSerializer.Deserialize(data, ClipboardJson.Default.ClipboardCells) is { Cells: { } cells } read && cells.All(static cell => cell is not null) ? read : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<(int Line, int At)> GetShown(CellAxis axis, int first, int end)
    {
        var lines = new List<(int, int)>();
        for (var line = first; line < end; line++)
        {
            if (!axis.IsHidden(line))
            {
                lines.Add((line, lines.Count));
            }
        }

        return lines;
    }
}

/// <summary>One of the <see cref="ClipboardCells"/>.</summary>
/// <param name="RowAt">Its row in the clipboard.</param>
/// <param name="ColumnAt">Its column there.</param>
/// <param name="Row">Its row in the sheet from which it comes.</param>
/// <param name="Column">Its column there.</param>
internal sealed record ClipboardCell(int RowAt, int ColumnAt, int Row, int Column)
{
    public string? Formula { get; init; }

    public double? Number { get; init; }

    public string? Text { get; init; }

    public bool? Truth { get; init; }

    public CellLook? Look { get; init; }

    /// <summary>Gets what it gives to another cell.</summary>
    public CellContent GetContent(CellPosition target)
    {
        if (Formula is not null)
        {
            return Model.Formula.TryParse(Formula, out var formula, out _) ? new CellContent(default, formula.Shift(target.Row - Row, target.Column - Column), Look) : new CellContent("=" + Formula, null, Look);
        }

        return new CellContent(Number is { } number && double.IsFinite(number) ? number : Truth is { } truth ? truth : Text is { } text ? text : default(CellValue), null, Look);
    }
}

[JsonSerializable(typeof(ClipboardCells))]
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
internal sealed partial class ClipboardJson : JsonSerializerContext;
