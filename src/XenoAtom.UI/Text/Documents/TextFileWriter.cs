// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>Makes the bytes of a text, one block after the other.</summary>
internal sealed class TextFileWriter(TextSnapshot snapshot, TextFormat format)
{
    private const int BlockLength = 1 << 14;

    // A character has up to 3 bytes, and there is room for the mark.
    private readonly byte[] _bytes = new byte[(BlockLength * 3) + 3];
    private int _position;
    private bool _isStarted;

    /// <summary>Gets the next bytes. They are valid until the next call. After the last ones there are none.</summary>
    /// <exception cref="InvalidDataException">The encoding does not have a character.</exception>
    public ReadOnlyMemory<byte> Next()
    {
        var count = _isStarted ? 0 : WriteMark();
        _isStarted = true;
        var length = Math.Min(BlockLength, snapshot.Length - _position);
        if (length > 0)
        {
            using var buffer = new PooledBuffer<char>(length);
            snapshot.CopyTo(_position, buffer.Span);
            var bytes = _bytes.AsSpan(count);
            switch (format.Encoding)
            {
                case TextEncoding.Utf8:
                    count += EncodeUtf8(buffer.Span, bytes, isLast: _position + length == snapshot.Length, out length);
                    break;
                case TextEncoding.Latin1:
                    if (buffer.Span.IndexOfAnyExceptInRange('\0', '\u00FF') is >= 0 and var index)
                    {
                        var line = snapshot.GetLineIndex(_position + index) + 1;
                        throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture, $"Latin-1 does not have the character U+{(int)buffer.Span[index]:X4} in line {line}."));
                    }

                    count += Encoding.Latin1.GetBytes(buffer.Span, bytes);
                    break;
                default:
                    var values = MemoryMarshal.Cast<char, short>(buffer.Span);
                    if (format.Encoding == TextEncoding.Utf16BigEndian == BitConverter.IsLittleEndian)
                    {
                        BinaryPrimitives.ReverseEndianness(values, values);
                    }

                    MemoryMarshal.AsBytes(values).CopyTo(bytes);
                    count += length * 2;
                    break;
            }

            _position += length;
        }

        return _bytes.AsMemory(0, count);
    }

    private int WriteMark()
    {
        ReadOnlySpan<byte> mark = !format.HasByteOrderMark ? [] : format.Encoding switch
        {
            TextEncoding.Utf8 => [0xEF, 0xBB, 0xBF],
            TextEncoding.Utf16 => [0xFF, 0xFE],
            TextEncoding.Utf16BigEndian => [0xFE, 0xFF],
            _ => [],
        };
        mark.CopyTo(_bytes);
        return mark.Length;
    }

    private static int EncodeUtf8(ReadOnlySpan<char> text, Span<byte> bytes, bool isLast, out int used)
    {
        var written = 0;
        used = 0;
        while (true)
        {
            var status = Utf8.FromUtf16(text[used..], bytes[written..], out var charsRead, out var bytesWritten, replaceInvalidSequences: false, isFinalBlock: isLast);
            used += charsRead;
            written += bytesWritten;
            if (status != OperationStatus.InvalidData)
            {
                return written;
            }

            // A byte that was no UTF-8 when it was read, or half of a character.
            var character = text[used++];
            if (character is >= (char)(TextFileReader.WrongByte + 0x80) and <= (char)(TextFileReader.WrongByte + 0xFF))
            {
                bytes[written++] = (byte)(character - TextFileReader.WrongByte);
            }
            else
            {
                written += Rune.ReplacementChar.EncodeToUtf8(bytes[written..]);
            }
        }
    }
}
