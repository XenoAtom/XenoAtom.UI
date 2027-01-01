// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Sheets.Model;
using XenoAtom.UI;
using XenoAtom.UI.Controls;
using XenoAtom.UI.Text;

namespace Sheets.Views;

/// <summary>A reference in a formula, with the color that it shares with the frame around its cells.</summary>
/// <param name="Reference">The reference.</param>
/// <param name="Start">Where it stands in the text of the cell.</param>
/// <param name="Color">The color. The same cells have the same one.</param>
internal readonly record struct ColoredReference(FormulaReference Reference, int Start, ThemeColor Color)
{
    /// <summary>Finds the references in what somebody writes. A text that is no formula has none.</summary>
    public static List<ColoredReference> Find(string text)
    {
        var found = new List<ColoredReference>();
        if (!text.StartsWith('='))
        {
            return found;
        }

        var known = new List<(string?, CellRange)>();
        foreach (var token in FormulaToken.Read(text[1..]))
        {
            if (token.Reference is { } reference)
            {
                var key = (reference.Sheet?.ToUpperInvariant(), reference.Range);
                var number = known.IndexOf(key);
                if (number < 0)
                {
                    number = known.Count;
                    known.Add(key);
                }

                found.Add(new ColoredReference(reference, token.Start + 1, SheetHues.GetReference(number)));
            }
        }

        return found;
    }
}

/// <summary>Writes the references of a formula in the colors of their frames.</summary>
internal sealed class FormulaColorizer : ITextColorizer
{
    public static FormulaColorizer Default { get; } = new();

    public bool IsQuick => true;

    public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState state, TextColorSpans colors)
    {
        if (!colors.IsRequested || line is not ['=', ..])
        {
            return default;
        }

        var text = line.ToString();
        var references = ColoredReference.Find(text);
        foreach (var token in FormulaToken.Read(text[1..]))
        {
            var start = token.Start + 1;
            if (token.Kind == FormulaTokenKind.Reference)
            {
                colors.Add(start, token.Length, references.Find(one => one.Start == start).Color);
            }
            else if (token.Kind is FormulaTokenKind.Name or FormulaTokenKind.Number or FormulaTokenKind.Text or FormulaTokenKind.Lost)
            {
                colors.Add(start, token.Length, token.Kind switch
                {
                    FormulaTokenKind.Name => TextColorKind.Keyword,
                    FormulaTokenKind.Number => TextColorKind.Number,
                    FormulaTokenKind.Text => TextColorKind.String,
                    _ => TextColorKind.Error,
                });
            }
        }

        return default;
    }
}

/// <summary>Knows the functions, for the list that opens while somebody writes a formula.</summary>
internal sealed class FormulaCompleter : ITextCompleter
{
    private static readonly TextCompletion[] s_functions =
    [
        .. FormulaFunction.All.Select(static function => new TextCompletion(function.Name)
        {
            NewText = function.Name + "()",
            CaretOffset = function.Most == 0 ? null : function.Name.Length + 1,
            Detail = function.Summary,
            Icon = Icons.Calculator,
            IconColor = ThemeColor.Chart5,
        }),
    ];

    public static FormulaCompleter Default { get; } = new();

    public ValueTask<IReadOnlyList<TextCompletion>> CompleteAsync(TextCompletionRequest request, CancellationToken cancellationToken)
    {
        var text = request.Text.ToString();
        return new(text.StartsWith('=') && FormulaEditor.CanStandAt(text, request.Start) ? s_functions : []);
    }
}

/// <summary>What somebody writes with in a cell. In a formula, a click on another cell or an arrow writes the name of that cell.</summary>
internal sealed class FormulaEditor : CellTextEditor
{
    private readonly Sheet _sheet;
    private (int Start, int Length) _last;

    public FormulaEditor(Sheet sheet, string text) : base(text)
    {
        _sheet = sheet;
        Field.Colorizer = FormulaColorizer.Default;
        Field.Completer = FormulaCompleter.Default;
    }

    public override bool TakesCells
    {
        get
        {
            var (text, caret) = (Text, ActiveField.MainCaret);
            return text.StartsWith('=') && ((_last.Length > 0 && caret.Position == _last.Start + _last.Length) || CanStandAt(text, Math.Min(caret.Position, caret.Anchor)));
        }
    }

    /// <summary>Gets whether a reference or a function can begin at a place of a formula.</summary>
    public static bool CanStandAt(string text, int position)
    {
        var before = position - 1;
        while (before > 0 && char.IsWhiteSpace(text[before]))
        {
            before--;
        }

        return before >= 0 && text[before] is '=' or '(' or ',' or ';' or '+' or '-' or '*' or '/' or '^' or '&' or '<' or '>' && !IsInText(text, position);
    }

    public override void PointAt(CellSource source, CellRange range, bool isNew)
    {
        var target = ((SheetSource)source).Sheet;
        var name = FormulaReference.Of(ReferenceEquals(target, _sheet) ? null : target.Name, range).ToString();
        var caret = ActiveField.MainCaret;
        var isSame = !isNew && _last.Length > 0;
        var (start, length) = isSame ? _last : (Math.Min(caret.Position, caret.Anchor), Math.Abs(caret.Position - caret.Anchor));
        if (isNew && _last.Length > 0 && caret.Position == _last.Start + _last.Length && !CanStandAt(Text, caret.Position))
        {
            // Another cell takes the place of the one before, until somebody writes a sign between them.
            (start, length) = _last;
        }

        Replace(start, length, name);
        _last = (start, name.Length);
    }

    private static bool IsInText(string text, int position) => text.AsSpan(0, position).Count('"') % 2 != 0;
}
