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
}
