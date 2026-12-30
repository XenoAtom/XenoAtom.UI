// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Numerics;

namespace XenoAtom.UI.Text;

/// <summary>
/// Reads a number that a person has written, or what they want to have calculated, such as <c>1024/3</c>. Nothing here fails or goes on without an end, whatever the text is.
/// </summary>
/// <remarks>
/// A formula has the four operations and parentheses, and counts with the 28 digits of a <see cref="decimal"/>. So 0.1+0.2 is 0.3.
/// </remarks>
internal ref struct NumberReader
{
    // More digits than any number of .NET has in a usual text.
    private const int MaxLength = 128;
    private const int MaxGroups = 32;
    private const int MaxDepth = 32;

    private readonly ReadOnlySpan<char> _text;
    private readonly NumberFormatInfo _format;
    private int _position;
    private int _depth;
    private bool _hasOperator;

    private NumberReader(ReadOnlySpan<char> text, NumberFormatInfo format)
    {
        _text = text;
        _format = format;
    }

    /// <summary>Reads a number.</summary>
    /// <typeparam name="T">The type of the number.</typeparam>
    /// <param name="text">The text.</param>
    /// <param name="unit">A unit that can be at the end of it, or <see langword="null"/>.</param>
    /// <param name="culture">How numbers are written.</param>
    /// <param name="value">The number. For a type without decimals, the result of a formula is rounded.</param>
    /// <returns>Whether the text is a number that the type can have.</returns>
    public static bool TryRead<T>(ReadOnlySpan<char> text, string? unit, CultureInfo culture, out T value) where T : struct, INumber<T>
    {
        text = text.Trim();
        if (!string.IsNullOrEmpty(unit) && text.EndsWith(unit, StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^unit.Length];
        }

        var format = culture.NumberFormat;
        if (new NumberReader(text, format).TryReadOne(out value))
        {
            return true;
        }

        var reader = new NumberReader(text, format);
        try
        {
            if (reader.TryReadSum(out var result) && reader.IsAtEnd() && reader._hasOperator)
            {
                value = T.CreateChecked(T.IsInteger(T.One / (T.One + T.One)) ? Math.Round(result, MidpointRounding.AwayFromZero) : result);
                return T.IsFinite(value);
            }
        }
        catch (OverflowException)
        {
            // The number is larger than the type, or something on the way is larger than a decimal.
        }

        value = default;
        return false;
    }

    /// <summary>Reads a text that is only one number, with all the digits that the type has.</summary>
    private bool TryReadOne<T>(out T value) where T : struct, INumber<T>
    {
        Span<char> digits = stackalloc char[MaxLength + 1];
        digits[0] = '-';
        var isNegative = false;
        while (TryReadSign(out var isMinus))
        {
            isNegative ^= isMinus;
        }

        value = default;
        return TryReadDigits(digits[1..], out var length) && IsAtEnd()
            && T.TryParse(isNegative ? digits[..(length + 1)] : digits.Slice(1, length), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && T.IsFinite(value);
    }

    private bool TryReadSum(out decimal value)
    {
        if (!TryReadProduct(out value))
        {
            return false;
        }

        while (TryReadSign(out var isMinus))
        {
            _hasOperator = true;
            if (!TryReadProduct(out var other))
            {
                return false;
            }

            value = isMinus ? value - other : value + other;
        }

        return true;
    }

    private bool TryReadProduct(out decimal value)
    {
        if (!TryReadPart(out value))
        {
            return false;
        }

        while (true)
        {
            var isQuotient = TryReadAny("/\u00F7");
            if (!isQuotient && !TryReadAny("*\u00D7"))
            {
                return true;
            }

            _hasOperator = true;
            if (!TryReadPart(out var other) || (isQuotient && other == 0))
            {
                return false;
            }

            value = isQuotient ? value / other : value * other;
        }
    }

    /// <summary>Reads a number, or what is in parentheses, with the signs before it.</summary>
    private bool TryReadPart(out decimal value)
    {
        var isNegative = false;
        while (TryReadSign(out var isMinus))
        {
            isNegative ^= isMinus;
        }

        if (TryReadAny("("))
        {
            _hasOperator = true;
            value = 0;
            if (_depth == MaxDepth)
            {
                return false;
            }

            _depth++;
            if (!TryReadSum(out value) || !TryReadAny(")"))
            {
                return false;
            }

            _depth--;
        }
        else if (!TryReadDecimal(out value))
        {
            return false;
        }

        value = isNegative ? -value : value;
        return true;
    }

    private bool TryReadDecimal(out decimal value)
    {
        Span<char> digits = stackalloc char[MaxLength];
        value = 0;
        return TryReadDigits(digits, out var length) && decimal.TryParse(digits[..length], NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private bool TryReadSign(out bool isMinus)
    {
        isMinus = TryReadAny("-\u2212");
        return isMinus || TryReadAny("+");
    }

    /// <summary>Goes over one of some signs, and the space before it.</summary>
    private bool TryReadAny(string signs)
    {
        SkipSpace();
        if (_position < _text.Length && signs.Contains(_text[_position]))
        {
            _position++;
            return true;
        }

        return false;
    }

    private bool IsAtEnd()
    {
        SkipSpace();
        return _position == _text.Length;
    }

    private void SkipSpace()
    {
        while (_position < _text.Length && (char.IsWhiteSpace(_text[_position]) || IsDirectionMark(_text[_position])))
        {
            _position++;
        }
    }

    private void SkipDirectionMarks()
    {
        while (_position < _text.Length && IsDirectionMark(_text[_position]))
        {
            _position++;
        }
    }

    // The sign of some cultures, such as Arabic, has them around it.
    private static bool IsDirectionMark(char character) => character is '\u200E' or '\u200F' or '\u061C';

    /// <summary>
    /// Reads the digits of a number, and writes them as .NET does everywhere: without groups, and with a point. A group has to be a whole one. Otherwise somebody who writes 1,5
    /// in an English text gets 15.
    /// </summary>
    private bool TryReadDigits(scoped Span<char> digits, out int length)
    {
        SkipSpace();
        length = 0;
        Span<int> groups = stackalloc int[MaxGroups];
        var (groupCount, count, whole) = (0, 0, -1);
        for (; _position < _text.Length; _position++)
        {
            var character = _text[_position];
            if (char.IsAsciiDigit(character))
            {
                count++;
            }
            else if (whole < 0 && IsDecimalSeparator(character) && !IsBeforeDecimalSeparator(character))
            {
                (whole, character) = (count, '.');
            }
            else if (whole < 0 && count > 0 && IsGroupSeparator(character) && _position + 1 < _text.Length && char.IsAsciiDigit(_text[_position + 1]))
            {
                if (groupCount == MaxGroups)
                {
                    return false;
                }

                groups[groupCount++] = count;
                continue;
            }
            else
            {
                break;
            }

            if (length == digits.Length)
            {
                return false;
            }

            digits[length++] = character;
        }

        return count > 0 && AreGroups(groups[..groupCount], whole < 0 ? count : whole) && TryReadExponent(digits, ref length);
    }

    private bool TryReadExponent(scoped Span<char> digits, ref int length)
    {
        if (_position == _text.Length || _text[_position] is not ('e' or 'E'))
        {
            return true;
        }

        // Without a space: 1e + 2 is no number.
        _position++;
        SkipDirectionMarks();
        var isNegative = _position < _text.Length && _text[_position] is '-' or '\u2212';
        if (isNegative || (_position < _text.Length && _text[_position] == '+'))
        {
            _position++;
        }

        SkipDirectionMarks();
        var start = _position;
        while (_position < _text.Length && char.IsAsciiDigit(_text[_position]))
        {
            _position++;
        }

        var exponent = _text[start.._position];
        if (exponent.IsEmpty || exponent.Length + 2 > digits.Length - length)
        {
            return false;
        }

        digits[length++] = 'E';
        digits[length++] = isNegative ? '-' : '+';
        exponent.CopyTo(digits[length..]);
        length += exponent.Length;
        return true;
    }

    /// <summary>Gets whether the separators of groups are where the culture has them.</summary>
    /// <param name="groups">How many digits are before each separator.</param>
    /// <param name="count">How many digits there are.</param>
    private readonly bool AreGroups(scoped ReadOnlySpan<int> groups, int count)
    {
        if (groups.IsEmpty)
        {
            return true;
        }

        var sizes = _format.NumberGroupSizes;
        var end = count;
        for (var i = 0; i < groups.Length; i++)
        {
            // The last size is for all others, and 0 says that there are no more.
            var size = sizes.Length == 0 ? 0 : sizes[Math.Min(i, sizes.Length - 1)];
            var start = groups[^(i + 1)];
            if (size == 0 || end - start != size)
            {
                return false;
            }

            end = start;
        }

        var first = sizes[Math.Min(groups.Length, sizes.Length - 1)];
        return first == 0 || end <= first;
    }

    private readonly bool IsDecimalSeparator(char character)
        => _format.NumberDecimalSeparator is [var separator] && character == separator

            // The keys for numbers have a point on many keyboards, also where a comma is written.
            || (character == '.' && !IsGroupSeparator('.'));

    private readonly bool IsGroupSeparator(char character)
        => _format.NumberGroupSeparator is [var separator]
            && (character == separator || (IsSpace(character) && IsSpace(separator)) || (character == '\'' && separator == '\u2019'));

    /// <summary>Gets whether the separator here is one of groups in a culture that has the same for decimals: another one is after the next digits.</summary>
    private readonly bool IsBeforeDecimalSeparator(char character)
    {
        if (!IsGroupSeparator(character))
        {
            return false;
        }

        var next = _position + 1;
        while (next < _text.Length && char.IsAsciiDigit(_text[next]))
        {
            next++;
        }

        return next < _text.Length && IsDecimalSeparator(_text[next]);
    }

    // The groups of French have a narrow space that no keyboard writes.
    private static bool IsSpace(char character) => character is ' ' or '\u00A0' or '\u202F';
}
