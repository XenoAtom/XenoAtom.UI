// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>
/// A text that is used at once and not kept: a string, or an interpolated string that is written into memory which is used again. Numbers are
/// written as in <see cref="CultureInfo.CurrentCulture"/>.
/// </summary>
/// <remarks>
/// A control that calls a <see cref="TextSource"/> reads the <see cref="Characters"/> and then gives the memory back, best with <c>using var text = source();</c>. Without this, each call allocates.
/// </remarks>
[InterpolatedStringHandler]
public ref struct UIText : IDisposable
{
    private const int MinLength = 256;

    private readonly string? _text;

    // Without memory, the text is the string.
    private PooledBuffer<char> _buffer;
    private int _length;

    /// <summary>Starts an interpolated string. The compiler calls it.</summary>
    /// <param name="literalLength">The number of characters outside of the holes.</param>
    /// <param name="formattedCount">The number of holes.</param>
    public UIText(int literalLength, int formattedCount) => _buffer.RentAtLeast(Math.Max(MinLength, literalLength + (formattedCount * 16)));

    /// <summary>Creates a text from a string.</summary>
    /// <param name="text">The string.</param>
    public UIText(string? text) => _text = text;

    /// <summary>Gets the characters. They are valid until <see cref="Dispose"/>.</summary>
    public readonly ReadOnlySpan<char> Characters => _buffer.Length == 0 ? _text : _buffer.Span[.._length];

    /// <summary>Creates a text from a string.</summary>
    /// <param name="text">The string.</param>
    public static implicit operator UIText(string? text) => new(text);

    /// <summary>Adds what is outside of a hole.</summary>
    /// <param name="value">The characters.</param>
    public void AppendLiteral(string value) => AppendFormatted(value.AsSpan());

    /// <summary>Adds characters.</summary>
    /// <param name="value">The characters.</param>
    public void AppendFormatted(scoped ReadOnlySpan<char> value)
    {
        Begin();
        while (!value.TryCopyTo(_buffer.Span[_length..]))
        {
            Grow();
        }

        _length += value.Length;
    }

    /// <summary>Adds a string.</summary>
    /// <param name="value">The string.</param>
    public void AppendFormatted(string? value) => AppendFormatted(value.AsSpan());

    /// <summary>Adds a value.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    public void AppendFormatted<T>(T value) => AppendFormatted(value, format: null);

    /// <summary>Adds a value in a format.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="format">The format, such as <c>F1</c>.</param>
    public void AppendFormatted<T>(T value, string? format)
    {
        Begin();
        if (value is ISpanFormattable)
        {
            int written;
            while (!((ISpanFormattable)value).TryFormat(_buffer.Span[_length..], out written, format, CultureInfo.CurrentCulture))
            {
                Grow();
            }

            _length += written;
        }
        else
        {
            AppendFormatted(value is IFormattable ? ((IFormattable)value).ToString(format, CultureInfo.CurrentCulture) : value?.ToString());
        }
    }

    /// <summary>Adds a value with spaces before or behind it.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="alignment">The smallest number of characters. When it is negative, the spaces come behind the value.</param>
    public void AppendFormatted<T>(T value, int alignment) => AppendFormatted(value, alignment, format: null);

    /// <summary>Adds a value in a format, with spaces before or behind it.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="alignment">The smallest number of characters. When it is negative, the spaces come behind the value.</param>
    /// <param name="format">The format.</param>
    public void AppendFormatted<T>(T value, int alignment, string? format)
    {
        Begin();
        var start = _length;
        AppendFormatted(value, format);
        var spaces = Math.Abs(alignment) - (_length - start);
        if (spaces <= 0)
        {
            return;
        }

        while (_buffer.Length - _length < spaces)
        {
            Grow();
        }

        if (alignment > 0)
        {
            _buffer.Span[start.._length].CopyTo(_buffer.Span[(start + spaces)..]);
            _buffer.Span.Slice(start, spaces).Fill(' ');
        }
        else
        {
            _buffer.Span.Slice(_length, spaces).Fill(' ');
        }

        _length += spaces;
    }

    /// <inheritdoc/>
    public override readonly string ToString() => _buffer.Length == 0 ? _text ?? "" : new string(Characters);

    /// <summary>Gives the memory back. The characters are not valid any more. Who gets the text of a <see cref="TextSource"/> calls it once, and not for a copy.</summary>
    public void Dispose() => _buffer.Dispose();

    /// <summary>Writes a value into words that have a place for it: <c>{0}</c>.</summary>
    internal static UIText Fill<T>(string words, T value, string format)
    {
        const string Place = "{0}";
        var index = words.IndexOf(Place, StringComparison.Ordinal);
        if (index < 0)
        {
            return $"{words}";
        }

        // Not with "?:", which makes a string first.
        var text = new UIText(words.Length, 1);
        text.AppendFormatted(words.AsSpan(0, index));
        text.AppendFormatted(value, format);
        text.AppendFormatted(words.AsSpan(index + Place.Length));
        return text;
    }

    /// <summary>Makes a string of words that have a place for a number: <c>{0}</c>. The number is written as <c>N0</c> in the culture of the user.</summary>
    internal static string FillCount(string words, long count)
    {
        var text = Fill(words, count, "N0");
        try
        {
            return text.ToString();
        }
        finally
        {
            text.Dispose();
        }
    }

    /// <summary>Gets memory for a text that began without it, and begins with its string.</summary>
    private void Begin()
    {
        if (_buffer.Length == 0)
        {
            _buffer.RentAtLeast(Math.Max(MinLength, _text?.Length ?? 0));
            _text.AsSpan().CopyTo(_buffer.Span);
            _length = _text?.Length ?? 0;
        }
    }

    private void Grow() => _buffer.Grow(_buffer.Span[.._length], _buffer.Length * 2);
}
