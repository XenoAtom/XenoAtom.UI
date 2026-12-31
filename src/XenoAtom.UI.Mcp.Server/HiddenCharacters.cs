// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Text;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>
/// Writes the characters that no person sees as <c>\u202E</c>. With them a text could tell an agent something of which the user of the app knows nothing, or read in another order than it stands.
/// </summary>
internal static class HiddenCharacters
{
    // The high half of the characters from U+E0000 to U+E03FF: letters without a picture, and the variants of ideographs.
    private const char Tags = '\uDB40';

    // Not those that belong to a word or to an emoji: the joiners U+200C and U+200D, the marks for the direction U+200E and U+200F, and U+FE0F.
    private static readonly SearchValues<char> s_hidden = SearchValues.Create("\u00AD\u180E\u200B\u202A\u202B\u202C\u202D\u202E\u2060\u2061\u2062\u2063\u2064\u2066\u2067\u2068\u2069\u206A\u206B\u206C\u206D\u206E\u206F\uFEFF\uFFF9\uFFFA\uFFFB\uDB40");

    /// <summary>Gets a text in which each of them can be read.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text itself when there is none.</returns>
    public static string Show(string text)
    {
        var next = text.AsSpan().IndexOfAny(s_hidden);
        if (next < 0)
        {
            return text;
        }

        var result = new StringBuilder(text.Length + 60);
        var rest = text.AsSpan();
        while (next >= 0)
        {
            result.Append(rest[..next]);
            var length = rest[next] == Tags && next + 1 < rest.Length && char.IsLowSurrogate(rest[next + 1]) ? 2 : 1;
            foreach (var character in rest.Slice(next, length))
            {
                result.Append(CultureInfo.InvariantCulture, $"\\u{(int)character:X4}");
            }

            rest = rest[(next + length)..];
            next = rest.IndexOfAny(s_hidden);
        }

        return result.Append(rest).ToString();
    }
}
