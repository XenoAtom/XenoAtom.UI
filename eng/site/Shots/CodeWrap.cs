// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Shots;

/// <summary>Breaks the long lines of a sample, because a page is narrower than an editor and nobody should have to scroll code to its side.</summary>
internal static class CodeWrap
{
    private const int MostLetters = 92; // The test of the docs has the same limit for the code in the pages
    private const int FewestLetters = 24;

    public static string Wrap(string code) => string.Join('\n', code.Split('\n').SelectMany(static line => WrapLine(line)));

    private static IEnumerable<string> WrapLine(string line)
    {
        var indent = line.Length - line.TrimStart().Length;
        var isComment = line.AsSpan(indent).StartsWith("//");
        var next = new string(' ', isComment ? indent : indent + 4) + (isComment ? "// " : "");
        while (line.Length > MostLetters && FindBreak(line, indent, isComment) is > 0 and var place)
        {
            yield return line[..place].TrimEnd();
            line = next + line[place..].TrimStart();
        }

        yield return line;
    }

    /// <summary>Finds the last place outside of a string with the fewest brackets around it, or 0.</summary>
    private static int FindBreak(string line, int indent, bool isComment)
    {
        var (best, bestDepth, depth) = (0, int.MaxValue, 0);
        var isText = false;
        for (var i = Math.Max(indent, 1); i < Math.Min(line.Length - 1, MostLetters); i++)
        {
            var letter = line[i];
            if (isComment)
            {
                if (letter == ' ' && i > indent + 2)
                {
                    best = i;
                }

                continue;
            }

            if (letter == '"' && line[i - 1] is not ('\\' or '\''))
            {
                isText = !isText;
            }

            if (isText)
            {
                continue;
            }

            // A type with arguments, such as Dictionary<int, string>
            if (letter == '<' && char.IsLetterOrDigit(line[i - 1]))
            {
                depth += 4;
            }
            else if (letter == '>' && line[i - 1] != '=' && line[i - 1] != ' ')
            {
                depth -= 4;
            }

            if (letter is '(' or '[' or '{')
            {
                depth++;
                if (letter != '{')
                {
                    Add(i + 1, (depth * 2) + 1);
                }
            }
            else if (letter is ')' or ']' or '}')
            {
                depth--;
            }
            else if (letter is ',' or ';' && line[i + 1] == ' ')
            {
                Add(i + 1, (depth * 2) - 1);
            }
            else if (letter == '.' && line[i - 1] == ')')
            {
                Add(i, (depth * 2) - 1);
            }
            else if (letter == '>' && line[i - 1] == '=')
            {
                Add(i + 1, depth * 2);
            }
            else if (line[i - 1] == ' ' && (line.AsSpan(i) is ['?' or ':' or '{', ' ', ..] or ['&', '&', ..] or ['|', '|', ..]))
            {
                Add(i, depth * 2);
            }
        }

        return best;

        void Add(int place, int cost)
        {
            if (place - indent >= FewestLetters && cost <= bestDepth && line[place] is not (')' or ']' or '}'))
            {
                (best, bestDepth) = (place, cost);
            }
        }
    }
}
