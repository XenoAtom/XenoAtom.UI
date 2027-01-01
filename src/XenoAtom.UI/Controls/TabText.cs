// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Text;

namespace XenoAtom.UI.Controls;

/// <summary>Writes cells as a text with tabs, as spreadsheets exchange them through the clipboard.</summary>
internal static class TabText
{
    private static readonly SearchValues<char> s_special = SearchValues.Create("\t\r\n\"");

    /// <summary>Adds the text of a cell. One with a tab, a quote or several lines is put into quotes.</summary>
    public static void Append(StringBuilder text, string cell)
    {
        if (cell.AsSpan().ContainsAny(s_special))
        {
            text.Append('"').Append(cell.Replace("\"", "\"\"")).Append('"');
        }
        else
        {
            text.Append(cell);
        }
    }

    /// <summary>Reads the cells of such a text: lines with a tab between two cells. What is in quotes can have tabs and lines.</summary>
    /// <returns>The lines. Each one has its own number of cells.</returns>
    public static List<List<string>> Parse(string text)
    {
        var lines = new List<List<string>> { new() };
        var at = 0;
        while (true)
        {
            string cell;
            if (at < text.Length && text[at] == '"' && FindEnd(text, at + 1) is var end and >= 0)
            {
                cell = text[(at + 1)..end].Replace("\"\"", "\"");
                at = end + 1;
            }
            else
            {
                var length = text.AsSpan(at).IndexOfAny('\t', '\r', '\n');
                cell = length < 0 ? text[at..] : text.Substring(at, length);
                at += cell.Length;
            }

            lines[^1].Add(cell);
            if (at >= text.Length)
            {
                break;
            }

            if (text[at] == '\t')
            {
                at++;
                continue;
            }

            at += text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? 2 : 1;
            if (at >= text.Length)
            {
                // The last line ends with a line break too.
                break;
            }

            lines.Add([]);
        }

        return lines;
    }

    /// <summary>Finds the quote that ends a cell, or -1 when it is no cell in quotes: a text can begin with one.</summary>
    private static int FindEnd(string text, int at)
    {
        while ((at = text.IndexOf('"', at)) >= 0)
        {
            if (at + 1 < text.Length && text[at + 1] == '"')
            {
                at += 2;
                continue;
            }

            return at + 1 == text.Length || text[at + 1] is '\t' or '\r' or '\n' ? at : -1;
        }

        return -1;
    }
}
