// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Editor.Model;

/// <summary>Finds the types and the members of a file in C#. It reads names, brackets and strings, and leaves out what stands in a body.</summary>
internal sealed class CSharpOutline(string text)
{
    private static readonly HashSet<string> s_notNames = ["public", "private", "protected", "internal", "static", "readonly", "override", "virtual", "abstract", "sealed", "async", "extern", "unsafe", "new", "partial", "required", "ref", "volatile", "event", "implicit", "explicit", ",", ".", "?", ":", "[", "("];

    private readonly List<OutlineItem> _items = [];

    // What stands around the place: whether types and members can be there.
    private readonly Stack<bool> _around = [];

    // The words since the last end of a declaration, with their lines. Strings and what stands in brackets are not in it.
    private readonly List<(string Word, int Line)> _words = [];
    private int _place;
    private int _line = 1;
    private int _spaceDepth;

    public IReadOnlyList<OutlineItem> Read()
    {
        while (_place < text.Length)
        {
            var character = text[_place];
            if (character == '\n')
            {
                _line++;
                _place++;
            }
            else if (character == '#' && IsFirstOfLine())
            {
                SkipLine();
            }
            else if (Skip())
            {
            }
            else if (char.IsLetter(character) || character is '_' or '@')
            {
                var start = _place++;
                while (_place < text.Length && (char.IsLetterOrDigit(text[_place]) || text[_place] == '_'))
                {
                    _place++;
                }

                _words.Add((text[start.._place], _line));
            }
            else
            {
                _place++;
                ReadSign(character);
            }
        }

        return _items;
    }

    private bool HasMembers => _around.Count == 0 || _around.Peek();

    private int Depth => _around.Count + _spaceDepth;

    private void ReadSign(char sign)
    {
        switch (sign)
        {
            case '{':
                _around.Push(HasMembers && Declare(isBody: true));
                _words.Clear();
                break;
            case '}':
                _around.TryPop(out _);
                _words.Clear();
                break;
            case ';':
                if (HasMembers)
                {
                    Declare(isBody: false);
                }

                _words.Clear();
                break;
            case '(' or '[':
                // An attribute stands before everything else, and says nothing here.
                var line = _line;
                SkipBrackets(sign, sign == '(' ? ')' : ']');
                if (sign == '(' || _words.Count > 0)
                {
                    _words.Add((sign.ToString(), line));
                }

                break;
            case '<':
                SkipTypes();
                break;
            case '=' when HasMembers:
                // The value of a field, or the body of a member: all to its end.
                if (_place < text.Length && text[_place] == '>')
                {
                    Declare(isBody: true);
                }
                else if (_words is [.., ("operator", _)])
                {
                    break;
                }
                else if (_words.Count > 0)
                {
                    Declare(isBody: false);
                }

                SkipValue();
                _words.Clear();
                break;
            case ',' or '.' or '?' or ':' or '~':
                _words.Add((sign.ToString(), _line));
                break;
        }
    }

    /// <summary>Takes the words before a body or before the end of a declaration.</summary>
    /// <param name="isBody">Whether a body follows.</param>
    /// <returns>Whether types and members can be in the body.</returns>
    private bool Declare(bool isBody)
    {
        for (var i = 0; i < _words.Count; i++)
        {
            var (word, line) = _words[i];
            if (word == "(")
            {
                break;
            }

            if (word == "namespace")
            {
                Add(string.Concat(_words.Skip(i + 1).Select(static next => next.Word)), OutlineKind.Space, line);
                _spaceDepth += isBody ? 0 : 1;
                return true;
            }

            if (word is "class" or "struct" or "interface" or "enum" or "record" or "extension" && i + 1 < _words.Count)
            {
                // "record struct" and "record class" have two of these words.
                var name = _words[i + 1].Word is "struct" or "class" && i + 2 < _words.Count ? _words[i + 2] : _words[i + 1];
                Add(name.Word == "(" ? word : name.Word, OutlineKind.Type, line);
                return word != "enum";
            }

            if (word == "delegate" && _words.FindIndex(static next => next.Word == "(") is > 0 and var end)
            {
                Add(_words[end - 1].Word, OutlineKind.Type, line);
                return false;
            }
        }

        // Outside of all types, only the lines of a program stand.
        if (_around.Count == 0 || _items.Count == 0 || !_items.Exists(static item => item.Kind == OutlineKind.Type))
        {
            return false;
        }

        // A bracket behind a modifier begins a type with several values, and not the parameters.
        var place = -1;
        for (var i = 1; i < _words.Count && place < 0; i++)
        {
            place = _words[i].Word == "(" && !s_notNames.Contains(_words[i - 1].Word) ? i : -1;
        }

        if (place > 0 && _words[place - 1] is var (method, first))
        {
            Add(_words[..place].Exists(static word => word.Word == "operator") ? "operator" : place > 1 && _words[place - 2].Word == "~" ? $"~{method}" : method, OutlineKind.Method, first);
        }
        else if ((isBody || _words.Exists(static word => word.Word == "event")) && _words.FindLastIndex(static word => word.Word is not ("(" or "[" or "?" or "." or ":" or ",")) is > 0 and var last)
        {
            Add(_words[last].Word, OutlineKind.Property, _words[last].Line);
        }

        return false;
    }

    private void Add(string name, OutlineKind kind, int line) => _items.Add(new OutlineItem(name.TrimStart('@'), kind, line, Depth));

    /// <summary>Goes behind a comment, a string or a character.</summary>
    /// <returns>Whether one was here.</returns>
    private bool Skip()
    {
        var rest = text.AsSpan(_place);
        if (rest.StartsWith("//"))
        {
            SkipLine();
            return true;
        }

        if (rest.StartsWith("/*"))
        {
            SkipTo(rest[2..].IndexOf("*/") is >= 0 and var end ? _place + end + 4 : text.Length);
            return true;
        }

        if (rest[0] == '\'')
        {
            SkipQuoted('\'', hasEscapes: true);
            return true;
        }

        // $@"…", @$"…", $"…" and $$"""…"""
        var signs = rest.IndexOfAnyExcept('$', '@') is >= 0 and var count ? count : rest.Length;
        if (signs == rest.Length || rest[signs] != '"')
        {
            return false;
        }

        var isVerbatim = rest[..signs].Contains('@');
        var dollars = rest[..signs].Count('$');
        var quotes = rest[signs..].IndexOfAnyExcept('"') is >= 0 and var many ? many : rest.Length - signs;
        _place += signs;
        if (quotes >= 3 && !isVerbatim)
        {
            var body = _place + quotes;
            var close = text.AsSpan(body).IndexOf(new string('"', quotes));
            SkipTo(close < 0 ? text.Length : body + close + quotes);
        }
        else
        {
            SkipQuoted('"', hasEscapes: !isVerbatim, isVerbatim, hasHoles: dollars > 0);
        }

        return true;
    }

    private void SkipQuoted(char quote, bool hasEscapes, bool isVerbatim = false, bool hasHoles = false)
    {
        _place++;
        while (_place < text.Length)
        {
            var character = text[_place++];
            if (character == '\n')
            {
                _line++;
                if (!isVerbatim)
                {
                    // It has no end, and the next line is code again.
                    return;
                }
            }
            else if (character == '\\' && hasEscapes)
            {
                _place++;
            }
            else if (character == '{' && hasHoles)
            {
                if (_place < text.Length && text[_place] == '{')
                {
                    _place++;
                }
                else
                {
                    SkipBrackets('{', '}');
                }
            }
            else if (character == quote)
            {
                if (!isVerbatim || _place >= text.Length || text[_place] != quote)
                {
                    return;
                }

                _place++;
            }
        }
    }

    /// <summary>Goes behind the bracket that belongs to the one before the place.</summary>
    private void SkipBrackets(char open, char close)
    {
        for (var depth = 1; _place < text.Length && depth > 0;)
        {
            if (Skip())
            {
                continue;
            }

            var character = text[_place++];
            _line += character == '\n' ? 1 : 0;
            depth += character == open ? 1 : character == close ? -1 : 0;
        }
    }

    /// <summary>Goes behind the types of a generic one. Where it is the sign for less, nothing happens.</summary>
    private void SkipTypes()
    {
        var depth = 1;
        for (var place = _place; place < text.Length; place++)
        {
            var character = text[place];
            depth += character == '<' ? 1 : character == '>' ? -1 : 0;
            if (depth == 0)
            {
                SkipTo(place + 1);
                return;
            }

            if (character is ';' or '{' or '}' or '"' or '=')
            {
                return;
            }
        }
    }

    /// <summary>Goes behind the end of a value, over all brackets in it.</summary>
    private void SkipValue()
    {
        for (var depth = 0; _place < text.Length;)
        {
            if (Skip())
            {
                continue;
            }

            var character = text[_place];
            if (character == '}' && depth == 0)
            {
                // The end is missing, and this is the one of the type.
                return;
            }

            _place++;
            _line += character == '\n' ? 1 : 0;
            depth += character is '{' or '(' or '[' ? 1 : character is '}' or ')' or ']' ? -1 : 0;
            if (character == ';' && depth <= 0)
            {
                return;
            }
        }
    }

    private void SkipLine() => _place = text.IndexOf('\n', _place) is >= 0 and var end ? end : text.Length;

    private void SkipTo(int place)
    {
        _line += text.AsSpan(_place, place - _place).Count('\n');
        _place = place;
    }

    private bool IsFirstOfLine() => text.AsSpan(0, _place).TrimEnd(" \t") is [] or [.., '\n'];
}
