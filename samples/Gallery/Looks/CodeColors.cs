// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using Gallery.Code;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Gallery.Looks;

/// <summary>Finds the colors of a text in C# that is no editor, with the colorizer of the editor.</summary>
internal static class CodeColors
{
    public static List<TextSpan> Find(string code)
    {
        var (spans, found, state) = (new List<TextSpan>(), new List<TextColorSpan>(), default(TextColorState));
        using var reader = new TextSnapshot(code).ReadLines(0);
        while (reader.MoveNext())
        {
            found.Clear();
            state = CSharpColorizer.Default.ColorLine(reader.Text, state, new TextColorSpans(found));
            foreach (var span in found)
            {
                if (GetColor(span.Kind) is { IsInherited: false } color)
                {
                    spans.Add(new TextSpan(reader.Line.Start + span.Start, span.Length) { Color = color });
                }
            }
        }

        return spans;
    }

    private static ThemeColor GetColor(TextColorKind kind) => kind switch
    {
        TextColorKind.Keyword => ThemeColor.AccentInk,
        TextColorKind.String => ThemeColor.OkInk,
        TextColorKind.Number => ThemeColor.CautionInk,
        TextColorKind.Type or TextColorKind.Directive => ThemeColor.CodeType,
        TextColorKind.Name or TextColorKind.CommentTag => ThemeColor.CodeName,
        TextColorKind.Comment => ThemeColor.InkFaint,
        _ => ThemeColor.Inherited,
    };
}
