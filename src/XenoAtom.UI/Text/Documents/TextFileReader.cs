// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>Reads the bytes of a text in blocks, and makes pieces of them.</summary>
internal sealed class TextFileReader(Stream stream, TextEncoding? encoding)
{
    /// <summary>What stands for a byte that is no UTF-8, together with the byte.</summary>
    internal const char WrongByte = '\uDC00';

    private const int BlockLength = TextChunk.MaxLength;

    private readonly byte[] _bytes = new byte[BlockLength];
    private readonly bool _isGiven = encoding is not null;

    // The bytes at the end of the last block that begin a character.
    private int _kept;
    private bool _isStarted;
    private bool _hasLineBreak;

    // Without a value, only ASCII has come until now.
    private TextEncoding? _encoding = encoding;
    private long _length;

    /// <summary>Gets how the text is written, as far as it is known.</summary>
    public TextFormat Format { get; private set; }

    /// <summary>Gets how many bytes were read.</summary>
    public long ReadBytes { get; private set; }

    /// <summary>Reads the next block.</summary>
    /// <param name="pieces">What gets the pieces.</param>
    /// <param name="cancellationToken">Ends the reading.</param>
    /// <returns><see langword="false"/> after the last one.</returns>
    /// <exception cref="InvalidDataException">The bytes are no text, or too many.</exception>
    public async ValueTask<bool> ReadAsync(List<TextEntry> pieces, CancellationToken cancellationToken)
    {
        var count = await stream.ReadAtLeastAsync(_bytes.AsMemory(_kept), _bytes.Length - _kept, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        var length = _kept + count;
        var isLast = length < _bytes.Length;
        ReadBytes += count;
        Decode(length, isLast, pieces);
        return !isLast;
    }

    private void Decode(int length, bool isLast, List<TextEntry> pieces)
    {
        ReadOnlySpan<byte> bytes = _bytes.AsSpan(0, length);
        var isFirst = !_isStarted;
        if (isFirst)
        {
            _isStarted = true;
            var (found, markLength) = FindMark(bytes);
            if (markLength > 0 && (_encoding is null || _encoding == found))
            {
                _encoding = found;
                Format = Format with { HasByteOrderMark = true };
                bytes = bytes[markLength..];
            }
        }

        if (_encoding is null && bytes.ContainsAnyExceptInRange((byte)0, (byte)127))
        {
            _encoding = IsUtf8(bytes, isLast) ? TextEncoding.Utf8 : TextEncoding.Latin1;
        }

        var hasOnlyAscii = _encoding is null || (_encoding == TextEncoding.Utf8 && !bytes.ContainsAnyExceptInRange((byte)0, (byte)127));
        var used = bytes.Length;
        TextChunk chunk;

        // A \r at the end waits for the next block, which can begin with its \n.
        if (hasOnlyAscii || _encoding == TextEncoding.Latin1)
        {
            used -= !isLast && bytes is [.., (byte)'\r'] ? 1 : 0;
            chunk = new TextChunk(bytes[..used].ToArray());
        }
        else
        {
            using var characters = new PooledBuffer<char>(BlockLength);
            var written = _encoding == TextEncoding.Utf8 ? DecodeUtf8(bytes, isLast, characters.Span, out used) : DecodeUtf16(bytes, isLast, characters.Span, out used);
            if (!isLast && written > 0 && characters.Span[written - 1] == '\r')
            {
                written--;
                used -= _encoding == TextEncoding.Utf8 ? 1 : 2;
            }

            chunk = TextChunk.Create(characters.Span[..written]);
        }

        Format = Format with { Encoding = _encoding ?? TextEncoding.Utf8 };
        var rest = bytes[used..];
        rest.CopyTo(_bytes);
        _kept = rest.Length;
        if (chunk.Length == 0)
        {
            return;
        }

        if (isFirst && !_isGiven && chunk.Contains('\0'))
        {
            throw new InvalidDataException("The file is not a text.");
        }

        _length += chunk.Length;
        if (_length > int.MaxValue)
        {
            throw new InvalidDataException("The text has more than 2,147,483,647 characters.");
        }

        var piece = chunk.GetEntry(0, chunk.Length);
        pieces.Add(piece);
        if (!_hasLineBreak && piece.Breaks > 0)
        {
            _hasLineBreak = true;
            Format = Format with { LineBreak = chunk.FindUsualLineBreak() };
        }
    }

    private static (TextEncoding Encoding, int Length) FindMark(ReadOnlySpan<byte> bytes)
        => bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => (TextEncoding.Utf8, 3),
            [0xFF, 0xFE, ..] => (TextEncoding.Utf16, 2),
            [0xFE, 0xFF, ..] => (TextEncoding.Utf16BigEndian, 2),
            _ => default,
        };

    /// <summary>Gets whether most of the characters beyond ASCII are UTF-8. A text in Latin-1 has hardly any that look so.</summary>
    private static bool IsUtf8(ReadOnlySpan<byte> bytes, bool isLast)
    {
        var (right, wrong) = (0, 0);
        while (bytes.IndexOfAnyExceptInRange((byte)0, (byte)127) is >= 0 and var index)
        {
            bytes = bytes[index..];
            var status = Rune.DecodeFromUtf8(bytes, out _, out var length);
            if (status == OperationStatus.NeedMoreData && !isLast)
            {
                // The rest of it comes with the next block.
                right++;
                break;
            }

            right += status == OperationStatus.Done ? 1 : 0;
            wrong += status == OperationStatus.Done ? 0 : 1;
            bytes = bytes[length..];
        }

        return right > wrong;
    }

    private static int DecodeUtf8(ReadOnlySpan<byte> bytes, bool isLast, Span<char> characters, out int used)
    {
        var (read, written) = (0, 0);
        while (true)
        {
            var status = Utf8.ToUtf16(bytes[read..], characters[written..], out var bytesRead, out var charsWritten, replaceInvalidSequences: false, isFinalBlock: isLast);
            read += bytesRead;
            written += charsWritten;
            if (status != OperationStatus.InvalidData)
            {
                used = read;
                return written;
            }

            characters[written++] = (char)(WrongByte + bytes[read++]);
        }
    }

    private static int DecodeUtf16(ReadOnlySpan<byte> bytes, bool isLast, Span<char> characters, bool isBigEndian, out int used)
    {
        used = bytes.Length & ~1;
        if (isLast && used < bytes.Length)
        {
            throw new InvalidDataException("The file ends in the middle of a character.");
        }

        var values = MemoryMarshal.Cast<char, short>(characters[..(used / 2)]);
        bytes[..used].CopyTo(MemoryMarshal.AsBytes(values));
        if (isBigEndian == BitConverter.IsLittleEndian)
        {
            BinaryPrimitives.ReverseEndianness(values, values);
        }

        return values.Length;
    }

    private int DecodeUtf16(ReadOnlySpan<byte> bytes, bool isLast, Span<char> characters, out int used)
        => DecodeUtf16(bytes, isLast, characters, _encoding == TextEncoding.Utf16BigEndian, out used);
}
