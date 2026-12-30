// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;

namespace XenoAtom.UI.Text;

/// <summary>Takes the patterns apart with which .NET writes dates and times.</summary>
internal static class DatePattern
{
    /// <summary>Gets the parts of a pattern.</summary>
    /// <param name="pattern">The pattern, such as <c>d. MMM yyyy 'г'.</c></param>
    /// <returns>The parts. The fields are as they stand in the pattern, and the text between them is without its quotes.</returns>
    public static List<Part> Split(string pattern)
    {
        var parts = new List<Part>();
        for (var i = 0; i < pattern.Length;)
        {
            var first = pattern[i];
            if (first is '\'' or '"')
            {
                var end = pattern.IndexOf(first, i + 1);
                end = end < 0 ? pattern.Length : end;
                parts.Add(new Part(pattern[(i + 1)..end], IsField: false));
                i = end + 1;
            }
            else if (first == '\\')
            {
                parts.Add(new Part(pattern[(i + 1)..Math.Min(i + 2, pattern.Length)], IsField: false));
                i += 2;
            }
            else
            {
                var length = 1;
                var isField = first is 'd' or 'M' or 'y' or 'g' or 'h' or 'H' or 'm' or 's' or 't' or 'f' or 'F' or 'K' or 'z';
                while (isField && i + length < pattern.Length && pattern[i + length] == first)
                {
                    length++;
                }

                parts.Add(new Part(pattern.Substring(i, length), isField));
                i += length;
            }
        }

        return parts;
    }

    /// <summary>Gets whether a character belongs to a word.</summary>
    public static bool IsLetter(char letter) => char.IsLetter(letter) || char.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    /// <summary>A part of a pattern.</summary>
    /// <param name="Text">Its text.</param>
    /// <param name="IsField">Whether a value takes its place.</param>
    public readonly record struct Part(string Text, bool IsField)
    {
        /// <summary>Gets how it stands in a pattern.</summary>
        public string Written => IsField || (Text.Length == 1 && !IsLetter(Text[0]) && Text[0] is not ('\'' or '"' or '\\' or '%')) ? Text : $"\"{Text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
    }
}
