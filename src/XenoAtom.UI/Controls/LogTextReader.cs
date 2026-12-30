// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;

namespace XenoAtom.UI.Controls;

/// <summary>
/// Reads the lines of a text with the escape sequences of a terminal. Only colors and what makes letters bold, faint, underlined, struck through or inverse are taken over. All
/// other sequences are left out: they come from programs that nobody controls, and none of them moves, clears or opens something.
/// </summary>
/// <remarks>
/// It never fails, and the time grows only with the length of the text. A sequence ends with its line, and one that is broken hides nothing: the text behind it is there.
/// </remarks>
internal ref struct LogTextReader(ReadOnlySpan<char> text)
{
    /// <summary>What is longer goes on in the next line, so that no line takes for ever to be drawn.</summary>
    public const int MaxLength = 4096;

    /// <summary>With more changes of the style in one line, the last one stays.</summary>
    public const int MaxRuns = 1024;

    private const char Escape = '\u001B';
    private const char Bell = '\u0007';

    // The end of a string, as one character.
    private const char Terminator = '\u009C';
    private const int TabSize = 8;

    // Behind the last number of a sequence.
    private const char End = '\0';

    // All control characters, and the two of Unicode that break a line.
    private static readonly SearchValues<char> s_special = SearchValues.Create(CreateSpecial());
    private static readonly SearchValues<char> s_ends = SearchValues.Create("\n\r\u0085\u2028\u2029");
    private static readonly SearchValues<char> s_terminators = SearchValues.Create([Escape, Terminator, '\n', '\r', '\u0085', '\u2028', '\u2029']);

    private readonly ReadOnlySpan<char> _text = text;
    private int _position;
    private LogStyle _style;

    // Where the next end of a string is, behind which there can be no other one before it. So many strings without an end do not look for it again and again.
    private (int End, int Length) _next;
    private int _nextBell;

    /// <summary>Gets whether a line has something that only this reader understands.</summary>
    public static bool IsSpecial(ReadOnlySpan<char> text) => text.Length > MaxLength || text.ContainsAny(s_special);

    /// <summary>Reads a line. There is always a first one, and a line break at the end of the text begins no other one.</summary>
    /// <param name="line">Gets the text of the line, at most as much as there is room for. The rest is the next line.</param>
    /// <param name="runs">Gets the styles.</param>
    /// <param name="length">The length of the line.</param>
    /// <param name="runCount">The number of styles.</param>
    /// <returns>Whether there is another line.</returns>
    public bool Read(scoped Span<char> line, scoped Span<LogRun> runs, out int length, out int runCount)
    {
        (length, runCount) = (0, 0);
        while (_position < _text.Length)
        {
            var rest = _text[_position..];
            var count = rest.IndexOfAny(s_special);
            count = count < 0 ? rest.Length : count;
            if (count > 0)
            {
                var room = line.Length - length;
                if (count > room)
                {
                    // Both halves of a character stay together.
                    count = room > 0 && char.IsSurrogatePair(rest[room - 1], rest[room]) ? room - 1 : room;
                }

                if (count == 0)
                {
                    return true;
                }

                BeginRun(runs, length, ref runCount);
                rest[..count].CopyTo(line[length..]);
                (length, _position) = (length + count, _position + count);
                continue;
            }

            var special = rest[0];
            if (s_ends.Contains(special))
            {
                SkipLineBreak(special);
                return _position < _text.Length;
            }

            if (special == '\t')
            {
                if (length == line.Length)
                {
                    return true;
                }

                BeginRun(runs, length, ref runCount);
                var spaces = Math.Min(TabSize - (length % TabSize), line.Length - length);
                line.Slice(length, spaces).Fill(' ');
                length += spaces;
            }

            _position++;
            switch (special)
            {
                case Escape:
                    ReadEscape();
                    break;
                case '\u009B':
                    ReadControl();
                    break;
                case '\u009D':
                    SkipString(endsWithBell: true);
                    break;
                case '\u0090' or '\u0098' or '\u009E' or '\u009F':
                    SkipString(endsWithBell: false);
                    break;
            }
        }

        return false;
    }

    private readonly void BeginRun(Span<LogRun> runs, int length, ref int count)
    {
        var last = count > 0 ? runs[count - 1].Style : default;
        if (_style != last && count < runs.Length)
        {
            runs[count++] = new LogRun((ushort)length, _style);
        }
    }

    /// <summary>Goes on after a line break. Some programs write several carriage returns before one, and a single one begins a line that a terminal would write over.</summary>
    private void SkipLineBreak(char first)
    {
        _position++;
        if (first != '\r')
        {
            return;
        }

        while (_position < _text.Length && _text[_position] == '\r')
        {
            _position++;
        }

        if (_position < _text.Length && _text[_position] == '\n')
        {
            _position++;
        }
    }

    /// <summary>Reads what is behind an escape character.</summary>
    private void ReadEscape()
    {
        while (_position < _text.Length && _text[_position] is >= ' ' and <= '/')
        {
            _position++;
        }

        if (_position == _text.Length || _text[_position] is < '0' or > '~')
        {
            // It is no sequence. What comes there is read as if there was no escape character.
            return;
        }

        var kind = _text[_position++];
        if (_text[_position - 2] != Escape)
        {
            return;
        }

        switch (kind)
        {
            case '[':
                ReadControl();
                break;
            case ']':
                SkipString(endsWithBell: true);
                break;
            case 'P' or 'X' or '^' or '_':
                SkipString(endsWithBell: false);
                break;
            case 'O' when _position < _text.Length && _text[_position] is >= '@' and <= '~':
                _position++;
                break;
        }
    }

    /// <summary>Reads a control sequence, such as <c>31m</c>. Without an end, what does not belong to it is text.</summary>
    private void ReadControl()
    {
        var start = _position;
        while (_position < _text.Length && _text[_position] is >= '0' and <= '?')
        {
            _position++;
        }

        var parameters = _text[start.._position];
        while (_position < _text.Length && _text[_position] is >= ' ' and <= '/')
        {
            _position++;
        }

        if (_position == _text.Length || _text[_position] is < '@' or > '~')
        {
            return;
        }

        var hasOnlyParameters = _position == start + parameters.Length;
        if (_text[_position++] == 'm' && hasOnlyParameters && !parameters.ContainsAnyInRange('<', '?'))
        {
            SetStyle(parameters);
        }
    }

    /// <summary>Leaves out a string for the terminal, such as a title or an address. Without an end in its line only its start is left out.</summary>
    private void SkipString(bool endsWithBell)
    {
        if (_next.End < _position)
        {
            _next = FindTerminator(_position);
        }

        var (end, length) = _next;
        if (endsWithBell)
        {
            if (_nextBell < _position)
            {
                var bell = _text[_position..].IndexOf(Bell);
                _nextBell = bell < 0 ? int.MaxValue : _position + bell;
            }

            if (_nextBell < end)
            {
                (end, length) = (_nextBell, 1);
            }
        }

        if (length > 0)
        {
            _position = end + length;
        }
    }

    /// <summary>Finds the end of a string, or the end of the line, which has the length 0.</summary>
    private readonly (int End, int Length) FindTerminator(int position)
    {
        while (true)
        {
            var next = _text[position..].IndexOfAny(s_terminators);
            if (next < 0)
            {
                return (_text.Length, 0);
            }

            position += next;
            if (_text[position] != Escape)
            {
                return (position, _text[position] == Terminator ? 1 : 0);
            }

            if (position + 1 < _text.Length && _text[position + 1] == '\\')
            {
                return (position, 2);
            }

            position++;
        }
    }

    private void SetStyle(ReadOnlySpan<char> parameters)
    {
        var (ink, ground, marks) = _style;
        char separator;
        do
        {
            // Numbers belong together with a colon, and in older programs with a semicolon.
            var number = ReadNumber(ref parameters, out separator);
            switch (number)
            {
                case 0:
                    (ink, ground, marks) = default(LogStyle);
                    break;
                case 1:
                    marks |= LogMarks.Bold;
                    break;
                case 2:
                    marks |= LogMarks.Faint;
                    break;
                case 4 when separator == ':':
                    marks = ReadNumber(ref parameters, out separator) == 0 ? marks & ~LogMarks.Underline : marks | LogMarks.Underline;
                    break;
                case 4 or 21:
                    marks |= LogMarks.Underline;
                    break;
                case 7:
                    marks |= LogMarks.Inverse;
                    break;
                case 9:
                    marks |= LogMarks.Strikethrough;
                    break;
                case 22:
                    marks &= ~(LogMarks.Bold | LogMarks.Faint);
                    break;
                case 24:
                    marks &= ~LogMarks.Underline;
                    break;
                case 27:
                    marks &= ~LogMarks.Inverse;
                    break;
                case 29:
                    marks &= ~LogMarks.Strikethrough;
                    break;
                case >= 30 and <= 37:
                    ink = LogStyle.FromIndex(number - 30);
                    break;
                case 38:
                    ink = ReadColor(ref parameters, ref separator) ?? ink;
                    break;
                case 39:
                    ink = 0;
                    break;
                case >= 40 and <= 47:
                    ground = LogStyle.FromIndex(number - 40);
                    break;
                case 48:
                    ground = ReadColor(ref parameters, ref separator) ?? ground;
                    break;
                case 49:
                    ground = 0;
                    break;
                case 58:
                    // The color of the line below the letters.
                    _ = ReadColor(ref parameters, ref separator);
                    break;
                case >= 90 and <= 97:
                    ink = LogStyle.FromIndex(number - 90 + 8);
                    break;
                case >= 100 and <= 107:
                    ground = LogStyle.FromIndex(number - 100 + 8);
                    break;
            }

            while (separator == ':')
            {
                _ = ReadNumber(ref parameters, out separator);
            }
        }
        while (separator != End);

        _style = new LogStyle(ink, ground, marks);
    }

    /// <summary>Reads a color behind 38 or 48: <c>5;n</c>, <c>2;r;g;b</c>, or with colons, where the number of a color space can be before the three.</summary>
    private static uint? ReadColor(ref ReadOnlySpan<char> parameters, ref char separator)
    {
        // A color with colons ends with its last colon.
        var isTogether = separator == ':';
        switch (ReadPart(ref parameters, ref separator))
        {
            case 5:
                return ReadPart(ref parameters, ref separator) is >= 0 and <= 255 and var index ? LogStyle.FromIndex(index) : null;
            case 2:
                var (red, green, blue) = (ReadPart(ref parameters, ref separator), ReadPart(ref parameters, ref separator), ReadPart(ref parameters, ref separator));
                if (isTogether && separator == ':')
                {
                    (red, green, blue) = (green, blue, ReadPart(ref parameters, ref separator));
                }

                return red is >= 0 and <= 255 && green is >= 0 and <= 255 && blue is >= 0 and <= 255 ? LogStyle.FromRgb(red, green, blue) : null;
            default:
                return null;
        }

        int ReadPart(ref ReadOnlySpan<char> parameters, ref char separator)
            => separator == End || (isTogether && separator != ':') ? -1 : ReadNumber(ref parameters, out separator);
    }

    /// <summary>Reads a number and what separates it from the next one. Without a digit it is 0.</summary>
    private static int ReadNumber(ref ReadOnlySpan<char> parameters, out char separator)
    {
        const int Max = 100_000;
        var (number, i) = (0, 0);
        for (; i < parameters.Length && char.IsAsciiDigit(parameters[i]); i++)
        {
            number = Math.Min(Max, (number * 10) + parameters[i] - '0');
        }

        separator = i < parameters.Length ? parameters[i] : End;
        parameters = parameters[Math.Min(i + 1, parameters.Length)..];
        return number;
    }

    private static char[] CreateSpecial()
    {
        var result = new List<char>();
        for (var c = '\0'; c < '\u00A0'; c++)
        {
            if (char.IsControl(c))
            {
                result.Add(c);
            }
        }

        return [.. result, '\u2028', '\u2029'];
    }
}
