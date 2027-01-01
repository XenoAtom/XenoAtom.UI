// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;

namespace Sheets.Views;

/// <summary>What somebody does to whole lines and sheets, and with files.</summary>
internal sealed partial class BookView
{
    private static readonly FileDialogFilter s_csv = new("Cells as text", ["csv", "tsv", "txt"]);

    /// <summary>Gets whether whole rows or columns can come and go where the selection is.</summary>
    public bool CanChangeLines(bool isRow) => !Grid.IsEditing && Facts.Ranges is [var range] && !(isRow ? range.IsWholeColumns : range.IsWholeRows);

    /// <summary>Inserts as many rows or columns as are selected, before them.</summary>
    public void InsertLines(bool isRow)
    {
        if (!CanChangeLines(isRow))
        {
            return;
        }

        var (first, count) = GetLines(isRow);
        using var edit = Book.Edit((isRow, count) switch { (true, 1) => "Insert a row", (true, _) => "Insert rows", (_, 1) => "Insert a column", _ => "Insert columns" });
        var lines = isRow ? CellRange.Rows(first, count) : CellRange.Columns(first, count);
        edit.Place = (Sheet, lines);
        if (edit.InsertLines(Sheet, isRow, first, count) is { } error)
        {
            Say(error);
            return;
        }

        edit.Commit();
        Grid.Selection.Set(lines);
    }

    /// <summary>Deletes the selected rows or columns.</summary>
    public void RemoveLines(bool isRow)
    {
        if (!CanChangeLines(isRow))
        {
            return;
        }

        var (first, count) = GetLines(isRow);
        using var edit = Book.Edit((isRow, count) switch { (true, 1) => "Delete a row", (true, _) => "Delete rows", (_, 1) => "Delete a column", _ => "Delete columns" });
        edit.Place = (Sheet, isRow ? CellRange.Rows(first, count) : CellRange.Columns(first, count));
        edit.RemoveLines(Sheet, isRow, first, count);
        edit.Commit();
        Grid.Selection.Set(new CellRange(isRow ? new CellPosition(first, 0) : new CellPosition(0, first)));
    }

    /// <summary>Sorts the selected rows by the column of the active cell. With one cell, all that belongs together around it.</summary>
    public void Sort(bool isDescending)
    {
        if (Grid.Selection.Ranges is not [var range] || Grid.Selection.Active is not { } active)
        {
            return;
        }

        range = range.IsOneCell ? SheetSort.FindRegion(Sheet, active) : range.Intersect(Sheet.UsedRange ?? default) ?? default;
        range = SheetSort.WithoutTitles(Sheet, range);
        if (range.RowCount < 2)
        {
            Say("There is nothing to sort. Go to a cell of a list, or select its rows.");
        }
        else if (SheetSort.Sort(Sheet, range, Math.Clamp(active.Column, range.Column, range.ColumnEnd - 1), isDescending) is { } error)
        {
            Say(error);
        }
    }

    /// <summary>Asks for another name of a sheet.</summary>
    public async Task RenameAsync(Sheet sheet)
    {
        if (await SheetDialogs.AskNameAsync(Grid, sheet) is not { } name || name == sheet.Name)
        {
            return;
        }

        using var edit = Book.Edit("Rename the sheet");
        edit.Rename(sheet, name);
        edit.Commit();
    }

    /// <summary>Gives the tab of a sheet another color.</summary>
    public void SetColor(Sheet sheet, SheetColor color)
    {
        using var edit = Book.Edit("Color of the sheet");
        edit.SetColor(sheet, color);
        edit.Commit();
    }

    /// <summary>Deletes a sheet, when it is not the only one.</summary>
    public void RemoveSheet(Sheet sheet)
    {
        if (Book.Sheets.Count < 2)
        {
            return;
        }

        var (isShown, index, name) = (ReferenceEquals(sheet, Sheet), Book.Sheets.ToList().IndexOf(sheet), sheet.Name);
        using var edit = Book.Edit("Delete the sheet");
        edit.Place = (sheet, new CellRange(0, 0, 1, 1));
        edit.RemoveSheet(sheet);
        edit.Commit();
        if (isShown)
        {
            Show(Book.Sheets[Math.Min(index, Book.Sheets.Count - 1)]);
        }

        Say($"{name} is deleted. Undo brings it back.");
    }

    /// <summary>Asks for a CSV file, and shows it as a new sheet.</summary>
    public async Task OpenAsync()
    {
        if (await FileDialog.OpenAsync(Grid, s_csv) is not { } file)
        {
            return;
        }

        Sheet sheet;
        try
        {
            using var data = new MemoryStream();
            await using (var stream = await file.OpenReadAsync())
            {
                await stream.CopyToAsync(data);
            }

            // A large file takes a while, and the window goes on.
            var name = Book.GetFreeName(GetName(file));
            sheet = await Task.Run(() =>
            {
                var rows = CsvFile.Read(data.ToArray(), out var separator);
                return CsvFile.Create(Book, name, rows, CsvFile.GuessCulture(rows, separator));
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say($"{file.Name} cannot be opened. {exception.Message}");
            return;
        }

        using var edit = Book.Edit("Open a file");
        edit.Place = (sheet, new CellRange(0, 0, 1, 1));
        edit.AddSheet(sheet, Book.Sheets.Count);
        edit.Commit();
        Show(sheet);
    }

    /// <summary>Asks how and where to write the sheet that is shown, and writes it.</summary>
    public async Task SaveAsync()
    {
        var sheet = Sheet;
        if (await SheetDialogs.AskCsvAsync(Grid) is not { } look || await FileDialog.SaveAsync(Grid, $"{sheet.Name}.{(look.Separator == '\t' ? "tsv" : "csv")}", s_csv) is not { } file)
        {
            return;
        }

        try
        {
            var data = CsvFile.Write(sheet, look, CultureInfo.CurrentCulture);
            await file.ReplaceAsync(async (stream, cancellationToken) => await stream.WriteAsync(data, cancellationToken));
            Say($"{sheet.Name} is saved as {file.Name}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Say($"{file.Name} cannot be written. {exception.Message}");
        }
    }

    private static string GetName(FileGrant file)
    {
        var name = string.Concat(Path.GetFileNameWithoutExtension(file.Name).Where(static letter => !char.IsControl(letter))).Trim();
        return name.Length == 0 ? "Sheet" : name.Length > 40 ? name[..40].TrimEnd() : name;
    }

    private (int First, int Count) GetLines(bool isRow) => Grid.Selection.Ranges[0] is var range && isRow ? (range.Row, range.RowCount) : (range.Column, range.ColumnCount);
}
