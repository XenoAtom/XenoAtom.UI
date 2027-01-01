// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>A part of a formula that has a value.</summary>
internal abstract class FormulaNode
{
    /// <summary>Gets its value.</summary>
    public abstract CellValue Evaluate(IFormulaCells cells);

    /// <summary>Gets its number. What is empty is 0, and a text that looks like a number is one.</summary>
    public bool TryGetNumber(IFormulaCells cells, out double number, out CellValue error) => TryGetNumber(Evaluate(cells), out number, out error);

    /// <summary>Gets the number of a value.</summary>
    public static bool TryGetNumber(CellValue value, out double number, out CellValue error)
    {
        (number, error) = (value.Number, value);
        if (value.Kind == CellValueKind.Text)
        {
            var read = InputReader.Read(value.Text!, CultureInfo.CurrentCulture).Value;
            (number, error) = (read.Number, read.Kind == CellValueKind.Number ? default(CellValue) : CellError.NoNumber(value.Text!));
            return read.Kind == CellValueKind.Number;
        }

        return value.Kind != CellValueKind.Error;
    }
}

internal sealed class ConstantNode(CellValue value) : FormulaNode
{
    public override CellValue Evaluate(IFormulaCells cells) => value;
}

/// <summary>A reference to cells that do not exist any more.</summary>
internal sealed class LostNode : FormulaNode
{
    public override CellValue Evaluate(IFormulaCells cells) => CellError.Reference;
}

internal sealed class ReferenceNode(FormulaReference reference) : FormulaNode
{
    public FormulaReference Reference => reference;

    public override CellValue Evaluate(IFormulaCells cells) => reference.Range.IsOneCell ? cells.GetValue(reference.Sheet, reference.Range.Start) : CellError.NoRange;

    public IEnumerable<(CellPosition Cell, CellValue Value)> GetValues(IFormulaCells cells) => cells.GetValues(reference.Sheet, reference.Range);
}

internal sealed class BinaryNode(string name, FormulaNode left, FormulaNode right) : FormulaNode
{
    public override CellValue Evaluate(IFormulaCells cells)
    {
        var (a, b) = (left.Evaluate(cells), right.Evaluate(cells));
        if (a.Error is { } first)
        {
            return first;
        }

        if (b.Error is { } second)
        {
            return second;
        }

        switch (name)
        {
            case "&":
                return a.ToString() + b.ToString();
            case "=":
                return Compare(a, b) == 0;
            case "<>":
                return Compare(a, b) != 0;
            case "<":
                return Compare(a, b) < 0;
            case ">":
                return Compare(a, b) > 0;
            case "<=":
                return Compare(a, b) <= 0;
            case ">=":
                return Compare(a, b) >= 0;
        }

        if (!TryGetNumber(a, out var x, out var error) || !TryGetNumber(b, out var y, out error))
        {
            return error;
        }

        return name switch
        {
            "+" => x + y,
            "-" => x - y,
            "*" => x * y,
            "/" => y == 0 ? CellError.Division : x / y,
            _ => Math.Pow(x, y),
        };
    }

    /// <summary>Compares two values. Numbers come before texts, and texts before TRUE and FALSE. Nothing is as much as 0 or an empty text.</summary>
    public static int Compare(CellValue a, CellValue b)
    {
        (a, b) = (Fill(a, b), Fill(b, a));
        return a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind)
            : a.Kind == CellValueKind.Text ? string.Compare(a.Text, b.Text, StringComparison.CurrentCultureIgnoreCase)
            : a.Number.CompareTo(b.Number);

        static CellValue Fill(CellValue value, CellValue other) => !value.IsEmpty ? value : other.Kind switch { CellValueKind.Text => "", CellValueKind.Truth => false, _ => 0 };
    }
}

internal sealed class CallNode(FormulaFunction function, FormulaNode[] arguments) : FormulaNode
{
    public override CellValue Evaluate(IFormulaCells cells) => function.Run(cells, arguments);
}
