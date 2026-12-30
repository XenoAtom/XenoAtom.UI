// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Text;

namespace Gallery.Code;

/// <summary>Finds the colors of C#. It knows how words, texts, numbers and comments are written, and nothing about what they mean.</summary>
/// <remarks>
/// The state for the next line says in what it begins: a comment, or a text of several lines with the number of its quotes and dollars. Within the braces of such a text there is code again.
/// </remarks>
public sealed class CSharpColorizer : ITextColorizer
{
    /// <summary>Gets the colorizer.</summary>
    public static CSharpColorizer Default { get; } = new();

    /// <inheritdoc/>
    public bool IsQuick => true;

    /// <inheritdoc/>
    public int ColorLine(ReadOnlySpan<char> line, int state, TextColorSpans colors)
    {
        var reader = new Reader(line, colors);
        return reader.ReadLine(State.From(state)).Value;
    }

    /// <summary>In what a line begins: code, a comment, or a text of several lines.</summary>
    private readonly record struct State(Kind Kind, int Quotes, int Dollars, int Braces)
    {
        /// <summary>Gets the number for it. <see cref="Braces"/> is 0 in the text itself, and otherwise the number of braces that are open in its code.</summary>
        public int Value => (int)Kind | (Quotes << 4) | (Dollars << 12) | (Braces << 20);

        public static State From(int value) => new((Kind)(value & 0xF), (value >> 4) & 0xFF, (value >> 12) & 0xFF, (value >> 20) & 0xFF);
    }

    private enum Kind
    {
        Code,
        Comment,
        Verbatim,
        Raw,
    }

    private ref struct Reader(ReadOnlySpan<char> line, TextColorSpans colors)
    {
        private readonly ReadOnlySpan<char> _line = line;
        private int _place;

        public State ReadLine(State state)
        {
            if (state.Kind == Kind.Comment)
            {
                return ReadComment(0) ? ReadCode(0, out _) : state;
            }

            if (state.Kind != Kind.Code)
            {
                return ReadRestOfText(state);
            }

            var start = _line.IndexOfAnyExcept(' ', '\t');
            if (start >= 0 && _line[start] == '#' && !_line[start..].StartsWith("#:"))
            {
                colors.Add(start, _line.Length - start, TextColorKind.Directive);
                return default;
            }

            return ReadCode(0, out _);
        }

        private State ReadRestOfText(State state)
        {
            if (state.Braces > 0)
            {
                // The line begins in the code of a text.
                var inner = ReadCode(state.Braces, out var braces);
                if (braces > 0)
                {
                    return inner.Kind == Kind.Comment ? inner : state with { Braces = Math.Min(braces, 255) };
                }
            }

            // The brace that has ended the code belongs to the text.
            state = ReadText(state.Braces > 0 ? _place - 1 : _place, state with { Braces = 0 });
            return state.Kind == Kind.Code ? ReadCode(0, out _) : state;
        }

        /// <summary>Reads code up to the end of the line, or up to the brace that ends the code in a text.</summary>
        /// <param name="open">The number of braces that are open, or 0 when it is no code in a text.</param>
        /// <param name="left">The number of them at the end.</param>
        /// <returns>The state for the next line.</returns>
        private State ReadCode(int open, out int left)
        {
            var isInText = open > 0;
            left = open;
            var isDeclaration = false;
            while (_place < _line.Length)
            {
                var (start, c) = (_place, _line[_place]);
                var next = _place + 1 < _line.Length ? _line[_place + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    _place = _line.Length;
                    colors.Add(start, _place - start, TextColorKind.Comment);
                }
                else if (c == '/' && next == '*')
                {
                    if (!ReadComment(2))
                    {
                        return new State(Kind.Comment, 0, 0, 0);
                    }
                }
                else if (c == '"' || (c is '@' or '$' && next is '"' or '@' or '$'))
                {
                    if (ReadStartOfText() is { Kind: not Kind.Code } state)
                    {
                        return state;
                    }
                }
                else if (c == '\'')
                {
                    ReadCharacter();
                }
                else if (IsLetter(c) || (c == '@' && IsLetter(next)))
                {
                    isDeclaration = ReadWord(isDeclaration);
                    continue;
                }
                else if (char.IsAsciiDigit(c) || (c == '.' && char.IsAsciiDigit(next) && (start == 0 || _line[start - 1] != '.')))
                {
                    ReadNumber();
                }
                else
                {
                    _place++;
                    if (isInText && c == '{')
                    {
                        left++;
                    }
                    else if (isInText && c == '}' && --left == 0)
                    {
                        return default;
                    }
                }

                isDeclaration &= c is ' ' or '\t';
            }

            return default;
        }

        private bool ReadComment(int skipped)
        {
            var (start, end) = (_place, _line[(_place + skipped)..].IndexOf("*/"));
            _place = end < 0 ? _line.Length : _place + skipped + end + 2;
            colors.Add(start, _place - start, TextColorKind.Comment);
            return end >= 0;
        }

        /// <summary>Reads a word.</summary>
        /// <returns>Whether the next word is the name of a type.</returns>
        private bool ReadWord(bool isType)
        {
            var start = _place++;
            while (_place < _line.Length && (IsLetter(_line[_place]) || char.IsDigit(_line[_place])))
            {
                _place++;
            }

            var word = _line[start.._place];
            var isMember = start > 0 && _line[start - 1] == '.' && (start == 1 || _line[start - 2] != '.');
            if (!isMember && IsKeyword(word))
            {
                colors.Add(start, word.Length, TextColorKind.Keyword);
                return word is "class" or "struct" or "record" or "interface" or "enum" or "new" or "is" or "as";
            }

            var kind = isType ? TextColorKind.Type : _place < _line.Length && _line[_place] == '(' ? TextColorKind.Name : TextColorKind.Plain;
            colors.Add(start, word.Length, kind);
            return false;
        }

        private void ReadNumber()
        {
            var start = _place++;
            var isHex = _place < _line.Length && _line[start] == '0' && _line[_place] is 'x' or 'X';
            while (_place < _line.Length)
            {
                var c = _line[_place];
                var isPart = char.IsAsciiLetterOrDigit(c) || c == '_'
                    || (c == '.' && _place + 1 < _line.Length && char.IsAsciiDigit(_line[_place + 1]))
                    || (c is '+' or '-' && !isHex && _line[_place - 1] is 'e' or 'E');
                if (!isPart)
                {
                    break;
                }

                _place++;
            }

            colors.Add(start, _place - start, TextColorKind.Number);
        }

        private void ReadCharacter()
        {
            var start = _place++;
            while (_place < _line.Length && _line[_place] != '\'')
            {
                _place += _line[_place] == '\\' ? 2 : 1;
            }

            _place = Math.Min(_place + 1, _line.Length);
            colors.Add(start, _place - start, TextColorKind.String);
        }

        private State ReadStartOfText()
        {
            var (start, dollars, isVerbatim) = (_place, 0, false);
            for (; _place < _line.Length && _line[_place] is '$' or '@'; _place++)
            {
                dollars += _line[_place] == '$' ? 1 : 0;
                isVerbatim |= _line[_place] == '@';
            }

            if (_place == _line.Length || _line[_place] != '"')
            {
                return default;
            }

            var quotes = CountOf('"');
            dollars = Math.Min(dollars, 255);
            if (!isVerbatim && quotes >= 3)
            {
                _place += quotes;
                return ReadText(start, new State(Kind.Raw, Math.Min(quotes, 255), dollars, 0));
            }

            _place++;
            if (isVerbatim)
            {
                return ReadText(start, new State(Kind.Verbatim, 1, dollars, 0));
            }

            // A usual text ends with the line, also when somebody has not closed it yet.
            ReadText(start, new State(Kind.Code, 1, dollars, 0));
            return default;
        }

        /// <summary>Reads the rest of a text.</summary>
        /// <param name="start">Where its color begins.</param>
        /// <param name="state">What it is.</param>
        /// <returns>The state for the next line, or code when the text ends in this one.</returns>
        private State ReadText(int start, State state)
        {
            while (_place < _line.Length)
            {
                var c = _line[_place];
                if (c == '\\' && state.Kind == Kind.Code)
                {
                    _place = Math.Min(_place + 2, _line.Length);
                }
                else if (c == '"')
                {
                    var quotes = CountOf('"');
                    if (state.Kind == Kind.Verbatim && quotes >= 2)
                    {
                        // Two of them are one in the text.
                        _place += 2;
                        continue;
                    }

                    _place += state.Kind == Kind.Raw ? quotes : 1;
                    if (quotes >= state.Quotes)
                    {
                        colors.Add(start, _place - start, TextColorKind.String);
                        return default;
                    }
                }
                else if (c == '{' && state.Dollars > 0)
                {
                    var braces = CountOf('{');
                    _place += braces;
                    if (state.Kind != Kind.Raw ? braces % 2 == 0 : braces < state.Dollars)
                    {
                        continue;
                    }

                    colors.Add(start, _place - start, TextColorKind.String);
                    ReadCode(state.Dollars, out var left);
                    if (left > 0)
                    {
                        return state.Kind == Kind.Code ? default : state with { Braces = Math.Min(left, 255) };
                    }

                    start = _place - 1;
                }
                else
                {
                    _place++;
                }
            }

            colors.Add(start, _place - start, TextColorKind.String);
            return state.Kind == Kind.Code ? default : state;
        }

        private readonly int CountOf(char c)
        {
            var count = _line[_place..].IndexOfAnyExcept(c);
            return count < 0 ? _line.Length - _place : count;
        }
    }

    private static bool IsLetter(char c) => char.IsAsciiLetter(c) || c == '_' || (c > '\x7F' && char.IsLetter(c));

    // The words that are only sometimes special are here when hardly anybody uses them as a name.
    private static bool IsKeyword(ReadOnlySpan<char> word) => word is
        "abstract" or "and" or "as" or "async" or "await" or "base" or "bool" or "break" or "byte" or "case" or "catch" or "char" or "checked" or "class" or "const" or "continue"
        or "decimal" or "default" or "delegate" or "do" or "double" or "else" or "enum" or "event" or "explicit" or "extern" or "false" or "finally" or "fixed" or "float" or "for"
        or "foreach" or "get" or "goto" or "if" or "implicit" or "in" or "init" or "int" or "interface" or "internal" or "is" or "lock" or "long" or "nameof" or "namespace" or "new"
        or "nint" or "not" or "nuint" or "null" or "object" or "operator" or "or" or "out" or "override" or "params" or "partial" or "private" or "protected" or "public" or "readonly"
        or "record" or "ref" or "required" or "return" or "sbyte" or "scoped" or "sealed" or "set" or "short" or "sizeof" or "stackalloc" or "static" or "string" or "struct" or "switch"
        or "this" or "throw" or "true" or "try" or "typeof" or "uint" or "ulong" or "unchecked" or "unsafe" or "ushort" or "using" or "var" or "virtual" or "void" or "volatile" or "when"
        or "where" or "while" or "with" or "yield";
}
