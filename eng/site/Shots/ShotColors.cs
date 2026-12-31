// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Shots;

/// <summary>
/// The average color of each block of a picture, with which a test finds the pictures that are old. A new version of XenoAtom.Drawing can round a color to the other side. This changes each average by 1 at most,
/// and rounding it to a byte by a half more, so two of them that are 2 apart are still the same. A color of the theme that changes by 3 is found, and so is another letter in a small text.
/// </summary>
internal static class ShotColors
{
    private const int Block = 16;
    private const int Tolerance = 2;

    /// <summary>Gets the averages, the rows from the top, with red, green and blue of each block.</summary>
    /// <param name="picture">The picture with one pixel for each unit.</param>
    public static byte[] Get(Bitmap picture)
    {
        picture = picture.ConvertTo(BitmapFormat.Rgba8Srgb, BitmapAlpha.Straight);
        var (columns, rows) = ((picture.Width + Block - 1) / Block, (picture.Height + Block - 1) / Block);
        var colors = new byte[columns * rows * 3];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var (left, right) = (column * Block, Math.Min((column + 1) * Block, picture.Width));
                var (top, bottom) = (row * Block, Math.Min((row + 1) * Block, picture.Height));
                var (red, green, blue) = (0, 0, 0);
                for (var y = top; y < bottom; y++)
                {
                    var line = MemoryMarshal.Cast<byte, Rgba>(picture.GetRow(y));
                    for (var x = left; x < right; x++)
                    {
                        (red, green, blue) = (red + line[x].Red, green + line[x].Green, blue + line[x].Blue);
                    }
                }

                double count = (right - left) * (bottom - top);
                var color = colors.AsSpan(((row * columns) + column) * 3, 3);
                (color[0], color[1], color[2]) = (Round(red / count), Round(green / count), Round(blue / count));
            }
        }

        return colors;
    }

    /// <summary>Gets whether two pictures of the same size look the same.</summary>
    public static bool AreSame(ReadOnlySpan<byte> one, ReadOnlySpan<byte> other)
    {
        for (var i = 0; i < one.Length && i < other.Length; i++)
        {
            if (Math.Abs(one[i] - other[i]) > Tolerance)
            {
                return false;
            }
        }

        return one.Length == other.Length;
    }

    /// <summary>Writes the averages as a short text.</summary>
    public static string Write(byte[] colors)
    {
        using var bytes = new MemoryStream();
        using (var packed = new BrotliStream(bytes, CompressionLevel.SmallestSize))
        {
            packed.Write(colors);
        }

        return Convert.ToBase64String(bytes.ToArray());
    }

    /// <summary>Reads what <see cref="Write"/> has written.</summary>
    public static byte[] Read(string text)
    {
        using var colors = new MemoryStream();
        using (var packed = new BrotliStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress))
        {
            packed.CopyTo(colors);
        }

        return colors.ToArray();
    }

    private static byte Round(double value) => (byte)Math.Round(value, MidpointRounding.AwayFromZero);

    private readonly record struct Rgba(byte Red, byte Green, byte Blue, byte Alpha);
}
