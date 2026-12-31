// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers.Binary;
using System.IO.Compression;
using XenoAtom.Drawing;

namespace XenoAtom.UI.Mcp.Server;

/// <summary>
/// Writes pictures of a window that follow each other as an animated PNG, which each browser shows, and other programs show the first picture of it. Each picture has only the
/// part that is not as before, and a picture that is as before only makes the last one longer.
/// </summary>
internal sealed class AnimatedPng
{
    private const int BytesPerPixel = 3;

    // What the file has beside the pictures, and each picture beside its data.
    private const int HeaderLength = 78;
    private const int FirstFrameLength = 50;
    private const int FrameLength = 54;

    private static readonly uint[] s_checks = CreateChecks();

    private readonly List<Frame> _frames = [];
    private readonly Size32 _size;
    private readonly long _maxLength;
    private byte[] _last = [];

    /// <param name="size">The size of all pictures.</param>
    /// <param name="maxLength">How many bytes the file has at most, except when the first picture alone has more.</param>
    public AnimatedPng(Size32 size, long maxLength = long.MaxValue) => (_size, _maxLength) = (size, maxLength);

    /// <summary>Gets how many different pictures there are.</summary>
    public int Count => _frames.Count;

    /// <summary>Gets how many bytes the file has.</summary>
    public long Length { get; private set; } = HeaderLength;

    /// <summary>Gets how long all pictures take.</summary>
    public TimeSpan Duration { get; private set; }

    /// <summary>Adds a picture. Another size than that of the first one is cut, or filled with black.</summary>
    /// <param name="bitmap">The picture.</param>
    /// <param name="duration">How long it is there.</param>
    /// <returns>Whether there was room for it. Otherwise nothing has changed.</returns>
    public bool Add(Bitmap bitmap, TimeSpan duration)
    {
        var pixels = GetPixels(bitmap);
        var isFirst = _frames.Count == 0;
        if ((isFirst ? Rect32.FromSize(0, 0, _size.Width, _size.Height) : FindChange(_last, pixels)) is not { } change)
        {
            _frames[^1] = _frames[^1] with { Duration = _frames[^1].Duration + duration };
            Duration += duration;
            return true;
        }

        var data = Pack(pixels, change);
        var length = data.Length + (isFirst ? FirstFrameLength : FrameLength);
        if (!isFirst && Length + length > _maxLength)
        {
            return false;
        }

        _frames.Add(new Frame(change, data, duration));
        Length += length;
        Duration += duration;
        _last = pixels;
        return true;
    }

    /// <summary>Writes the file.</summary>
    /// <param name="stream">Where to.</param>
    /// <exception cref="InvalidOperationException">There is no picture.</exception>
    public void Write(Stream stream)
    {
        if (_frames.Count == 0)
        {
            throw new InvalidOperationException("There is no picture to write.");
        }

        stream.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, _size.Width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], _size.Height);
        (header[8], header[9]) = (8, 2);
        WriteChunk(stream, "IHDR"u8, header);
        WriteChunk(stream, "sRGB"u8, [0]);

        // It runs again and again.
        Span<byte> control = stackalloc byte[8];
        BinaryPrimitives.WriteInt32BigEndian(control, _frames.Count);
        WriteChunk(stream, "acTL"u8, control);
        var number = 0;
        Span<byte> frame = stackalloc byte[26];
        for (var i = 0; i < _frames.Count; i++)
        {
            var (part, data, duration) = _frames[i];
            frame.Clear();
            BinaryPrimitives.WriteInt32BigEndian(frame, number++);
            BinaryPrimitives.WriteInt32BigEndian(frame[4..], part.Width);
            BinaryPrimitives.WriteInt32BigEndian(frame[8..], part.Height);
            BinaryPrimitives.WriteInt32BigEndian(frame[12..], part.Left);
            BinaryPrimitives.WriteInt32BigEndian(frame[16..], part.Top);
            BinaryPrimitives.WriteUInt16BigEndian(frame[20..], (ushort)Math.Clamp(Math.Round(duration.TotalMilliseconds), 1, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16BigEndian(frame[22..], 1000);
            WriteChunk(stream, "fcTL"u8, frame);
            if (i == 0)
            {
                WriteChunk(stream, "IDAT"u8, data);
                continue;
            }

            var numbered = new byte[data.Length + 4];
            BinaryPrimitives.WriteInt32BigEndian(numbered, number++);
            data.CopyTo(numbered, 4);
            WriteChunk(stream, "fdAT"u8, numbered);
        }

        WriteChunk(stream, "IEND"u8, []);
    }

    private static void WriteChunk(Stream stream, ReadOnlySpan<byte> name, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        stream.Write(number);
        stream.Write(name);
        stream.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~Check(data, Check(name, uint.MaxValue)));
        stream.Write(number);
    }

    /// <summary>Goes on with the CRC of a chunk.</summary>
    private static uint Check(ReadOnlySpan<byte> data, uint check)
    {
        foreach (var value in data)
        {
            check = s_checks[(byte)(check ^ value)] ^ (check >> 8);
        }

        return check;
    }

    private static uint[] CreateChecks()
    {
        var checks = new uint[256];
        for (var i = 0u; i < checks.Length; i++)
        {
            var check = i;
            for (var bit = 0; bit < 8; bit++)
            {
                check = (check & 1) != 0 ? 0xEDB88320 ^ (check >> 1) : check >> 1;
            }

            checks[i] = check;
        }

        return checks;
    }

    private byte[] GetPixels(Bitmap bitmap)
    {
        var source = bitmap.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Opaque);
        var pixels = new byte[_size.Width * _size.Height * BytesPerPixel];
        var width = Math.Min(_size.Width, source.Width);
        for (var y = 0; y < Math.Min(_size.Height, source.Height); y++)
        {
            var from = source.GetRow(y);
            var to = pixels.AsSpan(y * _size.Width * BytesPerPixel);
            for (var x = 0; x < width; x++)
            {
                from.Slice(x * 4, BytesPerPixel).CopyTo(to[(x * BytesPerPixel)..]);
            }
        }

        return pixels;
    }

    /// <summary>Finds the smallest part that has all changes.</summary>
    private Rect32? FindChange(byte[] before, byte[] after)
    {
        var stride = _size.Width * BytesPerPixel;
        var (left, top, right, bottom) = (int.MaxValue, -1, 0, 0);
        for (var y = 0; y < _size.Height; y++)
        {
            var old = before.AsSpan(y * stride, stride);
            var now = after.AsSpan(y * stride, stride);
            var first = old.CommonPrefixLength(now);
            if (first == stride)
            {
                continue;
            }

            var last = stride - 1;
            while (old[last] == now[last])
            {
                last--;
            }

            top = top < 0 ? y : top;
            (left, right, bottom) = (Math.Min(left, first / BytesPerPixel), Math.Max(right, (last / BytesPerPixel) + 1), y + 1);
        }

        return top < 0 ? null : Rect32.FromSize(left, top, right - left, bottom - top);
    }

    /// <summary>Packs a part. Each row has only what differs from the row above, because windows have large areas of one color.</summary>
    private byte[] Pack(byte[] pixels, Rect32 part)
    {
        const byte up = 2;
        var length = part.Width * BytesPerPixel;
        var row = new byte[length + 1];
        row[0] = up;
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Optimal))
        {
            for (var y = 0; y < part.Height; y++)
            {
                var start = (((part.Top + y) * _size.Width) + part.Left) * BytesPerPixel;
                for (var x = 0; x < length; x++)
                {
                    row[x + 1] = (byte)(pixels[start + x] - (y == 0 ? 0 : pixels[start + x - (_size.Width * BytesPerPixel)]));
                }

                zip.Write(row);
            }
        }

        return packed.ToArray();
    }

    private readonly record struct Frame(Rect32 Part, byte[] Data, TimeSpan Duration);
}
