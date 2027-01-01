// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using XenoAtom.UI.Controls;

namespace Sheets.Model;

/// <summary>A formula. It never changes: one with other references is another formula.</summary>
public sealed class Formula
{
    private readonly FormulaNode _root;

    private Formula(string text, FormulaNode root, FormulaParser parser)
        => (Text, _root, References, Reads, IsVolatile) = (text, root, [.. parser.References], [.. parser.References.Except(parser.NotRead), .. parser.OtherReads], parser.IsVolatile);

    /// <summary>Gets the text, without the equals sign.</summary>
    public string Text { get; }

    /// <summary>Gets the cells that are written in it, from left to right.</summary>
    public IReadOnlyList<FormulaReference> References { get; }

    /// <summary>Gets all cells on which its result depends. These can be others than those that are written in it.</summary>
    internal IReadOnlyList<FormulaReference> Reads { get; }

    /// <summary>Gets whether it has another result tomorrow, such as one with TODAY.</summary>
    public bool IsVolatile { get; }

    /// <summary>Calculates it.</summary>
    /// <param name="cells">The cells.</param>
    /// <returns>The result. An empty cell alone gives 0, as everywhere.</returns>
    public CellValue Evaluate(IFormulaCells cells) => _root.Evaluate(cells) is { IsEmpty: false } value ? value : 0;

    /// <summary>Gets the same formula for another cell: its references go as far as it does, and those with a $ stay.</summary>
    /// <param name="rows">How many rows it goes down.</param>
    /// <param name="columns">How many columns it goes to the end.</param>
    public Formula Shift(int rows, int columns)
        => (rows, columns) == (0, 0) || References.Count == 0 ? this : Rewrite(reference => reference.Shift(rows, columns)?.ToString());

    /// <summary>Gets the same formula with other references.</summary>
    /// <param name="rewrite">Gets the new text of a reference, or <see langword="null"/> when its cells do not exist any more.</param>
    public Formula Rewrite(Func<FormulaReference, string?> rewrite)
    {
        StringBuilder? text = null;
        var at = 0;
        foreach (var reference in References)
        {
            var replaced = rewrite(reference) ?? FormulaToken.LostText;
            if (text is null && Text.AsSpan(reference.Start, reference.Length).SequenceEqual(replaced))
            {
                continue;
            }

            text ??= new StringBuilder(Text, 0, 0, Text.Length + 8);
            text.Append(Text, at, reference.Start - at).Append(replaced);
            at = reference.Start + reference.Length;
        }

        return text is null ? this : TryParse(text.Append(Text, at, Text.Length - at).ToString(), out var formula, out var error) ? formula : throw new InvalidOperationException(error);
    }

    /// <summary>Reads a formula.</summary>
    /// <param name="text">The text, without the equals sign.</param>
    /// <param name="formula">Gets the formula. The names in it are written as they should be: sum(a1) is SUM(A1).</param>
    /// <param name="error">Gets what is wrong, for the user.</param>
    public static bool TryParse(string text, [NotNullWhen(true)] out Formula? formula, [NotNullWhen(false)] out string? error)
    {
        formula = null;
        text = Normalize(text);
        var parser = new FormulaParser(text);
        var root = parser.Parse();
        error = parser.Error;
        if (root is null || error is not null)
        {
            error ??= "This is no formula.";
            return false;
        }

        formula = new Formula(text, root, parser);
        return true;
    }

    private static string Normalize(string text)
    {
        StringBuilder? result = null;
        foreach (var token in FormulaToken.Read(text))
        {
            var part = text.AsSpan(token.Start, token.Length);
            string? replaced = token.Kind switch
            {
                FormulaTokenKind.Name or FormulaTokenKind.Lost => part.ToString().ToUpperInvariant(),
                FormulaTokenKind.Reference => token.Reference!.ToString(),
                FormulaTokenKind.Separator => ",",
                _ => null,
            };
            if (replaced is not null && !part.SequenceEqual(replaced))
            {
                // Each of them is as long as before: only letters become large.
                result ??= new StringBuilder(text);
                if (replaced.Length == token.Length)
                {
                    result.Remove(token.Start, token.Length).Insert(token.Start, replaced);
                }
            }
        }

        return result?.ToString() ?? text;
    }

    /// <inheritdoc/>
    public override string ToString() => "=" + Text;
}

/// <summary>What a formula reads.</summary>
public interface IFormulaCells
{
    /// <summary>Gets the day of today.</summary>
    DateOnly Today { get; }

    /// <summary>Gets the value of a cell.</summary>
    /// <param name="sheet">The name of the sheet, or <see langword="null"/> for the one of the formula.</param>
    /// <param name="cell">The cell.</param>
    CellValue GetValue(string? sheet, CellPosition cell);

    /// <summary>Gets the cells of a range that are not empty, in any order.</summary>
    /// <param name="sheet">The name of the sheet, or <see langword="null"/> for the one of the formula.</param>
    /// <param name="range">The range.</param>
    IEnumerable<(CellPosition Cell, CellValue Value)> GetValues(string? sheet, CellRange range);

    /// <summary>Gets why a range cannot be read, or <see langword="null"/> when it can.</summary>
    /// <param name="sheet">The name of the sheet, or <see langword="null"/> for the one of the formula.</param>
    /// <param name="range">The range.</param>
    CellError? FindError(string? sheet, CellRange range);
}

/// <summary>Makes the tree of a formula.</summary>
internal sealed class FormulaParser(string text)
{
    // Enough for everybody who writes by hand, and far from the end of the stack.
    private const int MostDepth = 100;

    private readonly List<FormulaToken> _tokens = FormulaToken.Read(text);
    private int _at;
    private int _depth;

    public List<FormulaReference> References { get; } = [];

    /// <summary>Gets what functions read in the place of <see cref="NotRead"/>.</summary>
    public List<FormulaReference> OtherReads { get; } = [];

    /// <summary>Gets the references that only say where the cells begin that a function reads.</summary>
    public List<FormulaReference> NotRead { get; } = [];

    public string? Error { get; private set; }

    public bool IsVolatile { get; private set; }

    private FormulaToken? Current => _at < _tokens.Count ? _tokens[_at] : null;

    public FormulaNode? Parse()
    {
        var node = ParseComparison();
        if (Error is null && Current is { } rest)
        {
            return rest.Kind == FormulaTokenKind.Close ? Fail("There is a closing bracket too many.") : Fail($"Something is missing before \u201c{GetText(rest)}\u201d.");
        }

        return node;
    }

    private FormulaNode? ParseComparison() => ParseLeft(ParseJoin, "=", "<>", "<", ">", "<=", ">=");

    private FormulaNode? ParseJoin() => ParseLeft(ParseSum, "&");

    private FormulaNode? ParseSum() => ParseLeft(ParseProduct, "+", "-");

    private FormulaNode? ParseProduct() => ParseLeft(ParsePower, "*", "/");

    private FormulaNode? ParsePower() => ParseLeft(ParseSigned, "^");

    private FormulaNode? ParseLeft(Func<FormulaNode?> next, params ReadOnlySpan<string> operators)
    {
        var left = next();
        while (left is not null && Current is { Kind: FormulaTokenKind.Operator } token && Contains(operators, GetText(token)))
        {
            _at++;
            left = next() is { } right ? new BinaryNode(GetText(token), left, right) : null;
        }

        return left;

        static bool Contains(ReadOnlySpan<string> names, string name) => names.Contains(name);
    }

    private FormulaNode? ParseSigned()
    {
        if (Current is { Kind: FormulaTokenKind.Operator } token && GetText(token) is "-" or "+")
        {
            if (++_depth > MostDepth)
            {
                return Fail("This formula is too deep.");
            }

            _at++;
            var node = ParseSigned();
            _depth--;
            return node is null ? null : GetText(token) == "-" ? new BinaryNode("-", new ConstantNode(0), node) : node;
        }

        var value = ParseValue();
        while (value is not null && Current is { Kind: FormulaTokenKind.Operator } percent && GetText(percent) == "%")
        {
            _at++;
            value = new BinaryNode("/", value, new ConstantNode(100));
        }

        return value;
    }

    private FormulaNode? ParseValue()
    {
        if (Current is not { } token)
        {
            return Fail(_tokens.Count == 0 ? "Write something after the equals sign." : "The end of the formula is missing.");
        }

        _at++;
        switch (token.Kind)
        {
            case FormulaTokenKind.Number:
                return double.TryParse(GetText(token), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? new ConstantNode(number) : Fail($"\u201c{GetText(token)}\u201d is no number.");
            case FormulaTokenKind.Text:
                return new ConstantNode(GetText(token)[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal));
            case FormulaTokenKind.Reference:
                References.Add(token.Reference!);
                return new ReferenceNode(token.Reference!);
            case FormulaTokenKind.Lost:
                return new LostNode();
            case FormulaTokenKind.Name:
                return ParseName(token);
            case FormulaTokenKind.Open:
                if (++_depth > MostDepth)
                {
                    return Fail("This formula is too deep.");
                }

                var inner = ParseComparison();
                _depth--;
                return inner is not null && Close() ? inner : null;
            case FormulaTokenKind.Unknown when GetText(token)[0] == '"':
                return Fail("The closing quote of a text is missing.");
            case FormulaTokenKind.Unknown:
                return Fail($"\u201c{GetText(token)}\u201d has no meaning here.");
            default:
                return Fail($"A value is missing before \u201c{GetText(token)}\u201d.");
        }
    }

    private FormulaNode? ParseName(FormulaToken token)
    {
        var name = GetText(token);
        if (Current is not { Kind: FormulaTokenKind.Open })
        {
            return name switch
            {
                "TRUE" => new ConstantNode(true),
                "FALSE" => new ConstantNode(false),
                _ when FormulaFunction.Find(name) is not null => Fail($"{name} needs brackets, such as {name}()."),
                _ => Fail($"\u201c{name}\u201d is no cell and no function. A text stands between quotes."),
            };
        }

        if (FormulaFunction.Find(name) is not { } function)
        {
            return Fail($"There is no function {name}.");
        }

        _at++;
        if (++_depth > MostDepth)
        {
            return Fail("This formula is too deep.");
        }

        var arguments = new List<FormulaNode>();
        if (Current is not { Kind: FormulaTokenKind.Close })
        {
            while (true)
            {
                if (ParseComparison() is not { } argument)
                {
                    return null;
                }

                arguments.Add(argument);
                if (Current is not { Kind: FormulaTokenKind.Separator })
                {
                    break;
                }

                _at++;
            }
        }

        _depth--;
        if (!Close())
        {
            return null;
        }

        IsVolatile |= function.IsVolatile;
        if (function.FindRead(arguments) is var (written, read))
        {
            NotRead.Add(written);
            OtherReads.Add(read);
        }

        return arguments.Count < function.Least || arguments.Count > function.Most ? Fail($"{name} is written as {function.Signature}.") : new CallNode(function, [.. arguments]);
    }

    private bool Close()
    {
        if (Current is { Kind: FormulaTokenKind.Close })
        {
            _at++;
            return true;
        }

        _ = Current is { } token ? Fail($"Something is wrong before \u201c{GetText(token)}\u201d.") : Fail("A closing bracket is missing.");
        return false;
    }

    private string GetText(FormulaToken token) => text.Substring(token.Start, token.Length);

    private FormulaNode? Fail(string error)
    {
        Error ??= error;
        return null;
    }
}
