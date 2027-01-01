// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace Gallery.Code;

/// <summary>Finds the colors of JSON, also of files with comments.</summary>
public sealed class JsonColorizer : ITextColorizer
{
    private const int InComment = 1;

    /// <summary>Gets the colorizer.</summary>
    public static JsonColorizer Default { get; } = new();

    /// <inheritdoc/>
    public bool IsQuick => true;

    /// <inheritdoc/>
    public TextColorState ColorLine(ReadOnlySpan<char> line, TextColorState previous, TextColorSpans colors)
    {
        var state = previous.Value;
        var place = 0;
        while (place < line.Length)
        {
            var start = place;
            var rest = line[place..];
            if (state == InComment || rest.StartsWith("/*"))
            {
                var skipped = state == InComment ? 0 : 2;
                var end = rest[skipped..].IndexOf("*/");
                state = end < 0 ? InComment : 0;
                place = end < 0 ? line.Length : place + skipped + end + 2;
                colors.Add(start, place - start, TextColorKind.Comment);
            }
            else if (rest.StartsWith("//"))
            {
                place = line.Length;
                colors.Add(start, place - start, TextColorKind.Comment);
            }
            else if (rest[0] == '"')
            {
                place++;
                while (place < line.Length && line[place] != '"')
                {
                    place += line[place] == '\\' ? 2 : 1;
                }

                place = Math.Min(place + 1, line.Length);
                var isName = line[place..].TrimStart(" \t") is [':', ..];
                colors.Add(start, place - start, isName ? TextColorKind.Name : TextColorKind.String);
            }
            else if (char.IsAsciiLetterOrDigit(rest[0]) || rest[0] == '-')
            {
                place++;
                while (place < line.Length && (char.IsAsciiLetterOrDigit(line[place]) || line[place] is '.' or '+' or '-'))
                {
                    place++;
                }

                colors.Add(start, place - start, line[start..place] is "true" or "false" or "null" ? TextColorKind.Keyword : char.IsAsciiLetter(rest[0]) ? TextColorKind.Error : TextColorKind.Number);
            }
            else
            {
                place++;
            }
        }

        return new TextColorState(state);
    }
}
