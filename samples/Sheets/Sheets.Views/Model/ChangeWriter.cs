// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Does in the document what somebody does in the grid: each <see cref="CellChange"/> becomes one step.</summary>
internal static class ChangeWriter
{
    /// <summary>Does a change.</summary>
    /// <param name="sheet">The sheet that gets the values.</param>
    /// <param name="change">What somebody does.</param>
    /// <param name="origin">The sheet from which the values come, for cells that are moved or copied.</param>
    /// <returns><see langword="null"/>, or what is wrong, for the user.</returns>
    public static string? Write(Sheet sheet, CellChange change, Sheet? origin)
    {
        using var edit = sheet.Book.Edit(GetName(change));
        edit.Place = (sheet, change.Targets[0]);
        var error = change.Kind switch
        {
            CellChangeKind.Edit => Type(edit, sheet, change),
            CellChangeKind.Clear => Clear(edit, sheet, change),
            CellChangeKind.Paste => Paste(edit, sheet, change),
            CellChangeKind.Fill => Fill(edit, sheet, change),
            CellChangeKind.Move => Move(edit, sheet, change, origin ?? sheet),
            _ => throw new NotSupportedException($"{change.Kind} is not used: the document has its own history."),
        };
        if (error is null)
        {
            edit.Commit();
        }

        return error;
    }

    private static string GetName(CellChange change) => change.Kind switch
    {
        CellChangeKind.Edit => "Writing",
        CellChangeKind.Clear => "Clear",
        CellChangeKind.Paste => "Paste",
        CellChangeKind.Fill => "Fill",
        _ => change.KeepsOrigin ? "Copy" : "Move",
    };

    private static string? Type(BookEdit edit, Sheet sheet, CellChange change)
    {
        // Ctrl+Enter writes into all selected cells. The references go along, as if the cell was copied.
        var origin = change.Origin?.Start ?? change.Targets[0].Start;
        var (content, number, error) = ReadInput(change.GetText(origin));
        if (error is not null)
        {
            return error;
        }

        foreach (var cell in change.Cells)
        {
            var formula = content.Formula?.Shift(cell.Row - origin.Row, cell.Column - origin.Column);
            SetTyped(edit, sheet, cell, content.Value, formula, number);
        }

        return null;
    }

    private static string? Clear(BookEdit edit, Sheet sheet, CellChange change)
    {
        foreach (var cell in change.Cells)
        {
            edit.Set(sheet, cell, default(CellValue));
        }

        return null;
    }

    private static string? Paste(BookEdit edit, Sheet sheet, CellChange change)
    {
        if (change.Clipboard is { } data && data.Formats.TryGetValue(ClipboardCells.Format, out var bytes) && ClipboardCells.Read(bytes.Span) is { } own)
        {
            var cells = own.Cells.DistinctBy(static cell => (cell.RowAt, cell.ColumnAt)).ToDictionary(static cell => new CellPosition(cell.RowAt, cell.ColumnAt));
            foreach (var cell in change.Cells)
            {
                edit.Set(sheet, cell, change.GetOrigin(cell) is { } at && cells.TryGetValue(at, out var content) ? content.GetContent(cell) : default);
            }

            return null;
        }

        foreach (var cell in change.Cells)
        {
            // What another program writes as a formula and we cannot read stays there as a text.
            var text = change.GetText(cell);
            var (content, number, error) = ReadInput(text);
            SetTyped(edit, sheet, cell, error is null ? content.Value : text, content.Formula, number);
        }

        return null;
    }

    private static string? Fill(BookEdit edit, Sheet sheet, CellChange change)
    {
        var isVertical = change.Direction is CellDirection.Up or CellDirection.Down;
        var seeds = change.Origin!.Value.Clamp(sheet.Rows, sheet.Columns);
        var series = new Dictionary<int, FillSeries?>();
        var (first, count) = isVertical ? (seeds.Row, seeds.RowCount) : (seeds.Column, seeds.ColumnCount);

        // Hidden rows and columns do not count, neither in the cells that it goes on with nor in the new ones.
        var lines = isVertical ? sheet.Rows : sheet.Columns;
        foreach (var cell in change.Cells)
        {
            if (change.GetOrigin(cell) is not { } origin)
            {
                continue;
            }

            var content = sheet.GetContent(origin);
            if (content.Formula is { } formula)
            {
                edit.Set(sheet, cell, content with { Formula = formula.Shift(cell.Row - origin.Row, cell.Column - origin.Column) });
                continue;
            }

            var line = isVertical ? cell.Column : cell.Row;
            if (!series.TryGetValue(line, out var known))
            {
                series.Add(line, known = FindSeries(line));
            }

            var at = isVertical ? cell.Row : cell.Column;
            var value = known?.Get(at < first ? -lines.CountVisible(at, first - at) : lines.CountVisible(first, at - first)) ?? content.Value;
            if (known is not null && value.Error is { } error)
            {
                return error.Reason;
            }

            edit.Set(sheet, cell, content with { Value = value });
        }

        return null;

        FillSeries? FindSeries(int line)
        {
            var cells = Enumerable.Range(first, count).Where(at => !lines.IsHidden(at)).Select(at => isVertical ? new CellPosition(at, line) : new CellPosition(line, at)).ToArray();
            if (cells.Length == 0 || cells.Any(cell => sheet.GetFormula(cell) is not null))
            {
                return null;
            }

            var isDate = cells.All(cell => sheet.GetLook(cell).Number.Kind == NumberKind.Date);
            var values = cells.Select(sheet.GetValue).ToArray();

            // The grid says with Ctrl whether numbers count on. Dates, months and days always do.
            return isDate || change.IsSeries || values[0].Kind != CellValueKind.Number ? FillSeries.Find(values, isDate, CultureInfo.CurrentCulture) : null;
        }
    }

    private static string? Move(BookEdit edit, Sheet sheet, CellChange change, Sheet from)
    {
        var moved = new List<(CellPosition Cell, CellPosition Origin, CellContent Content)>();
        foreach (var cell in change.Cells)
        {
            if (change.GetOrigin(cell) is { } origin)
            {
                moved.Add((cell, origin, from.GetContent(origin)));
            }
        }

        if (change.KeepsOrigin)
        {
            foreach (var (cell, origin, content) in moved)
            {
                edit.Set(sheet, cell, content with { Formula = content.Formula?.Shift(cell.Row - origin.Row, cell.Column - origin.Column) });
            }

            return null;
        }

        var range = change.Origin!.Value;
        var (rows, columns) = (change.Targets[0].Row - range.Row, change.Targets[0].Column - range.Column);
        var merges = new List<CellRange>();
        from.Merges.FindIn(range, merges);

        // They go along. Where the same cells are merged already, nothing is left to do, and others are in the way.
        var newMerges = new List<CellRange>();
        foreach (var merged in merges)
        {
            var wanted = new CellRange(merged.Row + rows, merged.Column + columns, merged.RowCount, merged.ColumnCount);
            var there = new List<CellRange>();
            sheet.Merges.FindIn(wanted, there);
            there.RemoveAll(other => ReferenceEquals(from, sheet) && merges.Contains(other));
            if (there.Exists(other => other != wanted))
            {
                return "Merged cells are in the way.";
            }

            if (there.Count == 0)
            {
                newMerges.Add(wanted);
            }
        }

        foreach (var merged in merges)
        {
            edit.SetMerged(from, merged, isMerged: false);
        }

        foreach (var (_, origin, _) in moved)
        {
            edit.Set(from, origin, default(CellContent));
        }

        // A formula that goes to another sheet still reads the cells that it has read.
        foreach (var (cell, _, content) in moved)
        {
            edit.Set(sheet, cell, content with { Formula = content.Formula?.Rewrite(reference => Follow(reference, from, sheet)) });
        }

        foreach (var merged in newMerges)
        {
            edit.SetMerged(sheet, merged, isMerged: true);
        }

        var targets = moved.Select(static one => one.Cell).ToHashSet();
        foreach (var other in sheet.Book.Sheets)
        {
            foreach (var (cell, content) in other.Cells.GetCells(CellRange.All).ToArray())
            {
                if (content.Formula is { } formula && !(ReferenceEquals(other, sheet) && targets.Contains(cell)))
                {
                    var followed = formula.Rewrite(reference => Follow(reference, other, other));
                    if (!ReferenceEquals(followed, formula))
                    {
                        edit.Set(other, cell, default, followed);
                    }
                }
            }
        }

        return null;

        // A reference in a formula that was in one sheet, and is in another one now.
        string Follow(FormulaReference reference, Sheet before, Sheet after)
        {
            var target = sheet.Book.FindSheet(reference.Sheet, before);
            if (target is null)
            {
                return reference.ToString();
            }

            if (ReferenceEquals(target, from) && range.Contains(reference.Range))
            {
                reference = reference.WithRange(new CellRange(reference.Range.Row + rows, reference.Range.Column + columns, reference.Range.RowCount, reference.Range.ColumnCount));
                target = sheet;
            }

            var needsName = reference.Sheet is not null && ReferenceEquals(target, sheet.Book.FindSheet(reference.Sheet, before));
            return (reference with { Sheet = needsName || !ReferenceEquals(target, after) ? target.Name : null }).ToString();
        }
    }

    /// <summary>Reads what somebody has written: a formula, a number, a date or a text.</summary>
    private static (CellContent Content, NumberLook? Number, string? Error) ReadInput(string text)
    {
        if (text.Length > 1 && text[0] == '=')
        {
            return Formula.TryParse(Close(text[1..]), out var formula, out var error) ? (new CellContent(default, formula, null), null, null) : (default, null, error);
        }

        var (value, number) = InputReader.Read(text, CultureInfo.CurrentCulture);
        return (new CellContent(value, null, null), number, null);
    }

    /// <summary>Writes the brackets that somebody has left out at the end.</summary>
    private static string Close(string formula)
    {
        var open = 0;
        foreach (var token in FormulaToken.Read(formula))
        {
            open += token.Kind switch { FormulaTokenKind.Open => 1, FormulaTokenKind.Close => -1, _ => 0 };
        }

        return open > 0 ? formula + new string(')', open) : formula;
    }

    /// <summary>Writes a value. A cell of which nobody has said how its number looks gets the look that fits: the one that was typed, or the one of the cells that the formula reads.</summary>
    private static void SetTyped(BookEdit edit, Sheet sheet, CellPosition cell, CellValue value, Formula? formula, NumberLook? typed)
    {
        edit.Set(sheet, cell, value, formula);
        var look = sheet.GetLook(cell);
        if (look.Number.Kind != NumberKind.General)
        {
            return;
        }

        if (typed is null && formula is { References: [var first, ..] } && !formula.Text.StartsWith("COUNT", StringComparison.Ordinal) && sheet.Book.FindSheet(first.Sheet, sheet) is { } read)
        {
            typed = read.GetLook(first.Range.Start).Number is { Kind: not (NumberKind.General or NumberKind.Date) } number ? number : null;
        }

        if (typed is { } wanted)
        {
            edit.SetLook(sheet, cell, look with { Number = wanted });
        }
    }
}
