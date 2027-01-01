// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>A function of the formulas.</summary>
public sealed class FormulaFunction
{
    private static readonly FormulaFunction[] s_all =
    [
        new("SUM", "numbers\u2026", "Adds numbers", 1, Many, static (cells, all) => Aggregate(cells, all, static (sum, _, _, _) => sum)),
        new("AVERAGE", "numbers\u2026", "The mean of numbers", 1, Many, static (cells, all) => Aggregate(cells, all, static (sum, _, _, count) => count == 0 ? CellError.Division : sum / count)),
        new("MIN", "numbers\u2026", "The smallest number", 1, Many, static (cells, all) => Aggregate(cells, all, static (_, least, _, count) => count == 0 ? 0 : least)),
        new("MAX", "numbers\u2026", "The largest number", 1, Many, static (cells, all) => Aggregate(cells, all, static (_, _, most, count) => count == 0 ? 0 : most)),
        new("COUNT", "values\u2026", "How many are numbers", 1, Many, static (cells, all) => Count(cells, all, static value => value.Kind == CellValueKind.Number)),
        new("COUNTA", "values\u2026", "How many are not empty", 1, Many, static (cells, all) => Count(cells, all, static value => !value.IsEmpty)),
        new("COUNTIF", "cells, condition", "How many fit, such as \">25\"", 2, 2, CountIf),
        new("SUMIF", "cells, condition, [sum]", "Adds those that fit", 2, 3, SumIf),
        new("IF", "condition, then, [otherwise]", "One of two values", 2, 3, static (cells, all) => TryGetTruth(all[0].Evaluate(cells), out var truth, out var error) ? truth ? all[1].Evaluate(cells) : all.Length > 2 ? all[2].Evaluate(cells) : false : error) { IsChoice = true },
        new("IFERROR", "value, otherwise", "Another value for an error", 2, 2, static (cells, all) => all[0].Evaluate(cells) is { Error: null } value ? value : all[1].Evaluate(cells)) { IsChoice = true },
        new("AND", "conditions\u2026", "Whether all are true", 1, Many, static (cells, all) => Join(cells, all, isAnd: true)),
        new("OR", "conditions\u2026", "Whether one is true", 1, Many, static (cells, all) => Join(cells, all, isAnd: false)),
        new("NOT", "condition", "The opposite", 1, 1, static (cells, all) => TryGetTruth(all[0].Evaluate(cells), out var truth, out var error) ? !truth : error),
        new("ROUND", "number, [decimals]", "Rounds a number", 1, 2, Round),
        new("ABS", "number", "A number without its sign", 1, 1, static (cells, all) => all[0].TryGetNumber(cells, out var number, out var error) ? Math.Abs(number) : error),
        new("CONCAT", "values\u2026", "Writes values one after the other", 1, Many, Concat),
        new("TODAY", "", "The day of today", 0, 0, static (cells, _) => NumberLook.GetNumber(cells.Today)) { IsVolatile = true },
    ];

    private static readonly FrozenDictionary<string, FormulaFunction> s_names = s_all.ToFrozenDictionary(static function => function.Name, StringComparer.OrdinalIgnoreCase);

    private const int Many = int.MaxValue;

    private readonly string _arguments;
    private readonly Func<IFormulaCells, FormulaNode[], CellValue> _run;

    private FormulaFunction(string name, string arguments, string summary, int least, int most, Func<IFormulaCells, FormulaNode[], CellValue> run)
        => (Name, _arguments, Summary, Least, Most, _run) = (name, arguments, summary, least, most, run);

    /// <summary>Gets all functions.</summary>
    public static IReadOnlyList<FormulaFunction> All => s_all;

    /// <summary>Gets the name.</summary>
    public string Name { get; }

    /// <summary>Gets what it does.</summary>
    public string Summary { get; }

    /// <summary>Gets how it is written, such as ROUND(number, [decimals]).</summary>
    public string Signature => $"{Name}({_arguments})";

    /// <summary>Gets how many arguments it needs.</summary>
    public int Least { get; }

    /// <summary>Gets how many it can have.</summary>
    public int Most { get; }

    /// <summary>Gets whether it has another result without a change of a cell.</summary>
    public bool IsVolatile { get; private init; }

    /// <summary>Gets whether it may not need all its arguments, so that an error in one of them is not always its own.</summary>
    private bool IsChoice { get; init; }

    /// <summary>Finds a function.</summary>
    public static FormulaFunction? Find(string name) => s_names.GetValueOrDefault(name);

    internal CellValue Run(IFormulaCells cells, FormulaNode[] arguments)
    {
        foreach (var argument in arguments)
        {
            // Cells that were deleted are an error everywhere, also where a function only counts.
            if (!IsChoice && (argument is LostNode ? CellError.Reference : argument is ReferenceNode { Reference: var reference } ? cells.FindError(reference.Sheet, reference.Range) : null) is { } error)
            {
                return error;
            }
        }

        return _run(cells, arguments);
    }

    /// <summary>Gets a reference in the text whose cells are not those that the function reads, and what it reads there, or <see langword="null"/>. SUMIF(A1:A9, 1, B1) adds the cells of B1:B9.</summary>
    internal (FormulaReference Written, FormulaReference Read)? FindRead(IReadOnlyList<FormulaNode> arguments)
        => Name == "SUMIF" && arguments is [ReferenceNode { Reference: var tested }, _, ReferenceNode { Reference: var added }] && GetAdded(tested, added) is var range && range != added.Range ? (added, FormulaReference.Of(added.Sheet, range)) : null;

    /// <summary>Gets the cells that SUMIF adds: as many as it tests, from the first one on that is written.</summary>
    private static CellRange GetAdded(FormulaReference tested, FormulaReference added)
    {
        var (start, size) = (added.Range.Start, tested.Range);
        return new CellRange(start.Row, start.Column, GetCount(size.RowCount, Sheet.RowCount - start.Row), GetCount(size.ColumnCount, Sheet.ColumnCount - start.Column));

        static int GetCount(int count, int room) => Math.Max(1, Math.Min(count, room));
    }

    /// <summary>Gets the values of an argument: all filled cells of a range, or its one value.</summary>
    private static IEnumerable<CellValue> GetValues(IFormulaCells cells, FormulaNode node)
        => node is ReferenceNode reference ? reference.GetValues(cells).Select(static pair => pair.Value) : [node.Evaluate(cells)];

    private static CellValue Aggregate(IFormulaCells cells, FormulaNode[] arguments, Func<double, double, double, int, CellValue> finish)
    {
        var (sum, least, most, count) = (0d, double.PositiveInfinity, double.NegativeInfinity, 0);
        foreach (var argument in arguments)
        {
            foreach (var value in GetValues(cells, argument))
            {
                var number = value.Number;
                if (value.Error is { } error)
                {
                    return error;
                }

                // A text in a cell is a title, and one in the formula is a mistake.
                if (value.Kind != CellValueKind.Number && (argument is ReferenceNode || !FormulaNode.TryGetNumber(value, out number, out var wrong)))
                {
                    if (argument is ReferenceNode)
                    {
                        continue;
                    }

                    return CellError.NoNumber(value.ToString());
                }

                (sum, least, most, count) = (sum + number, Math.Min(least, number), Math.Max(most, number), count + 1);
            }
        }

        return finish(sum, least, most, count);
    }

    private static CellValue Count(IFormulaCells cells, FormulaNode[] arguments, Func<CellValue, bool> fits)
    {
        var count = 0;
        foreach (var argument in arguments)
        {
            count += GetValues(cells, argument).Count(fits);
        }

        return count;
    }

    private static CellValue CountIf(IFormulaCells cells, FormulaNode[] arguments)
    {
        if (arguments[0] is not ReferenceNode range)
        {
            return CellError.NoRange with { Reason = "The first argument has to be cells." };
        }

        var condition = arguments[1].Evaluate(cells);
        if (condition.Error is { } error)
        {
            return error;
        }

        var fits = CreateCondition(condition);
        var (filled, count) = (0L, 0L);
        foreach (var (_, value) in range.GetValues(cells))
        {
            filled++;
            count += fits(value) ? 1 : 0;
        }

        // Empty cells fit too, for example to "" and to "<>Food".
        var size = range.Reference.Range;
        return count + (fits(default) ? ((long)Math.Min(size.RowCount, Sheet.RowCount) * Math.Min(size.ColumnCount, Sheet.ColumnCount)) - filled : 0);
    }

    private static CellValue SumIf(IFormulaCells cells, FormulaNode[] arguments)
    {
        if (arguments[0] is not ReferenceNode range || (arguments.Length > 2 && arguments[2] is not ReferenceNode))
        {
            return CellError.NoRange with { Reason = "The first and the last argument have to be cells." };
        }

        var condition = arguments[1].Evaluate(cells);
        if (condition.Error is { } error)
        {
            return error;
        }

        // It goes through the cells that it adds: the others can be empty and fit all the same.
        var (fits, sum, tested) = (CreateCondition(condition), 0d, range.Reference);
        var added = arguments.Length > 2 ? ((ReferenceNode)arguments[2]).Reference : tested;
        var (from, to) = (added.Range.Start, tested.Range.Start);
        foreach (var (cell, value) in cells.GetValues(added.Sheet, GetAdded(tested, added)))
        {
            if (!fits(cells.GetValue(tested.Sheet, new CellPosition(to.Row + cell.Row - from.Row, to.Column + cell.Column - from.Column))))
            {
                continue;
            }

            if (value.Error is { } wrong)
            {
                return wrong;
            }

            sum += value.Kind == CellValueKind.Number ? value.Number : 0;
        }

        return sum;
    }

    /// <summary>Reads a condition such as "Food", 12 or "&gt;=25".</summary>
    private static Func<CellValue, bool> CreateCondition(CellValue condition)
    {
        // An empty cell as the condition means 0, as everywhere in a formula.
        var (name, wanted) = ("=", condition.IsEmpty ? 0 : condition);
        if (condition.Text is { } text)
        {
            name = text.StartsWith("<>", StringComparison.Ordinal) ? "<>" : text.StartsWith("<=", StringComparison.Ordinal) ? "<=" : text.StartsWith(">=", StringComparison.Ordinal) ? ">=" : text is ['<' or '>' or '=', ..] ? text[..1] : "";
            wanted = InputReader.Read(text[name.Length..], CultureInfo.CurrentCulture).Value;
        }

        // "" means everything that looks empty.
        return value => name.Length == 0 && wanted.IsEmpty ? value.IsEmpty || value.Text is "" : value.Kind == wanted.Kind
            ? BinaryNode.Compare(value, wanted) is var order && name switch { "<" => order < 0, ">" => order > 0, "<=" => order <= 0, ">=" => order >= 0, "<>" => order != 0, _ => order == 0 }
            : name == "<>";
    }

    private static bool TryGetTruth(CellValue value, out bool truth, out CellValue error)
    {
        (truth, error) = (value.Number != 0, value);
        if (value.Kind == CellValueKind.Text)
        {
            error = new CellError("#VALUE!", $"\u201c{value.Text}\u201d is neither true nor false.");
            return false;
        }

        return value.Kind != CellValueKind.Error;
    }

    private static CellValue Join(IFormulaCells cells, FormulaNode[] arguments, bool isAnd)
    {
        var result = isAnd;
        foreach (var argument in arguments)
        {
            foreach (var value in GetValues(cells, argument))
            {
                if (value.Kind == CellValueKind.Text && argument is ReferenceNode)
                {
                    continue;
                }

                if (!TryGetTruth(value, out var truth, out var error))
                {
                    return error;
                }

                result = isAnd ? result && truth : result || truth;
            }
        }

        return result;
    }

    private static CellValue Round(IFormulaCells cells, FormulaNode[] arguments)
    {
        var decimals = 0d;
        if (!arguments[0].TryGetNumber(cells, out var number, out var error) || (arguments.Length > 1 && !arguments[1].TryGetNumber(cells, out decimals, out error)))
        {
            return error;
        }

        var scale = Math.Pow(10, Math.Clamp(Math.Truncate(decimals), -15, 15));
        var result = Math.Round(number * scale, MidpointRounding.AwayFromZero) / scale;
        return double.IsFinite(result) ? result : number;
    }

    private static CellValue Concat(IFormulaCells cells, FormulaNode[] arguments)
    {
        var text = new StringBuilder();
        foreach (var argument in arguments)
        {
            var values = argument is ReferenceNode reference ? reference.GetValues(cells).OrderBy(static pair => pair.Cell.Row).ThenBy(static pair => pair.Cell.Column).Select(static pair => pair.Value) : GetValues(cells, argument);
            foreach (var value in values)
            {
                if (value.Error is { } error)
                {
                    return error;
                }

                text.Append(value.ToString());
            }
        }

        return text.ToString();
    }
}
