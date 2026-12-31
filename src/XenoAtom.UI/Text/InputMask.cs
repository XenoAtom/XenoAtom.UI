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
    /// <param name="hasSeparators">Whether the text has the separators. Otherwise a digit at its start is one of the user, also when the mask begins with the same.</param>
    public string Format(string text, bool keepsSeparators, bool hasSeparators = true)
    {
        using var buffer = new PooledBuffer<char>(_parts.Length);
        var writer = new Writer(this, buffer.Span[.._parts.Length], keepsSeparators, hasSeparators);
        foreach (var c in text)
        {
            writer.Write(c);
        }

        writer.End();
        return text.AsSpan().SequenceEqual(writer.Text) ? text : writer.Text.ToString();
    }

    /// <summary>Gets whether each sign that is needed is in a text, and none that does not fit.</summary>
    /// <param name="text">The text.</param>
    /// <param name="hasSeparators">Whether it has the separators, as for <see cref="Format"/>.</param>
    public bool IsComplete(string text, bool hasSeparators = true)
    {
        using var buffer = new PooledBuffer<char>(_parts.Length);
        var writer = new Writer(this, buffer.Span[.._parts.Length], hasSeparators: hasSeparators);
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
    public bool Change(ReadOnlySpan<char> text, int start, int length, ReadOnlySpan<char> added, int limit, Span<char> result, out int resultLength, out int caret)
    {
        var head = text[..start];
        var tail = text[(start + length)..];
        var kept = 0;
        var before = new Writer(this, result);
        using var signs = new PooledBuffer<(Written Kind, bool IsNeeded)>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            // A separator before the end of its group tells two numbers apart, such as the points of 1.2.3.4.
            var written = before.Write(text[i]);
            var isNeeded = written == Written.Slot || (written == Written.Separator && before.IsEarly);
            signs.Span[i] = (written, isNeeded);
            kept += isNeeded && i >= start + length ? 1 : 0;
        }

        // A sign that would push another one out at the end has no room, and one does not go when the others have no place without it. Of a longer text, as much is taken as there is room for.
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
            var (rest, hasSlots) = (0, false);
            for (var i = 0; i < tail.Length; i++)
            {
                // A letter or a digit of the mask never becomes one of the user, and one of the user none of the mask.
                var (kind, isNeeded) = signs.Span[start + length + i];
                var isBetween = writer.HasSigns;
                var written = writer.Write(tail[i], kind);
                hasSlots |= written == Written.Slot;
                rest += isNeeded && (written != Written.No || !(isBetween || char.IsLetterOrDigit(tail[i]))) ? 1 : 0;
            }

            if (rest >= kept && (hasAdded || added.IsEmpty))
            {
                // The separators alone are no text, except while somebody writes them.
                if (!writer.HasSlots && !hasAdded)
                {
                    (resultLength, caret) = (0, 0);
                    return added.IsEmpty;
                }

                if (!hasAdded && !hasSlots)
                {
                    // A separator goes with the sign that has brought it.
                    writer.Trim();
                    caret = Math.Min(caret, writer.Length);
                }

                var isAtEnd = hasAdded && caret == writer.Length;
                writer.End();
                resultLength = writer.Length;
                caret = isAtEnd ? resultLength : caret;
                if (resultLength <= limit)
                {
                    return true;
                }
            }

            if (!hasAdded)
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
    private ref struct Writer(InputMask mask, Span<char> text, bool keepsSeparators = true, bool hasSeparators = true)
    {
        private readonly Part[] _parts = mask._parts;
        private readonly Span<char> _text = text;

        // The last part that was a separator in the text too, and how many signs there are since a separator. The start of a text with separators counts as one before the first part.
        private int _next;
        private int _lastSeparator = hasSeparators ? -1 : -2;
        private int _signs;

        // The length without the separators behind the last sign.
        private int _length;

        /// <summary>Gets the next part.</summary>
        public readonly int Next => _next;

        public int Length { get; private set; }

        public bool HasSlots { get; private set; }

        /// <summary>Gets whether there are signs since the last separator.</summary>
        public readonly bool HasSigns => _signs > 0;

        /// <summary>Gets whether the last separator has ended a group that has room for more signs.</summary>
        public bool IsEarly { get; private set; }

        public readonly ReadOnlySpan<char> Text => _text[..Length];

        /// <summary>Gets whether no sign is missing that is needed.</summary>
        public readonly bool IsComplete => HasSlots && _next > mask._lastNeeded;

        /// <summary>Writes a sign where the mask has a place for it.</summary>
        /// <param name="c">The sign.</param>
        /// <param name="kind">What it can become, or <see cref="Written.No"/> for both.</param>
        public Written Write(char c, Written kind = Written.No)
        {
            var (weak, other) = (-1, -1);
            var isSeparator = !char.IsLetterOrDigit(c);
            for (var i = _next; i < _parts.Length; i++)
            {
                var part = _parts[i];
                if (part.IsSlot)
                {
                    if (kind != Written.Separator && TryTake(part, c, out var sign))
                    {
                        GoTo(i);
                        _text[Length++] = sign;
                        (_next, _signs, HasSlots, IsEarly, _length) = (i + 1, _signs + 1, true, false, Length);
                        return Written.Slot;
                    }

                    // A separator ends a group early, such as 10. in an address, but it does not leave one out.
                    if (!part.IsOptional || (isSeparator && _signs == 0))
                    {
                        break;
                    }
                }
                else if (kind != Written.Slot && char.ToUpperInvariant(part.Sign) == char.ToUpperInvariant(c))
                {
                    // A letter or a digit of the mask, such as the 49 of +49, is meant only at the start or after the sign before it. Otherwise it is one of the user.
                    if (isSeparator || _lastSeparator == i - 1)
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

        /// <summary>Takes the separators behind the last sign away, except when they have ended a group early: then the next sign would belong to it.</summary>
        public void Trim()
        {
            if (!IsEarly && _next <= mask._lastSlot)
            {
                Length = _length;
            }
        }

        private Written Separate(int index)
        {
            for (var i = _next; i < index; i++)
            {
                IsEarly |= _parts[i].IsSlot;
            }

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
