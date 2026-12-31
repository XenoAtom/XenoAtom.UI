// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Xml;

namespace Editor.Model;

/// <summary>Finds the first error of an XML file. Behind it nobody knows what the rest means.</summary>
public static class XmlChecker
{
    // Nothing is loaded from elsewhere: a file that somebody looks at must not open others.
    private static readonly XmlReaderSettings s_settings = new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, CheckCharacters = true };

    /// <summary>Checks a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The problem, or nothing.</returns>
    public static IReadOnlyList<TextProblem> Check(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        try
        {
            using var reader = XmlReader.Create(new StringReader(text), s_settings);
            while (reader.Read())
            {
            }

            return [];
        }
        catch (XmlException exception)
        {
            var start = GetPlace(text, exception.LineNumber, exception.LinePosition);
            var length = start < text.Length ? text.AsSpan(start).IndexOfAny(" \t\r\n<>=\"'") : 0;

            // The place is in the list already, and it does not belong into the sentence.
            var message = exception.Message;
            var end = message.LastIndexOf(" Line ", StringComparison.Ordinal);
            return [new TextProblem(start, start == text.Length ? 0 : Math.Max(1, length < 0 ? text.Length - start : length), (end > 0 ? message[..end] : message).TrimEnd('.'))];
        }
    }

    private static int GetPlace(string text, int line, int column)
    {
        var start = 0;
        for (var i = 1; i < line; i++)
        {
            var end = text.AsSpan(start).IndexOfAny('\r', '\n');
            if (end < 0)
            {
                return text.Length;
            }

            start += end + (text.AsSpan(start + end).StartsWith("\r\n") ? 2 : 1);
        }

        return Math.Clamp(start + column - 1, 0, text.Length);
    }
}
