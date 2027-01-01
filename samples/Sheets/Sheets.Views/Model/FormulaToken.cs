// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Sheets.Model;

/// <summary>What a part of a formula is.</summary>
public enum FormulaTokenKind
{
    /// <summary>A number.</summary>
    Number,

    /// <summary>A text between quotes.</summary>
    Text,

    /// <summary>TRUE, FALSE or the name of a function.</summary>
    Name,

    /// <summary>Cells.</summary>
    Reference,

    /// <summary>An operator.</summary>
    Operator,

    /// <summary>An opening bracket.</summary>
    Open,

    /// <summary>A closing bracket.</summary>
    Close,

    /// <summary>What stands between two arguments.</summary>
    Separator,

    /// <summary>The sign of cells that do not exist any more.</summary>
    Lost,

    /// <summary>Nothing that a formula can have.</summary>
    Unknown,
}

/// <summary>A part of a formula.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Start">Where it begins.</param>
/// <param name="Length">Its length.</param>
public readonly record struct FormulaToken(FormulaTokenKind Kind, int Start, int Length)
{
    /// <summary>What a formula has in the place of cells that were removed.</summary>
    public const string LostText = "#REF!";

    /// <summary>Gets the cells, for a <see cref="FormulaTokenKind.Reference"/>.</summary>
    public FormulaReference? Reference { get; init; }

    /// <summary>Gets where it ends.</summary>
    public int End => Start + Length;

    /// <summary>Cuts a formula into its parts. It also works while somebody writes it.</summary>
    /// <param name="text">The formula, without the equals sign.</param>
    /// <returns>The parts, without the spaces.</returns>
    public static List<FormulaToken> Read(string text)
    {
        var tokens = new List<FormulaToken>();
        for (var i = 0; i < text.Length;)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            var token = ReadOne(text, i);
            tokens.Add(token);
            i = token.End;
        }

        return tokens;
    }

    private static FormulaToken ReadOne(string text, int start)
    {
        if (text.AsSpan(start).StartsWith(LostText, StringComparison.OrdinalIgnoreCase))
        {
            return new FormulaToken(FormulaTokenKind.Lost, start, LostText.Length);
        }

        if (FormulaReference.TryRead(text, start, out var reference))
        {
            return new FormulaToken(FormulaTokenKind.Reference, start, reference!.Length) { Reference = reference };
        }

        var first = text[start];
        var end = start + 1;
        if (char.IsAsciiDigit(first) || (first == '.' && end < text.Length && char.IsAsciiDigit(text[end])))
        {
            while (end < text.Length && (char.IsAsciiDigit(text[end]) || text[end] == '.'))
            {
                end++;
            }

            // 1.5E-3
            var power = end + 1;
            if (end < text.Length && text[end] is 'e' or 'E')
            {
                power += power < text.Length && text[power] is '+' or '-' ? 1 : 0;
                if (power < text.Length && char.IsAsciiDigit(text[power]))
                {
                    for (end = power; end < text.Length && char.IsAsciiDigit(text[end]); end++)
                    {
                    }
                }
            }

            return new FormulaToken(FormulaTokenKind.Number, start, end - start);
        }

        if (char.IsLetter(first) || first == '_')
        {
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '_' or '.'))
            {
                end++;
            }

            return new FormulaToken(FormulaTokenKind.Name, start, end - start);
        }

        if (first == '"')
        {
            // Two quotes are one in the text.
            while (end < text.Length && (text[end] != '"' || (end + 1 < text.Length && text[end + 1] == '"')))
            {
                end += text[end] == '"' ? 2 : 1;
            }

            return end < text.Length ? new FormulaToken(FormulaTokenKind.Text, start, end + 1 - start) : new FormulaToken(FormulaTokenKind.Unknown, start, text.Length - start);
        }

        var isTwo = end < text.Length && (first, text[end]) is ('<', '=' or '>') or ('>', '=');
        return new FormulaToken(
            first switch
            {
                '(' => FormulaTokenKind.Open,
                ')' => FormulaTokenKind.Close,
                ',' or ';' => FormulaTokenKind.Separator,
                '+' or '-' or '*' or '/' or '^' or '&' or '=' or '<' or '>' or '%' => FormulaTokenKind.Operator,
                _ => FormulaTokenKind.Unknown,
            },
            start,
            isTwo ? 2 : 1);
    }
}
