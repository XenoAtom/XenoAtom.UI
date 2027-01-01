// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>Writes a document of a household: the budget of a year, the loan for the house, and what the weather station in the garden has measured.</summary>
public static class SampleBook
{
    private const int Year = 2026;

    private static readonly NumberLook s_money = new(NumberKind.Money, 0, "\u20ac");
    private static readonly NumberLook s_cents = new(NumberKind.Money, 2, "\u20ac");
    private static readonly NumberLook s_date = new(NumberKind.Date);
    private static readonly CellLook s_heading = new() { IsBold = true, Ink = SheetColor.Grey, Edges = CellEdges.Bottom, Line = CellLine.Medium };
    private static readonly CellLook s_note = new() { Ink = SheetColor.Grey };

    // What the family has paid in each month, in whole euros.
    private static readonly (string Group, (string Name, int[] Months)[] Lines)[] s_costs =
    [
        ("Home",
        [
            ("Loan", []),
            ("Electricity", [118, 112, 97, 84, 71, 66, 64, 67, 74, 89, 104, 121]),
            ("Heating", [214, 196, 158, 92, 38, 12, 12, 12, 31, 88, 149, 203]),
            ("Water and waste", [0, 0, 148, 0, 0, 152, 0, 0, 161, 0, 0, 149]),
            ("Internet and phones", [64, 64, 64, 64, 64, 64, 64, 71, 71, 71, 71, 71]),
            ("Insurance", [386, 0, 0, 0, 0, 0, 412, 0, 0, 0, 0, 0]),
            ("Repairs", [0, 45, 0, 680, 120, 0, 38, 0, 265, 0, 90, 0]),
        ]),
        ("Living",
        [
            ("Groceries", [742, 698, 731, 764, 752, 708, 655, 689, 738, 751, 742, 865]),
            ("School and care", [265, 265, 265, 265, 265, 265, 0, 0, 340, 285, 285, 285]),
            ("Clothes", [60, 35, 145, 88, 52, 76, 94, 180, 166, 70, 124, 98]),
            ("Doctor and pharmacy", [24, 61, 18, 32, 27, 15, 22, 41, 19, 38, 55, 47]),
            ("Eating out", [86, 112, 94, 131, 148, 155, 210, 196, 121, 98, 104, 176]),
        ]),
        ("On the way",
        [
            ("Train and bus", [98, 98, 98, 98, 98, 98, 49, 49, 98, 98, 98, 98]),
            ("Fuel", [84, 71, 92, 105, 88, 97, 168, 142, 86, 79, 82, 110]),
            ("Car", [0, 0, 342, 0, 0, 0, 118, 0, 0, 96, 0, 0]),
        ]),
        ("Free time",
        [
            ("Clubs and music", [124, 88, 88, 88, 88, 88, 0, 0, 132, 88, 88, 88]),
            ("Books and films", [31, 27, 42, 29, 35, 30, 48, 26, 33, 37, 41, 52]),
            ("Travel", [0, 320, 0, 180, 0, 890, 2240, 460, 0, 0, 0, 0]),
            ("Presents", [45, 30, 65, 40, 110, 25, 35, 60, 20, 75, 90, 385]),
        ]),
    ];

    /// <summary>Gets the name of the document.</summary>
    public const string Name = "Household 2026";

    /// <summary>Creates the document.</summary>
    /// <param name="time">Tells which day it is.</param>
    public static Workbook Create(TimeProvider time)
    {
        var book = new Workbook(time);
        using (var edit = book.Edit("New document"))
        {
            var budget = new Writer(edit, edit.AddSheet("Budget", SheetColor.Green, 0));
            var loan = new Writer(edit, edit.AddSheet("Loan", SheetColor.Blue, 1));
            var weather = new Writer(edit, edit.AddSheet("Weather", SheetColor.Orange, 2));
            WriteLoan(loan);
            WriteBudget(budget);
            WriteWeather(weather);
            edit.Commit();
        }

        book.History.Clear();
        return book;
    }

    private static void WriteBudget(Writer sheet)
    {
        sheet.Size(0, 1, 172).Size(1, 12, 68).Size(13, 1, 84).Size(14, 1, 78).Size(15, 1, 72);
        sheet.Write(0, 0, $"Household budget {Year}", new CellLook { IsTitle = true });
        sheet.Write(1, 0, "Two adults, two children. What is planned for December is not paid yet.", s_note);

        var heading = s_heading with { Align = XenoAtom.UI.TextAlign.End };
        sheet.Write(3, 0, "", s_heading);
        for (var month = 0; month < 12; month++)
        {
            sheet.Write(3, month + 1, CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames[month], heading);
        }

        sheet.Write(3, 13, "Year", heading).Write(3, 14, "A month", heading).Write(3, 15, "Share", heading);

        // The sums of the year stand at the top, and read what is written below.
        var (sum, line) = (new CellLook { Number = s_money, IsBold = true }, new CellLook { Number = s_money });
        int[] salary = [3180, 3180, 3180, 3265, 3265, 3265, 3265, 3265, 3265, 3265, 3265, 3265];
        int[] second = [1740, 1740, 1740, 1740, 1740, 1740, 1740, 1740, 1740, 1810, 1810, 1810];
        int[] courses = [0, 260, 260, 0, 390, 260, 0, 0, 130, 390, 260, 0];
        const int First = 9;
        var at = First;
        sheet.Write(at, 0, "Income", new CellLook { IsBold = true });
        WriteLine(at + 1, "Salary of Ines", salary);
        WriteLine(at + 2, "Salary of Jonas", second);
        WriteLine(at + 3, "Evening courses", courses);
        WriteLine(at + 4, "Child benefit", [510, 510, 510, 510, 510, 510, 510, 510, 510, 510, 510, 510]);
        var income = at + 5;
        WriteSum(income, "All income", at + 1, at + 4);

        at = income + 2;
        var groups = new List<int>();
        foreach (var (group, lines) in s_costs)
        {
            sheet.Write(at, 0, group, new CellLook { IsBold = true });
            var start = ++at;
            foreach (var (name, months) in lines)
            {
                if (months.Length == 0)
                {
                    sheet.Write(at, 0, name, CellLook.Default);
                    for (var month = 1; month <= 12; month++)
                    {
                        sheet.Formula(at, month, "Loan!$B$7", line);
                    }

                    WriteYear(at, line, hasShare: true);
                }
                else
                {
                    WriteLine(at, name, months, hasShare: true);
                }

                at++;
            }

            WriteSum(at, $"All of {char.ToLowerInvariant(group[0])}{group[1..]}", start, at - 1, hasShare: true);
            groups.Add(at);
            at += 2;
        }

        sheet.Write(4, 0, "Income", sum with { }).Write(5, 0, "Spending", sum).Write(6, 0, "Left over", sum with { Edges = CellEdges.Top }).Write(7, 0, "Saved since January", line);
        for (var column = 1; column <= 14; column++)
        {
            var name = CellName.OfColumn(column);
            sheet.Formula(4, column, $"{name}{income + 1}", sum);
            sheet.Formula(5, column, string.Join('+', groups.Select(row => $"{name}{row + 1}")), sum);
            sheet.Formula(6, column, $"{name}5-{name}6", sum with { Edges = CellEdges.Top });
            if (column <= 12)
            {
                sheet.Formula(7, column, $"SUM($B7:{name}7)", line);
            }
        }

        sheet.Edit.Freeze(sheet.Sheet, new CellPanes(Rows: 4, Columns: 1));

        void WriteLine(int row, string name, int[] months, bool hasShare = false)
        {
            sheet.Write(row, 0, name, CellLook.Default);
            for (var month = 0; month < months.Length; month++)
            {
                sheet.Write(row, month + 1, months[month], line);
            }

            WriteYear(row, line, hasShare);
        }

        void WriteSum(int row, string name, int start, int end, bool hasShare = false)
        {
            var look = sum with { Edges = CellEdges.Top };
            sheet.Write(row, 0, name, look);
            for (var month = 1; month <= 12; month++)
            {
                var column = CellName.OfColumn(month);
                sheet.Formula(row, month, $"SUM({column}{start + 1}:{column}{end + 1})", look);
            }

            WriteYear(row, look, hasShare);
        }

        void WriteYear(int row, CellLook look, bool hasShare)
        {
            sheet.Formula(row, 13, $"SUM(B{row + 1}:M{row + 1})", look);
            sheet.Formula(row, 14, $"AVERAGE(B{row + 1}:M{row + 1})", look);
            if (hasShare)
            {
                sheet.Formula(row, 15, $"N{row + 1}/N$6", look with { Number = new NumberLook(NumberKind.Percent, 1) });
            }
        }
    }

    private static void WriteLoan(Writer sheet)
    {
        sheet.Size(0, 1, 150).Size(1, 5, 104);
        sheet.Write(0, 0, "The loan for the house", new CellLook { IsTitle = true });
        sheet.Write(1, 0, "Change the amount, the interest or the years: all that depends on them follows, also in the budget.", s_note);
        sheet.Write(3, 0, "Amount", CellLook.Default).Write(3, 1, 246_000, new CellLook { Number = s_money });
        sheet.Write(4, 0, "Interest", CellLook.Default).Write(4, 1, .0315, new CellLook { Number = new NumberLook(NumberKind.Percent, 2) });
        sheet.Write(5, 0, "Years", CellLook.Default).Write(5, 1, 22, CellLook.Default);
        sheet.Write(6, 0, "Each month", new CellLook { IsBold = true, Edges = CellEdges.Top }).Formula(6, 1, "ROUND(B4*(B5/12)/(1-(1+B5/12)^(-B6*12)),2)", new CellLook { Number = s_cents, IsBold = true, Edges = CellEdges.Top });
        sheet.Write(3, 3, "All interest", CellLook.Default).Formula(3, 4, "SUM(D11:D274)", new CellLook { Number = s_money });
        sheet.Write(4, 3, "Interest in all", CellLook.Default).Formula(4, 4, "E4/B4", new CellLook { Number = new NumberLook(NumberKind.Percent, 1) });

        var heading = s_heading with { Align = XenoAtom.UI.TextAlign.End };
        string[] titles = ["Month", "Before", "Payment", "Interest", "Paid back", "Left"];
        for (var i = 0; i < titles.Length; i++)
        {
            sheet.Write(9, i, titles[i], i == 0 ? s_heading : heading);
        }

        var money = new CellLook { Number = s_cents };
        for (var month = 0; month < 22 * 12; month++)
        {
            var row = 10 + month;
            var name = row + 1;
            sheet.Write(row, 0, NumberLook.GetNumber(new DateOnly(2024, 10, 1).AddMonths(month)), new CellLook { Number = s_date, Align = XenoAtom.UI.TextAlign.Start });
            sheet.Formula(row, 1, month == 0 ? "B4" : $"F{row}", money);
            sheet.Formula(row, 2, $"MIN($B$7,B{name}+D{name})", money);
            sheet.Formula(row, 3, $"ROUND(B{name}*$B$5/12,2)", money);
            sheet.Formula(row, 4, $"C{name}-D{name}", money);
            sheet.Formula(row, 5, $"B{name}-E{name}", money);
        }

        sheet.Edit.Freeze(sheet.Sheet, new CellPanes(Rows: 10));
    }

    private static void WriteWeather(Writer sheet)
    {
        sheet.Size(0, 1, 104).Size(1, 6, 78).Size(7, 1, 28).Size(8, 1, 150).Size(9, 3, 78);
        sheet.Write(0, 0, $"Weather in the garden {Year}", new CellLook { IsTitle = true });
        sheet.Write(1, 0, "Measured at 52.1\u00b0 N, 2 m above the grass", s_note);
        string[] titles = ["Day", "Lowest", "Highest", "Mean", "Rain", "Wind", "Sun"];
        string[] units = ["", "\u00b0C", "\u00b0C", "\u00b0C", "mm", "km/h", "h"];
        var (heading, unit) = (new CellLook { IsBold = true, Ink = SheetColor.Grey, Align = XenoAtom.UI.TextAlign.End }, s_heading with { IsBold = false, Align = XenoAtom.UI.TextAlign.End });
        for (var i = 0; i < titles.Length; i++)
        {
            sheet.Write(2, i, titles[i], i == 0 ? heading with { Align = null } : heading).Write(3, i, units[i], unit);
        }

        var (one, day) = (new CellLook { Number = new NumberLook(NumberKind.Number, 1) }, new CellLook { Number = s_date, Align = XenoAtom.UI.TextAlign.Start });
        var random = new Random(1913);
        var (drift, wet) = (0d, 0d);
        for (var i = 0; i < 365; i++)
        {
            // A day is much like the one before. In the summer it is warmer and there is more sun, and rain takes some of both.
            var season = -Math.Cos(Math.Tau * (i - 20) / 365);
            drift = (drift * .78) + ((random.NextDouble() - .5) * 4.6);
            wet = (wet * .55) + random.NextDouble() - .42;
            var rain = wet > .38 ? Math.Round(Math.Pow(wet - .3, 1.6) * 46, 1) : 0;
            var light = 8 + (4.3 * season);
            var sun = Math.Round(Math.Clamp(light * (.62 - (wet * .55) + ((random.NextDouble() - .5) * .3)), 0, light * .93), 1);
            var mean = 10.2 + (8.1 * season) + drift + ((sun / light) * 1.6 * season);
            var span = 3.2 + (sun * .62) + (random.NextDouble() * 1.8);
            var row = 4 + i;
            sheet.Write(row, 0, NumberLook.GetNumber(new DateOnly(Year, 1, 1).AddDays(i)), day);
            sheet.Write(row, 1, Math.Round(mean - (span * .5), 1), one).Write(row, 2, Math.Round(mean + (span * .5), 1), one);
            sheet.Formula(row, 3, $"(B{row + 1}+C{row + 1})/2", one);
            sheet.Write(row, 4, rain, one).Write(row, 5, Math.Round(7 + (random.NextDouble() * 13) + (Math.Max(0, wet) * 14) - (season * 2), 0), CellLook.Default).Write(row, 6, sun, one);
        }

        _ = sheet.Edit.AddChart(sheet.Sheet, new CellRange(4, 1, 365, 2), new CellRange(4, 8, 12, 5));
        sheet.Write(17, 8, "The year", s_heading).Write(17, 9, "", s_heading);
        (string Name, string Formula, CellLook Look)[] facts =
        [
            ("Warmest", "MAX(C5:C369)", one), ("Coldest", "MIN(B5:B369)", one), ("Mean", "AVERAGE(D5:D369)", one),
            ("Rain in mm", "SUM(E5:E369)", one), ("Days with rain", "COUNTIF(E5:E369,\">0\")", CellLook.Default),
            ("Nights with frost", "COUNTIF(B5:B369,\"<0\")", CellLook.Default), ("Days above 25\u00b0", "COUNTIF(C5:C369,\">25\")", CellLook.Default), ("Hours of sun", "SUM(G5:G369)", one),
        ];
        for (var i = 0; i < facts.Length; i++)
        {
            sheet.Write(18 + i, 8, facts[i].Name, CellLook.Default).Formula(18 + i, 9, facts[i].Formula, facts[i].Look);
        }

        var months = CultureInfo.InvariantCulture.DateTimeFormat;
        sheet.Write(27, 8, "Month", s_heading).Write(27, 9, "Mean", unit with { IsBold = true }).Write(27, 10, "Rain", unit with { IsBold = true }).Write(27, 11, "Sun", unit with { IsBold = true });
        var start = 5;
        for (var month = 1; month <= 12; month++)
        {
            var end = start + DateTime.DaysInMonth(Year, month) - 1;
            sheet.Write(27 + month, 8, months.GetMonthName(month), CellLook.Default);
            sheet.Formula(27 + month, 9, $"AVERAGE(D{start}:D{end})", one).Formula(27 + month, 10, $"SUM(E{start}:E{end})", one).Formula(27 + month, 11, $"SUM(G{start}:G{end})", one);
            start = end + 1;
        }

        sheet.Edit.Freeze(sheet.Sheet, new CellPanes(Rows: 4, Columns: 1));
    }

    /// <summary>Writes into one sheet.</summary>
    private sealed class Writer(BookEdit edit, Sheet sheet)
    {
        private readonly Dictionary<CellLook, CellLook> _looks = [];

        public BookEdit Edit => edit;

        public Sheet Sheet => sheet;

        public Writer Size(int column, int count, double width)
        {
            edit.SetSize(sheet.Columns, column, count, width);
            return this;
        }

        public Writer Write(int row, int column, CellValue value, CellLook look) => Set(row, column, new CellContent(value.Text is "" ? default : value, null, Share(look)));

        public Writer Formula(int row, int column, string text, CellLook look)
            => Model.Formula.TryParse(text, out var formula, out var error) ? Set(row, column, new CellContent(default, formula, Share(look))) : throw new FormatException($"{text}: {error}");

        private Writer Set(int row, int column, CellContent content)
        {
            edit.Set(sheet, new CellPosition(row, column), content);
            return this;
        }

        private CellLook? Share(CellLook look)
        {
            if (look == CellLook.Default)
            {
                return null;
            }

            if (!_looks.TryGetValue(look, out var known))
            {
                _looks.Add(look, known = look);
            }

            return known;
        }
    }
}
