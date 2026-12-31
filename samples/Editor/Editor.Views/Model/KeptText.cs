// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using XenoAtom.UI;
using XenoAtom.UI.Text;

namespace Editor.Model;

/// <summary>A text that nobody has saved, as it is kept for the next start.</summary>
/// <param name="Id">What no other text has.</param>
/// <param name="Path">The path of its file, or <see langword="null"/> for a new text.</param>
/// <param name="Name">The name that the user reads.</param>
/// <param name="Stamp">The file that the changes belong to, or <see langword="null"/>.</param>
/// <param name="Format">How the text is written in its file.</param>
/// <param name="Text">The text.</param>
public sealed record KeptText(string Id, string? Path, string Name, FileStamp? Stamp, TextFormat Format, TextSnapshot Text)
{
    private const int BlockLength = 32 * 1024;
    private const int LongestHead = 1024 * 1024;

    private static ReadOnlySpan<byte> Mark => "XEDITOR1"u8;

    /// <summary>Writes it: a mark, the head as JSON, the characters in blocks, and a checksum of all.</summary>
    /// <remarks>The characters are those in memory, one byte for each where that is enough. So one that the encoding of the file does not have is kept too.</remarks>
    /// <param name="stream">Where to.</param>
    public void Write(Stream stream)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(Mark);
        var head = JsonSerializer.SerializeToUtf8Bytes(new Head(Id, Path, Name, Stamp?.Length, Stamp?.LastWriteTime, Format.Encoding, Format.HasByteOrderMark, Format.LineBreak, Text.Length), KeptTextContext.Default.Head);
        AddNumber(head.Length);
        Add(head);

        var characters = ArrayPool<char>.Shared.Rent(BlockLength);
        var bytes = ArrayPool<byte>.Shared.Rent(BlockLength * 2);
        try
        {
            for (var start = 0; start < Text.Length; start += BlockLength)
            {
                var block = characters.AsSpan(0, Math.Min(BlockLength, Text.Length - start));
                Text.CopyTo(start, block);
                var isNarrow = !block.ContainsAnyExceptInRange('\0', '\u00FF');
                AddNumber(isNarrow ? 1 : 2);
                if (isNarrow)
                {
                    Encoding.Latin1.GetBytes(block, bytes);
                    Add(bytes.AsSpan(0, block.Length));
                }
                else
                {
                    for (var i = 0; i < block.Length; i++)
                    {
                        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), block[i]);
                    }

                    Add(bytes.AsSpan(0, block.Length * 2));
                }
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(characters);
            ArrayPool<byte>.Shared.Return(bytes);
        }

        stream.Write(hash.GetHashAndReset());

        void AddNumber(int value)
        {
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(number, value);
            Add(number);
        }

        void Add(ReadOnlySpan<byte> part)
        {
            hash.AppendData(part);
            stream.Write(part);
        }
    }

    /// <summary>Reads what <see cref="Write"/> has written.</summary>
    /// <param name="stream">Where from.</param>
    /// <exception cref="InvalidDataException">It is not whole.</exception>
    public static KeptText Read(Stream stream)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        try
        {
            if (!Take(Mark.Length).AsSpan().SequenceEqual(Mark))
            {
                throw new InvalidDataException("It is not a kept text.");
            }

            var length = TakeNumber();
            if (length is < 2 or > LongestHead)
            {
                throw new InvalidDataException("Its head is broken.");
            }

            var head = JsonSerializer.Deserialize(Take(length), KeptTextContext.Default.Head) ?? throw new InvalidDataException("It has no head.");

            // The number is only believed as far as the file is long.
            if (head.Characters < 0 || head.Characters > stream.Length)
            {
                throw new InvalidDataException("Its length is broken.");
            }

            var characters = new char[head.Characters];
            for (var start = 0; start < characters.Length; start += BlockLength)
            {
                var block = characters.AsSpan(start, Math.Min(BlockLength, characters.Length - start));
                if (TakeNumber() == 1)
                {
                    Encoding.Latin1.GetChars(Take(block.Length), block);
                }
                else
                {
                    var bytes = Take(block.Length * 2);
                    for (var i = 0; i < block.Length; i++)
                    {
                        block[i] = (char)BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * 2));
                    }
                }
            }

            var expected = hash.GetHashAndReset();
            var actual = new byte[expected.Length];
            stream.ReadExactly(actual);
            if (!actual.AsSpan().SequenceEqual(expected))
            {
                throw new InvalidDataException("Its checksum is another one.");
            }

            FileStamp? stamp = head is { FileLength: { } fileLength, FileTime: { } time } ? new FileStamp(fileLength, time) : null;
            return new KeptText(head.Id, head.Path, head.Name, stamp, new TextFormat(head.Encoding, head.HasMark, head.LineBreak), new TextSnapshot(characters));
        }
        catch (Exception exception) when (exception is EndOfStreamException or JsonException)
        {
            throw new InvalidDataException("It is not whole.", exception);
        }

        byte[] Take(int count)
        {
            var part = new byte[count];
            stream.ReadExactly(part);
            hash.AppendData(part);
            return part;
        }

        int TakeNumber() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    }

    /// <summary>What stands before the characters.</summary>
    internal sealed record Head(string Id, string? Path, string Name, long? FileLength, DateTimeOffset? FileTime, TextEncoding Encoding, bool HasMark, LineBreak LineBreak, int Characters);
}

/// <summary>Reads and writes the JSON without reflection.</summary>
[JsonSerializable(typeof(KeptText.Head))]
internal sealed partial class KeptTextContext : JsonSerializerContext;
