// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Editor.Model;

/// <summary>Finds what is wrong in a JSON file. It goes on after an error, so somebody sees all of them at once, and not one after the other.</summary>
/// <remarks>A test compares it with the reader of .NET: both agree whether a file is right.</remarks>
public ref struct JsonChecker
{
    // Whoever has more has opened the wrong file, or has to begin somewhere.
    private const int MostProblems = 100;

    private readonly ReadOnlySpan<char> _text;
    private readonly bool _isRelaxed;
    private readonly bool _hasManyValues;
    private readonly List<TextProblem> _problems = [];
    private readonly List<Level> _levels = [];
    private int _place;

    private JsonChecker(ReadOnlySpan<char> text, bool isRelaxed, bool hasManyValues)
    {
        _text = text;
        (_isRelaxed, _hasManyValues) = (isRelaxed, hasManyValues);
    }

    /// <summary>What comes next.</summary>
    private enum Next
    {
        /// <summary>A value. At its place in an array the end can come too.</summary>
        Value,

        /// <summary>The name of a property, or the end of the object.</summary>
        Name,

        /// <summary>The colon behind a name.</summary>
        Colon,

        /// <summary>A comma or the end.</summary>
        Comma,
    }

    /// <summary>Checks a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="isRelaxed">Whether comments are allowed, and a comma behind the last value.</param>
    /// <param name="hasManyValues">Whether one value follows the other, as in a file with one for each line.</param>
    /// <returns>The problems, in the order of the text.</returns>
    public static IReadOnlyList<TextProblem> Check(ReadOnlySpan<char> text, bool isRelaxed = false, bool hasManyValues = false)
    {
        var checker = new JsonChecker(text, isRelaxed, hasManyValues);
        checker.Run();

        // What has no end is known only at the end.
        checker._problems.Sort(static (left, right) => left.Start.CompareTo(right.Start));
        return checker._problems;
    }

    private readonly bool IsFull => _problems.Count >= MostProblems;

    private void Run()
    {
        var next = Next.Value;
        var hasValue = false;

        // Where the last comma was, while nothing has come behind it.
        var comma = -1;

        // Where the last value or bracket has ended: a comma that is missing belongs there.
        var end = 0;
        while (SkipSpace() && !IsFull)
        {
            var (start, letter) = (_place, _text[_place]);
            var isInObject = _levels.Count > 0 && _levels[^1].Names is not null;
            if (_levels.Count == 0 && hasValue && !_hasManyValues)
            {
                Add(start, _text.Length - start, "This stands behind the end. A file has one value");
                return;
            }

            if (letter is '}' or ']')
            {
                _place++;
                if (_levels.Count == 0)
                {
                    Add(start, 1, $"Nothing has opened this {letter}");
                    continue;
                }

                if (comma >= 0 && !_isRelaxed)
                {
                    Add(comma, 1, "There is a comma, and nothing comes behind it");
                }
                else if (isInObject && next is Next.Colon or Next.Value && letter == '}')
                {
                    Add(start, 1, "The value of the last name is missing");
                }

                Close(start, letter);
                (next, comma, end, hasValue) = (Next.Comma, -1, _place, true);
                next = GetNext(next);
                continue;
            }

            if (letter == ',')
            {
                _place++;
                if (_levels.Count == 0 || next != Next.Comma)
                {
                    Add(start, 1, _levels.Count == 0 ? "A comma stands only between the values of a list or an object" : isInObject && next is Next.Colon or Next.Value && isInObject ? "The value of the last name is missing" : "There is a comma, and nothing stands before it");
                }

                (next, comma) = (isInObject ? Next.Name : Next.Value, start);
                continue;
            }

            if (letter == ':')
            {
                _place++;
                if (next != Next.Colon)
                {
                    Add(start, 1, isInObject ? "There is no name before this colon" : "A colon stands only behind a name in { }");
                }

                next = isInObject ? Next.Value : next;
                continue;
            }

            // From here on it is a value or a name.
            if (next == Next.Comma)
            {
                AddMissing(end, start, "A comma is missing here");
                next = isInObject ? Next.Name : Next.Value;
            }
            else if (next == Next.Colon)
            {
                AddMissing(end, start, "A colon is missing here");
                next = Next.Value;
            }

            comma = -1;
            if (next == Next.Name)
            {
                next = ReadName(letter);
                end = _place;
                continue;
            }

            hasValue = true;
            if (letter is '{' or '[')
            {
                _place++;
                _levels.Add(new Level(start, letter == '{' ? new Dictionary<string, int>(StringComparer.Ordinal) : null));
                next = letter == '{' ? Next.Name : Next.Value;
                continue;
            }

            ReadValue(letter);
            (next, end) = (GetNext(Next.Comma), _place);
        }

        if (IsFull)
        {
            return;
        }

        if (!hasValue && _problems.Count == 0 && _text.Length > 0 && _text.ContainsAnyExcept(" \t\r\n"))
        {
            Add(0, _text.Length, "There is no value, only comments");
        }

        foreach (var level in CollectionsMarshal.AsSpan(_levels))
        {
            Add(level.Start, 1, $"This {_text[level.Start]} has no end");
        }
    }

    /// <summary>Between the values of a file with many of them stands no comma.</summary>
    private readonly Next GetNext(Next next) => _levels.Count == 0 && _hasManyValues ? Next.Value : next;

    private readonly void Add(int start, int length, string text, bool isWarning = false)
    {
        if (!IsFull)
        {
            _problems.Add(new TextProblem(start, length, text, isWarning));
        }
    }

    /// <summary>Names the letter before the gap: a place without a letter is hard to see.</summary>
    private readonly void AddMissing(int end, int start, string text) => Add(Math.Max(0, end - 1), end > 0 ? 1 : start, text);

    private void Close(int start, char letter)
    {
        // Of { [ } the inner one has no end. With no fitting one further out, this one is the wrong letter.
        var fits = _levels.FindLastIndex(level => level.Names is not null == (letter == '}'));
        if (fits < 0)
        {
            Add(start, 1, $"{(letter == '}' ? ']' : '}')} belongs here, and not {letter}");
            fits = _levels.Count - 1;
        }

        for (var i = _levels.Count - 1; i > fits; i--)
        {
            Add(_levels[i].Start, 1, $"This {(_levels[i].Names is null ? '[' : '{')} has no end");
        }

        _levels.RemoveRange(fits, _levels.Count - fits);
    }

    /// <summary>Reads a name, or what stands in its place.</summary>
    /// <returns>What comes behind it.</returns>
    private Next ReadName(char letter)
    {
        var start = _place;
        if (letter == '"')
        {
            var isWhole = ReadText();
            var name = _text[start.._place].ToString();
            var key = name.Contains('\\') ? Decode(name) : name;
            ref var place = ref CollectionsMarshal.GetValueRefOrAddDefault(_levels[^1].Names!, key, out var isThere);
            if (isThere && isWhole)
            {
                Add(start, _place - start, $"{name} is there twice. Most programs take only the last one", isWarning: true);
            }

            place = start;
            return Next.Colon;
        }

        if (letter is '{' or '[')
        {
            // The name is missing, and all of the value with it.
            Add(start, 1, "A name is missing here");
            _place++;
            _levels.Add(new Level(start, letter == '{' ? new Dictionary<string, int>(StringComparer.Ordinal) : null));
            var depth = _levels.Count;
            SkipLevel(depth);
            return Next.Comma;
        }

        SkipWord();
        Add(start, _place - start, "A name needs quotes: \"name\"");
        return Next.Colon;
    }

    /// <summary>Gets a name as a program reads it: <c>\u0061</c> is an <c>a</c>.</summary>
    private static string Decode(string name)
    {
        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(name));
            return reader.Read() && reader.GetString() is { } text ? $"\"{text}\"" : name;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // It has a fault of its own, which is told.
            return name;
        }
    }

    /// <summary>Goes behind the end of a value that nobody can check.</summary>
    private void SkipLevel(int depth)
    {
        var open = 1;
        while (open > 0 && SkipSpace())
        {
            switch (_text[_place])
            {
                case '"':
                    ReadText();
                    continue;
                case '{' or '[':
                    open++;
                    break;
                case '}' or ']':
                    open--;
                    break;
            }

            _place++;
        }

        if (open == 0)
        {
            _levels.RemoveRange(depth - 1, _levels.Count - depth + 1);
        }
    }

    private void ReadValue(char letter)
    {
        var start = _place;
        if (letter == '"')
        {
            ReadText();
            return;
        }

        SkipWord();
        var word = _text[start.._place];
        if (word is "true" or "false" or "null")
        {
            return;
        }

        if (letter is '-' or '+' or '.' or (>= '0' and <= '9'))
        {
            if (!IsNumber(word))
            {
                Add(start, word.Length, GetNumberProblem(word));
            }

            return;
        }

        Add(start, word.Length, letter == '\'' ? "A text needs double quotes" : word is "True" or "False" or "TRUE" or "FALSE" or "None" or "NULL" or "undefined" ? $"{word} is no value here. JSON has true, false and null" : "This is no value. A text needs quotes");
    }

    private static string GetNumberProblem(ReadOnlySpan<char> word)
    {
        var digits = word.TrimStart("+-");
        return word[0] == '+' ? "A number has no + before it"
            : digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? "A number has only the digits 0 to 9"
            : digits is ['0', >= '0' and <= '9', ..] ? "A number does not begin with 0"
            : digits is ['.', ..] ? "A number needs a digit before the point"
            : "This is no number";
    }

    private static bool IsNumber(ReadOnlySpan<char> word)
    {
        var place = word[0] == '-' ? 1 : 0;
        var whole = CountDigits(word[place..]);
        if (whole == 0 || (whole > 1 && word[place] == '0'))
        {
            return false;
        }

        place += whole;
        if (place < word.Length && word[place] == '.')
        {
            var part = CountDigits(word[(place + 1)..]);
            if (part == 0)
            {
                return false;
            }

            place += part + 1;
        }

        if (place < word.Length && word[place] is 'e' or 'E')
        {
            place++;
            place += place < word.Length && word[place] is '+' or '-' ? 1 : 0;
            var power = CountDigits(word[Math.Min(place, word.Length)..]);
            if (power == 0)
            {
                return false;
            }

            place += power;
        }

        return place == word.Length;
    }

    private static int CountDigits(ReadOnlySpan<char> text)
    {
        var count = text.IndexOfAnyExceptInRange('0', '9');
        return count < 0 ? text.Length : count;
    }

    /// <summary>Reads a text with its quotes. One without an end ends with its line.</summary>
    /// <returns>Whether it is right.</returns>
    private bool ReadText()
    {
        var (start, count) = (_place, _problems.Count);
        for (_place++; _place < _text.Length; _place++)
        {
            var letter = _text[_place];
            if (letter == '"')
            {
                _place++;
                return _problems.Count == count;
            }

            if (letter is '\r' or '\n')
            {
                break;
            }

            if (letter < ' ')
            {
                Add(_place, 1, letter == '\t' ? "A tab in a text is written as \\t" : "This letter cannot be seen, and a text needs it as \\u and four digits");
            }
            else if (letter == '\\')
            {
                var length = GetEscapeLength(_text[_place..]);
                if (length == 0)
                {
                    var end = Math.Min(_text.Length, _place + 2);
                    Add(_place, end - _place, "This is no sign for a letter. A \\ itself is written as \\\\");
                    _place += end < _text.Length && _text[end - 1] is not ('\r' or '\n') ? 1 : 0;
                }
                else
                {
                    _place += length - 1;
                }
            }
        }

        Add(start, _place - start, "This text has no quote at its end");
        return false;
    }

    private static int GetEscapeLength(ReadOnlySpan<char> text) => text switch
    {
        [_, '"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't', ..] => 2,
        [_, 'u', var a, var b, var c, var d, ..] when char.IsAsciiHexDigit(a) && char.IsAsciiHexDigit(b) && char.IsAsciiHexDigit(c) && char.IsAsciiHexDigit(d) => 6,
        _ => 0,
    };

    /// <summary>Goes behind something without quotes.</summary>
    private void SkipWord()
    {
        var start = _place;
        if (_text[start] == '\'')
        {
            // Somebody has taken the wrong quotes, and what is between them can have spaces.
            var end = _text[(start + 1)..].IndexOfAny("'\r\n");
            if (end >= 0 && _text[start + 1 + end] == '\'')
            {
                _place = start + end + 2;
                return;
            }
        }

        var length = _text[start..].IndexOfAny(" \t\r\n,:{}[]\"/");
        _place = length < 0 ? _text.Length : start + Math.Max(1, length);
    }

    /// <summary>Goes to the next letter that means something.</summary>
    /// <returns>Whether there is one.</returns>
    private bool SkipSpace()
    {
        while (_place < _text.Length)
        {
            var space = _text[_place..].IndexOfAnyExcept(" \t\r\n");
            if (space < 0)
            {
                _place = _text.Length;
                break;
            }

            _place += space;
            if (_text[_place] != '/' || _place + 1 >= _text.Length || _text[_place + 1] is not ('/' or '*'))
            {
                return true;
            }

            var (start, isBlock) = (_place, _text[_place + 1] == '*');
            var end = isBlock ? _text[(start + 2)..].IndexOf("*/") : _text[(start + 2)..].IndexOfAny("\r\n");
            _place = end < 0 ? _text.Length : start + 2 + end + (isBlock ? 2 : 0);
            if (isBlock && end < 0)
            {
                Add(start, 2, "This comment has no end");
            }
            else if (!_isRelaxed)
            {
                Add(start, _place - start, "JSON has no comments");
            }
        }

        return false;
    }

    /// <param name="Start">Where its bracket is.</param>
    /// <param name="Names">The names of an object, or <see langword="null"/> for a list.</param>
    private readonly record struct Level(int Start, Dictionary<string, int>? Names);
}
