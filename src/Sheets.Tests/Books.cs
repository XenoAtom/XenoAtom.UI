// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using Sheets.Model;
using XenoAtom.UI.Controls;

namespace Sheets.Tests;

/// <summary>Short ways to write into a document and to read it.</summary>
internal static class Books
{
    /// <summary>Makes a document with one sheet named Main. Each line is a row, and two spaces or more stand between its cells.</summary>
    public static (Workbook Book, Sheet Sheet) Create(string block = "")
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var book = new Workbook(TimeProvider.System);
        var edit = book.Edit("Start");
        var sheet = edit.AddSheet("Main", SheetColor.Blue, 0);
        edit.Commit();
        Write(sheet, "A1", block);
        book.History.Clear();
        return (book, sheet);
    }

    public static CellPosition At(string name)
    {
        Assert.IsTrue(FormulaReference.TryRead(name, 0, out var reference), name);
        return reference!.Range.Start;
    }

    public static CellRange Range(string name)
    {
        Assert.IsTrue(FormulaReference.TryRead(name, 0, out var reference), name);
        return reference!.Range;
    }

    public static void Write(this Sheet sheet, string start, string block)
    {
        using var edit = sheet.Book.Edit("Write");
        var (row, column) = At(start);
        foreach (var (line, at) in block.Split('\n').Select(static (line, at) => (line, at)))
        {
            foreach (var (text, other) in line.Split("  ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(static (text, other) => (text, other)))
            {
                var cell = new CellPosition(row + at, column + other);
                if (text == ".")
                {
                    continue;
                }

                if (text[0] == '=')
                {
                    Assert.IsTrue(Formula.TryParse(text[1..], out var formula, out var error), $"{text}: {error}");
                    edit.Set(sheet, cell, default, formula);
                }
                else
                {
                    edit.Set(sheet, cell, InputReader.Read(text == "-" ? "" : text, CultureInfo.InvariantCulture).Value);
                }
            }
        }

        edit.Commit();
    }

    public static string Read(this Sheet sheet, string name) => sheet.GetValue(At(name)).ToString();

    /// <summary>Calculates a formula in the cell Z99.</summary>
    public static string Calculate(this Sheet sheet, string formula)
    {
        sheet.Write("Z99", "=" + formula);
        return sheet.Read("Z99");
    }
}
