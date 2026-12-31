// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;

namespace XenoAtom.UI;

/// <summary>
/// Makes a text that somebody else has written say what is in it, such as the name of a file that comes from the network: <c>new TextBlock(() =&gt; VisibleText.Of(file.Name))</c>.
/// </summary>
/// <remarks>
/// A name can have signs that nobody sees and that change what the user reads. After U+202E the letters go from right to left, so a program with the name <c>photo</c>, U+202E, <c>gpj.exe</c> reads as <c>photoexe.jpg</c>. A new line
/// in a name can put a sentence of its own into a question. Here such a sign becomes one that can be seen. The rest stays as it is, also a text in Arabic or Hebrew, and emoji. The result is for reading
/// only: a program works with the real name.
/// </remarks>
public static class VisibleText
{
    private const string Directions = "\u202A\u202B\u202C\u202D\u202E\u2066\u2067\u2068\u2069";
    private static readonly SearchValues<char> s_inLines = SearchValues.Create([.. Enumerable.Range(0, 0xA0).Select(static c => (char)c).Where(static c => char.IsControl(c) && c is not ('\n' or '\t')), '\u2028', '\u2029', .. Directions]);
    private static readonly SearchValues<char> s_inName = SearchValues.Create([.. Enumerable.Range(0, 0xA0).Select(static c => (char)c).Where(char.IsControl), '\u2028', '\u2029', .. Directions]);

    /// <summary>Gets a name, or another text of one line. The end of a line in it becomes a sign too.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text to show. It is <paramref name="text"/> itself when each sign in it can be seen.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static string Of(string text) => Replace(text, s_inName);

    /// <summary>Gets the start of a name, or of another text of one line. This is for a message that repeats what somebody has typed or pasted, which can be a whole file.</summary>
    /// <param name="text">The text.</param>
    /// <param name="maxLength">How many characters the result has at most. A longer text ends with <c>…</c>, which is one of them. No letter is cut into two.</param>
    /// <returns>The text to show. It is <paramref name="text"/> itself when it is short enough and each sign in it can be seen.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxLength"/> is less than one.</exception>
    public static string Of(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);
        if (text.Length <= maxLength)
        {
            return Of(text);
        }

        // A letter with its accents, or an emoji, is several characters. One with more than there is room for is left out.
        var end = 0;
        while (end < maxLength - 1)
        {
            var length = StringInfo.GetNextTextElementLength(text.AsSpan(end, Math.Min(text.Length - end, maxLength - end)));
            if (end + length > maxLength - 1)
            {
                break;
            }

            end += length;
        }

        return Of(text[..end] + "…");
    }

    /// <summary>Gets a text that can have several lines, such as the message of an error with a name in it. Its lines and tabs stay.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text to show. It is <paramref name="text"/> itself when each sign in it can be seen.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public static string OfLines(string text) => Replace(text, s_inLines);

    /// <summary>Gets whether a sign changes the direction of the letters after it.</summary>
    internal static bool IsDirection(char c) => c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069';

    /// <summary>Gets what shows a control sign or the end of a line. Another one stays.</summary>
    internal static char GetSign(char c) => c switch
    {
        < ' ' => (char)('\u2400' + c),
        '\x7F' => '\u2421',
        > '\x7F' and < '\xA0' or '\u2028' or '\u2029' => '\uFFFD',
        _ => c,
    };

    private static string Replace(string text, SearchValues<char> signs)
    {
        ArgumentNullException.ThrowIfNull(text);
        var first = Find(text, 0, signs);
        return first < 0 ? text : string.Create(text.Length, (text, signs, first), static (result, state) =>
        {
            state.text.CopyTo(result);
            for (var i = state.first; i >= 0; i = Find(state.text, i + 1, state.signs))
            {
                result[i] = IsDirection(result[i]) ? '\uFFFD' : GetSign(result[i]);
            }
        });
    }

    private static int Find(string text, int start, SearchValues<char> signs)
    {
        while (text.AsSpan(start).IndexOfAny(signs) is >= 0 and var next)
        {
            start += next;

            // Where the end of a line stays, it can have two signs, as on Windows.
            if (text[start] != '\r' || start + 1 == text.Length || text[start + 1] != '\n' || signs.Contains('\n'))
            {
                return start;
            }

            start += 2;
        }

        return -1;
    }
}
