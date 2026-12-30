// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI;

namespace Gallery.Looks;

/// <summary>Finds the colors of a text in C#. It knows words, strings, numbers and comments, which is enough for the samples.</summary>
internal static class CodeColors
{
    private static readonly HashSet<string> s_words =
    [
        "async", "await", "bool", "break", "case", "class", "const", "default", "double", "else", "false", "for", "foreach", "if", "in", "int", "internal", "is", "new",
        "not", "null", "object", "or", "out", "override", "private", "protected", "public", "readonly", "record", "ref", "return", "sealed", "static", "string", "struct", "switch",
        "this", "true", "using", "var", "void", "when", "while", "with",
    ];

    public static List<TextSpan> Find(string code)
    {
        var spans = new List<TextSpan>();
        for (var i = 0; i < code.Length;)
        {
            var start = i;
            if (code.AsSpan(i).StartsWith("//"))
            {
                var end = code.IndexOf('\n', i);
                i = end < 0 ? code.Length : end;
                spans.Add(new TextSpan(start, i - start) { Color = ThemeColor.InkFaint });
            }
            else if (code[i] is '"' or '\'')
            {
                var quote = code[i++];
                while (i < code.Length && code[i] != quote && code[i] != '\n')
                {
                    i += code[i] == '\\' ? 2 : 1;
                }

                i = Math.Min(i + 1, code.Length);
                spans.Add(new TextSpan(start, i - start) { Color = ThemeColor.OkInk });
            }
            else if (char.IsLetter(code[i]) || code[i] == '_')
            {
                while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_'))
                {
                    i++;
                }

                if (s_words.Contains(code[start..i]))
                {
                    spans.Add(new TextSpan(start, i - start) { Color = ThemeColor.AccentInk });
                }
            }
            else if (char.IsAsciiDigit(code[i]))
            {
                while (i < code.Length && (char.IsAsciiDigit(code[i]) || (code[i] == '.' && i + 1 < code.Length && char.IsAsciiDigit(code[i + 1]))))
                {
                    i++;
                }

                spans.Add(new TextSpan(start, i - start) { Color = ThemeColor.CautionInk });
            }
            else
            {
                i++;
            }
        }

        return spans;
    }
}
