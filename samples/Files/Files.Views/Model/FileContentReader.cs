// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Collections.Frozen;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Globalization;
using XenoAtom.Drawing;

namespace Files.Model;

/// <summary>Reads what <see cref="FileContent"/> has. All of it can take long, so it never runs on the UI thread.</summary>
internal static class FileContentReader
{
    /// <summary>How many values a wave has.</summary>
    public const int WaveLength = 96;

    // A larger picture takes seconds, and the page in the color of its kind says enough.
    private const long LargestPicture = 256L << 20;

    // Of each part of a long sound so many bytes are read. It is enough to see where it is loud.
    private const int MostBytesOfPart = 16 * 1024;

    // A folder with a picture shows it. Nobody waits until a large one was read.
    private const int MostLookedAt = 200;

    // It is asked for each row of a list that scrolls, so it makes no string.
    private static readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> s_pictures = FrozenSet.Create(StringComparer.OrdinalIgnoreCase, ".png", ".jpg", ".jpeg", ".webp", ".gif", ".bmp", ".ico").GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>Gets whether the app can read a picture with this name.</summary>
    public static bool IsPicture(string name) => s_pictures.Contains(Path.GetExtension(name.AsSpan()));

    /// <summary>Gets whether a file can have something to show in it.</summary>
    /// <param name="entry">The file.</param>
    /// <param name="mayLookInside">Whether the app may read this folder without asking.</param>
    public static bool CanRead(FileEntry entry, bool mayLookInside)
        => (entry.Marks & FileMarks.Remote) == 0
            && (entry.Kind == FileKind.Folder ? mayLookInside : entry.Kind == FileKind.File && entry.Size > 0 && (IsPicture(entry.Name) ? entry.Size <= LargestPicture : IsWave(entry.Name)));

    /// <summary>Reads a file or a folder.</summary>
    /// <param name="source">The disk.</param>
    /// <param name="entry">The file.</param>
    /// <param name="side">The longest side of the small picture in pixels.</param>
    /// <returns>What was read. A file that cannot be read has nothing.</returns>
    public static FileContent Read(IFileSource source, FileEntry entry, int side)
    {
        try
        {
            if (entry.Kind == FileKind.Folder)
            {
                return FindPicture(source, entry.Path) is { } inside ? ReadPicture(source, inside, side) with { Detail = null, PixelSize = null, Colors = [] } : new FileContent();
            }

            // The list does not tell a pipe from a file. Opening one waits until somebody writes into it.
            if (source.Look(entry.Path) is not { Kind: FileKind.File } stamp || (stamp.Marks & FileMarks.Remote) != 0)
            {
                return new FileContent();
            }

            return IsPicture(entry.Name) ? ReadPicture(source, entry.Path, side) : ReadWave(source, entry.Path);
        }
        catch (Exception exception) when (exception is BitmapDecodeException || DiskThread.IsFromDisk(exception))
        {
            return new FileContent();
        }
    }

    /// <summary>Makes a bitmap smaller, so that its longest side has so many pixels. Each new pixel is the middle of those that it covers.</summary>
    public static Bitmap Shrink(Bitmap bitmap, int side)
    {
        var (width, height) = (bitmap.Width, bitmap.Height);
        var scale = (double)side / Math.Max(width, height);
        if (scale >= 1)
        {
            return bitmap;
        }

        var size = new Size32(Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        return Bitmap.Create(size, BitmapFormat.Rgba8Srgb, BitmapAlpha.PremultipliedEncoded, bitmap.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.PremultipliedEncoded), (pixels, from) =>
        {
            for (var y = 0; y < size.Height; y++)
            {
                var (top, bottom) = GetPart(y, size.Height, height);
                for (var x = 0; x < size.Width; x++)
                {
                    var (left, right) = GetPart(x, size.Width, width);
                    var (r, g, b, a) = (0, 0, 0, 0);
                    for (var row = top; row < bottom; row++)
                    {
                        var line = from.GetRow(row)[(left * 4)..(right * 4)];
                        for (var i = 0; i < line.Length; i += 4)
                        {
                            (r, g, b, a) = (r + line[i], g + line[i + 1], b + line[i + 2], a + line[i + 3]);
                        }
                    }

                    var count = (bottom - top) * (right - left);
                    var place = ((y * size.Width) + x) * 4;
                    (pixels[place], pixels[place + 1], pixels[place + 2], pixels[place + 3]) = (Mean(r), Mean(g), Mean(b), Mean(a));

                    byte Mean(int sum) => (byte)((sum + (count / 2)) / count);
                }
            }
        });

        static (int Start, int End) GetPart(int index, int count, int length)
        {
            var start = (int)((long)index * length / count);
            return (start, Math.Max(start + 1, (int)((long)(index + 1) * length / count)));
        }
    }

    /// <summary>Finds the colors that take the most room. Colors that a person hardly tells apart count as one.</summary>
    public static ImmutableArray<Color> FindColors(Bitmap bitmap)
    {
        const int Most = 6;
        const double Apart = .13;
        var pixels = bitmap.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);

        // First by coarse steps, which leaves a few hundred colors, and then those that are near each other together.
        var steps = new Dictionary<int, (long R, long G, long B, int Count)>();
        for (var y = 0; y < pixels.Height; y++)
        {
            var row = pixels.GetRow(y);
            for (var i = 0; i + 3 < row.Length; i += 4)
            {
                if (row[i + 3] >= 128)
                {
                    ref var step = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(steps, ((row[i] >> 4) << 8) | ((row[i + 1] >> 4) << 4) | (row[i + 2] >> 4), out _);
                    step = (step.R + row[i], step.G + row[i + 1], step.B + row[i + 2], step.Count + 1);
                }
            }
        }

        var found = new List<(Color Color, (float Lightness, float A, float B) Lab, int Count)>();
        foreach (var (key, (r, g, b, count)) in steps.OrderByDescending(static step => step.Value.Count).ThenBy(static step => step.Key))
        {
            var color = Color.FromSrgb((byte)(r / count), (byte)(g / count), (byte)(b / count));
            var lab = color.ToOklab();
            var index = found.FindIndex(other => GetDistance(other.Lab, lab) < Apart);
            if (index < 0)
            {
                found.Add((color, lab, count));
            }
            else
            {
                found[index] = found[index] with { Count = found[index].Count + count };
            }
        }

        return [.. found.OrderByDescending(static color => color.Count).Take(Most).Select(static color => color.Color)];

        static double GetDistance((float Lightness, float A, float B) x, (float Lightness, float A, float B) y) => Math.Sqrt(Square(x.Lightness - y.Lightness) + Square(x.A - y.A) + Square(x.B - y.B));

        static double Square(double value) => value * value;
    }

    private static bool IsWave(string name) => Path.GetExtension(name.AsSpan()).Equals(".wav", StringComparison.OrdinalIgnoreCase);

    private static FileContent ReadPicture(IFileSource source, string path, int side)
    {
        Size32 size;
        using (var stream = source.OpenRead(path))
        {
            size = BitmapInfo.Read(stream).Size;
        }

        using var content = source.OpenRead(path);
        var bitmap = Bitmap.Load(content, new BitmapDecodeOptions { MinSize = GetMinSize(size, side), IgnoreUnsupportedProfile = true });
        var small = Shrink(bitmap, side);
        return new FileContent
        {
            Picture = small,
            PixelSize = size,
            Colors = FindColors(Shrink(small, 96)),
            Detail = string.Create(CultureInfo.InvariantCulture, $"{size.Width} × {size.Height}"),
        };
    }

    private static Size32 GetMinSize(Size32 size, int side)
        => size.Width >= size.Height ? new Size32(Math.Min(side, size.Width), 0) : new Size32(0, Math.Min(side, size.Height));

    private static string? FindPicture(IFileSource source, string folder)
    {
        FileEntry? newest = null;
        foreach (var entry in source.Read(folder, new EntryTable(folder)).Take(MostLookedAt))
        {
            if (entry.Kind == FileKind.File && IsPicture(entry.Name) && CanRead(entry, mayLookInside: false) && (newest is null || entry.Modified > newest.Modified))
            {
                newest = entry;
            }
        }

        return newest?.Path;
    }

    /// <summary>Reads the samples of a WAV file with 16 bits. Others have a length and no wave.</summary>
    private static FileContent ReadWave(IFileSource source, string path)
    {
        using var stream = source.OpenRead(path);
        Span<byte> head = stackalloc byte[12];
        if (stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) < head.Length || !head.StartsWith("RIFF"u8) || !head[8..].SequenceEqual("WAVE"u8))
        {
            return new FileContent();
        }

        var (format, channels, bytesPerSecond, bits) = (0, 0, 0, 0);
        Span<byte> part = stackalloc byte[16];
        while (stream.ReadAtLeast(part[..8], 8, throwOnEndOfStream: false) == 8)
        {
            var length = BinaryPrimitives.ReadUInt32LittleEndian(part[4..]);
            if (part.StartsWith("data"u8))
            {
                if (bytesPerSecond <= 0)
                {
                    break;
                }

                var end = Math.Min(length, stream.Length - stream.Position);
                var time = TimeSpan.FromSeconds((double)end / bytesPerSecond);
                return new FileContent
                {
                    Length = time,
                    Wave = format == 1 && bits == 16 && channels is 1 or 2 ? ReadPeaks(stream, end) : [],
                    Detail = time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture),
                };
            }

            var next = stream.Position + length + (length & 1);
            if (part.StartsWith("fmt "u8) && length >= 16 && stream.ReadAtLeast(part, 16, throwOnEndOfStream: false) == 16)
            {
                (format, channels) = (BinaryPrimitives.ReadUInt16LittleEndian(part), BinaryPrimitives.ReadUInt16LittleEndian(part[2..]));
                (bytesPerSecond, bits) = (BinaryPrimitives.ReadInt32LittleEndian(part[8..]), BinaryPrimitives.ReadUInt16LittleEndian(part[14..]));
            }

            if (next > stream.Length)
            {
                break;
            }

            stream.Position = next;
        }

        return new FileContent();
    }

    private static ImmutableArray<float> ReadPeaks(Stream stream, long length)
    {
        var (start, step) = (stream.Position, length / WaveLength / 2 * 2);
        if (step == 0)
        {
            return [];
        }

        var peaks = ImmutableArray.CreateBuilder<float>(WaveLength);
        var buffer = new byte[Math.Min(step, MostBytesOfPart)];
        for (var i = 0; i < WaveLength; i++)
        {
            stream.Position = start + (i * step);
            var count = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            var peak = 0;
            for (var place = 0; place + 1 < count; place += 2)
            {
                peak = Math.Max(peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(buffer.AsSpan(place))));
            }

            peaks.Add(peak / 32768f);
        }

        return peaks.MoveToImmutable();
    }
}
