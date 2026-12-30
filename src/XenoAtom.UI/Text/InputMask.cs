// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>The form of a text with a fixed number of signs, such as a serial number. It puts the signs that somebody writes at their places, with the separators between them.</summary>
internal sealed class InputMask : ITextRule
{
    // A paste can be a whole file. What is behind this many signs of it belongs to no field.
    private const int MaxAdded = 1000;

    private readonly Part[] _parts;
    private readonly int _lastSlot;
    private readonly int _lastNeeded;
    private string? _picture;

    /// <exception cref="ArgumentException">The mask has no place for a sign, or ends with a backslash.</exception>
    public InputMask(string mask)
    {
        ArgumentException.ThrowIfNullOrEmpty(mask);
        var parts = new List<Part>(mask.Length);
        var isUpper = false;
        for (var i = 0; i < mask.Length; i++)
        {
            switch (mask[i])
            {
                case '0' or '9' or 'L' or 'A' or 'H':
                    parts.Add(new Part(mask[i], IsSlot: true, isUpper));
                    break;
                case '>':
                    isUpper = true;
                    break;
                case '\\' when i + 1 == mask.Length:
                    throw new ArgumentException("A backslash needs a sign after it.", nameof(mask));
                case '\\':
                    parts.Add(new Part(mask[++i], IsSlot: false, IsUpper: false));
                    break;
                default:
                    parts.Add(new Part(mask[i], IsSlot: false, IsUpper: false));
                    break;
            }
        }

        _parts = [.. parts];
        _lastSlot = Array.FindLastIndex(_parts, static part => part.IsSlot);
        _lastNeeded = Array.FindLastIndex(_parts, static part => part.IsSlot && !part.IsOptional);
        if (_lastSlot < 0)
        {
            throw new ArgumentException("The mask needs at least one place for a sign: 0, 9, L, A or H.", nameof(mask));
        }
    }

    /// <summary>Gets whether only digits are written.</summary>
    public bool HasOnlyDigits => Array.TrueForAll(_parts, static part => !part.IsSlot || part.Sign is '0' or '9');

    /// <summary>Gets the mask with a line for each sign, for an empty field.</summary>
    public string Picture => _picture ??= string.Create(_parts.Length, _parts, static (picture, parts) =>
    {
        for (var i = 0; i < parts.Length; i++)
        {
            picture[i] = parts[i].IsSlot ? '_' : parts[i].Sign;
        }
    });

    /// <summary>Writes a text in the form of the mask. What does not fit is left out.</summary>
    /// <param name="text">The text, with or without separators.</param>
    /// <param name="keepsSeparators">Whether the separators stay. Otherwise only the signs at their places do.</param>
    public string Format(string text, bool keepsSeparators)
    {
        using var buffer = new PooledBuffer<char>(_parts.Length);
        var writer = new Writer(this, buffer.Span[.._parts.Length], keepsSeparators);
        foreach (var c in text)
        {
            writer.Write(c);
        }

        writer.End();
        return text.AsSpan().SequenceEqual(writer.Text) ? text : writer.Text.ToString();
    }

    /// <summary>Gets whether each sign that is needed is in a text, and none that does not fit.</summary>
    public bool IsComplete(string text)
    {
        using var buffer = new PooledBuffer<char>(_parts.Length);
        var writer = new Writer(this, buffer.Span[.._parts.Length]);
        foreach (var c in text)
        {
            if (writer.Write(c) == Written.No && char.IsLetterOrDigit(c))
            {
                return false;
            }
        }

        return writer.IsComplete;
    }

    /// <summary>Finds the place in the <see cref="Picture"/> from which on something is missing behind a text, or -1 when it is complete.</summary>
    public int FindRest(ReadOnlySpan<char> text)
    {
        using var buffer = new PooledBuffer<char>(_parts.Length);
        var writer = new Writer(this, buffer.Span[.._parts.Length]);
        foreach (var c in text)
        {
            writer.Write(c);
        }

        return writer.IsComplete ? -1 : writer.Next;
    }

    /// <inheritdoc/>
    public int MaxLength => _parts.Length;

    /// <inheritdoc/>
    public bool Change(ReadOnlySpan<char> text, int start, int length, ReadOnlySpan<char> added, Span<char> result, out int resultLength, out int caret)
    {
        var head = text[..start];
        var tail = text[(start + length)..];
        var kept = 0;
        var before = new Writer(this, result);
        for (var i = 0; i < text.Length; i++)
        {
            if (before.Write(text[i]) == Written.Slot && i >= start + length)
            {
                kept++;
            }
        }

        // A sign that would push another one out at the end has no room. Of a longer text, as much is taken as there is room for.
        for (var count = Math.Min(added.Length, MaxAdded); ; count--)
        {
            var writer = new Writer(this, result);
            foreach (var c in head)
            {
                writer.Write(c);
            }

            var hasAdded = false;
            foreach (var c in added[..count])
            {
                hasAdded |= writer.Write(c) != Written.No;
            }

            caret = writer.Length;
            var rest = 0;
            foreach (var c in tail)
            {
                rest += writer.Write(c) == Written.Slot ? 1 : 0;
            }

            if (hasAdded ? rest >= kept : count == 0)
            {
                // The separators alone are no text, except while somebody writes them.
                if (!writer.HasSlots && !hasAdded)
                {
                    (resultLength, caret) = (0, 0);
                    return added.IsEmpty;
                }

                var isAtEnd = hasAdded && caret == writer.Length;
                writer.End();
                resultLength = writer.Length;
                caret = isAtEnd ? resultLength : caret;
                return hasAdded || added.IsEmpty;
            }

            if (count == 0 || !hasAdded)
            {
                (resultLength, caret) = (0, 0);
                return false;
            }
        }
    }

    private static bool TryTake(Part slot, char c, out char sign)
    {
        // The digits of other keyboards are the same numbers.
        var digit = CharUnicodeInfo.GetDecimalDigitValue(c);
        sign = digit >= 0 ? (char)('0' + digit) : slot.IsUpper ? char.ToUpperInvariant(c) : c;
        return slot.Sign switch
        {
            '0' or '9' => digit >= 0,
            'L' => char.IsLetter(c),
            'H' => char.IsAsciiHexDigit(sign),
            _ => digit >= 0 || char.IsLetter(c),
        };
    }

    /// <summary>What has become of a sign.</summary>
    private enum Written
    {
        No,
        Separator,
        Slot,
    }

    private readonly record struct Part(char Sign, bool IsSlot, bool IsUpper)
    {
        public bool IsOptional => IsSlot && Sign == '9';
    }

    /// <summary>Goes through the mask, sign by sign.</summary>
    private ref struct Writer(InputMask mask, Span<char> text, bool keepsSeparators = true)
    {
        private readonly Part[] _parts = mask._parts;
        private readonly Span<char> _text = text;

        // The last part that was a separator in the text too, and how many signs there are since a separator.
        private int _next;
        private int _lastSeparator = -1;
        private int _signs;

        /// <summary>Gets the next part.</summary>
        public readonly int Next => _next;

        public int Length { get; private set; }

        public bool HasSlots { get; private set; }

        public readonly ReadOnlySpan<char> Text => _text[..Length];

        /// <summary>Gets whether no sign is missing that is needed.</summary>
        public readonly bool IsComplete => HasSlots && _next > mask._lastNeeded;

        public Written Write(char c)
        {
            var (weak, other) = (-1, -1);
            var isSeparator = !char.IsLetterOrDigit(c);
            for (var i = _next; i < _parts.Length; i++)
            {
                var part = _parts[i];
                if (part.IsSlot)
                {
                    if (TryTake(part, c, out var sign))
                    {
                        GoTo(i);
                        _text[Length++] = sign;
                        (_next, _signs, HasSlots) = (i + 1, _signs + 1, true);
                        return Written.Slot;
                    }

                    // A separator ends a group early, such as 10. in an address, but it does not leave one out.
                    if (!part.IsOptional || (isSeparator && _signs == 0))
                    {
                        break;
                    }
                }
                else if (char.ToUpperInvariant(part.Sign) == char.ToUpperInvariant(c))
                {
                    // A letter or a digit of the mask, such as the 49 of +49, is meant only after the sign before it. Otherwise it is one of the user.
                    if (isSeparator || (i > 0 && _lastSeparator == i - 1))
                    {
                        return Separate(i);
                    }

                    weak = weak < 0 ? i : weak;
                }
                else if (isSeparator && other < 0 && _signs > 0 && !char.IsLetterOrDigit(part.Sign))
                {
                    other = i;
                }
            }

            // Another separator does the same: a comma for a point.
            return weak >= 0 ? Separate(weak) : other >= 0 ? Separate(other) : Written.No;
        }

        /// <summary>Writes what stands behind the last sign.</summary>
        public void End()
        {
            if (_next > mask._lastSlot)
            {
                GoTo(_parts.Length);
            }
        }

        private Written Separate(int index)
        {
            GoTo(index + 1);
            (_next, _lastSeparator, _signs) = (index + 1, index, 0);
            return Written.Separator;
        }

        /// <summary>Writes the separators up to a part.</summary>
        private void GoTo(int index)
        {
            for (; _next < index; _next++)
            {
                if (!_parts[_next].IsSlot)
                {
                    _signs = 0;
                    if (keepsSeparators)
                    {
                        _text[Length++] = _parts[_next].Sign;
                    }
                }
            }
        }
    }
}
