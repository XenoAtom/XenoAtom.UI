// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;

namespace XenoAtom.UI.Text;

/// <summary>
/// A text that is used at once and not kept: a string, or an interpolated string that is written into memory which is used again. Numbers are
/// written as in <see cref="CultureInfo.CurrentCulture"/>.
/// </summary>
[InterpolatedStringHandler]
public ref struct UIText
{
    private const int MinLength = 256;

    // The buffer of this thread, while no text has it.
    [ThreadStatic]
    private static char[]? t_free;

    private readonly string? _text;
    private char[]? _buffer;
    private int _length;

    /// <summary>Starts an interpolated string. The compiler calls it.</summary>
    /// <param name="literalLength">The number of characters outside of the holes.</param>
    /// <param name="formattedCount">The number of holes.</param>
    public UIText(int literalLength, int formattedCount)
    {
        var length = Math.Max(MinLength, literalLength + (formattedCount * 16));
        _buffer = t_free;
        t_free = null;
        if (_buffer is null || _buffer.Length < length)
        {
            _buffer = new char[length];
        }
    }

    /// <summary>Creates a text from a string.</summary>
    /// <param name="text">The string.</param>
    public UIText(string? text) => _text = text;

    /// <summary>Gets the characters. They are valid until the method that has got the text ends.</summary>
    public readonly ReadOnlySpan<char> Characters => _buffer is null ? _text : _buffer.AsSpan(0, _length);

    /// <summary>Creates a text from a string.</summary>
    /// <param name="text">The string.</param>
    public static implicit operator UIText(string? text) => new(text);

    /// <summary>Adds what is outside of a hole.</summary>
    /// <param name="value">The characters.</param>
    public void AppendLiteral(string value) => AppendFormatted(value.AsSpan());

    /// <summary>Adds characters.</summary>
    /// <param name="value">The characters.</param>
    public void AppendFormatted(ReadOnlySpan<char> value)
    {
        while (!value.TryCopyTo(_buffer.AsSpan(_length)))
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
        if (value is ISpanFormattable)
        {
            int written;
            while (!((ISpanFormattable)value).TryFormat(_buffer.AsSpan(_length), out written, format, CultureInfo.CurrentCulture))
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
        var start = _length;
        AppendFormatted(value, format);
        var spaces = Math.Abs(alignment) - (_length - start);
        if (spaces <= 0)
        {
            return;
        }

        while (_buffer!.Length - _length < spaces)
        {
            Grow();
        }

        if (alignment > 0)
        {
            _buffer.AsSpan(start, _length - start).CopyTo(_buffer.AsSpan(start + spaces));
            _buffer.AsSpan(start, spaces).Fill(' ');
        }
        else
        {
            _buffer.AsSpan(_length, spaces).Fill(' ');
        }

        _length += spaces;
    }

    /// <inheritdoc/>
    public override readonly string ToString() => _buffer is null ? _text ?? "" : new string(_buffer, 0, _length);

    /// <summary>Gives the memory back. The characters are not valid any more.</summary>
    internal void Dispose()
    {
        if (_buffer is not null)
        {
            t_free = _buffer;
            _buffer = null;
        }
    }

    private void Grow() => Array.Resize(ref _buffer, _buffer!.Length * 2);
}
