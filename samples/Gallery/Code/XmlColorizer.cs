// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace Gallery.Code;

/// <summary>Finds the colors of XML. A tag, a value and a comment can go over several lines.</summary>
public sealed class XmlColorizer : ITextColorizer
{
    private const int InText = 0;
    private const int InTag = 1;
    private const int InValue = 2;
    private const int InSingleValue = 3;
    private const int InComment = 4;
    private const int InData = 5;

    /// <summary>Gets the colorizer.</summary>
    public static XmlColorizer Default { get; } = new();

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
            switch (state)
            {
                case InComment:
                    ReadTo(rest, "-->", TextColorKind.Comment, InText);
                    break;
                case InData:
                    ReadTo(rest, "]]>", TextColorKind.String, InText);
                    break;
                case InValue:
                    ReadTo(rest, "\"", TextColorKind.String, InTag);
                    break;
                case InSingleValue:
                    ReadTo(rest, "'", TextColorKind.String, InTag);
                    break;
                case InTag when rest[0] is '"' or '\'':
                    // The quote belongs to the value.
                    colors.Add(place++, 1, TextColorKind.String);
                    state = rest[0] == '"' ? InValue : InSingleValue;
                    break;
                case InTag when rest[0] == '>':
                    colors.Add(place++, 1, TextColorKind.Sign);
                    state = InText;
                    break;
                case InTag when IsNamePart(rest[0]):
                    colors.Add(start, SkipName(line), TextColorKind.Name);
                    break;
                case InTag:
                    place++;
                    break;
                case InText when rest.StartsWith("<!--"):
                    state = InComment;
                    break;
                case InText when rest.StartsWith("<![CDATA["):
                    state = InData;
                    break;
                case InText when rest[0] == '<':
                    place++;
                    place += place < line.Length && line[place] is '/' or '?' or '!' ? 1 : 0;
                    colors.Add(start, place - start, TextColorKind.Sign);
                    colors.Add(place, SkipName(line), TextColorKind.Keyword);
                    state = InTag;
                    break;
                case InText when rest[0] == '&' && rest.IndexOf(';') is > 0 and < 12 and var end:
                    place += end + 1;
                    colors.Add(start, end + 1, TextColorKind.Number);
                    break;
                default:
                    var next = rest[1..].IndexOfAny('<', '&');
                    place = next < 0 ? line.Length : place + 1 + next;
                    break;
            }
        }

        return new TextColorState(state);

        void ReadTo(ReadOnlySpan<char> rest, ReadOnlySpan<char> end, TextColorKind kind, int next)
        {
            var index = rest.IndexOf(end);
            var length = index < 0 ? rest.Length : index + end.Length;
            colors.Add(place, length, kind);
            place += length;
            state = index < 0 ? state : next;
        }

        int SkipName(ReadOnlySpan<char> line)
        {
            var start = place;
            while (place < line.Length && IsNamePart(line[place]))
            {
                place++;
            }

            return place - start;
        }
    }

    private static bool IsNamePart(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ':';
}
