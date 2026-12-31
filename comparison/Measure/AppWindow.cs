// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace Measure;

/// <summary>Reads from the pixels what the app shows: which rows of the list, and whether its window is complete.</summary>
internal sealed class AppWindow(Screen screen)
{
    public const int ListTop = 48;
    public const int StatusHeight = 28;
    public const int RowHeight = 32;
    private const uint FirstRow = 0x800000;
    private const uint Corner = 0x1060F0;

    // Where the squares of the rows are. The room before them differs by some pixels.
    private int _squareX = -1;

    public Screen Screen => screen;

    /// <summary>Whether the window shows its corner, rows from the upper end of the list to the lower one, and the first lines of the long text.</summary>
    public bool IsComplete(int width, int height)
    {
        if (screen.Read(width - 14, height - 14, 1, 1)[0] != Corner || !HasText())
        {
            return false;
        }

        var (_, count) = ReadRows(height);
        return count >= (height - ListTop - StatusHeight) / RowHeight;
    }

    /// <summary>Reads how far the list is scrolled, in pixels, or -1 when it shows no row, and how many rows it shows without a gap.</summary>
    public (int Offset, int Count) ReadRows(int height)
    {
        if (_squareX < 0 && !FindSquares())
        {
            return (-1, 0);
        }

        var length = height - ListTop - StatusHeight;
        var pixels = screen.Read(_squareX, ListTop, 1, length);
        var (offset, count, last) = (-1, 0, -1);
        for (var y = 0; y < length; y++)
        {
            var row = GetRow(pixels[y]);
            if (row < 0 || row == last)
            {
                continue;
            }

            if (last < 0)
            {
                // Only the first row can be cut off, and then its end tells the place.
                var end = y;
                while (end < length && GetRow(pixels[end]) == row)
                {
                    end++;
                }

                offset = (row * RowHeight) + 22 - end;
            }
            else if (row != last + 1)
            {
                return (offset, count);
            }

            (last, count) = (row, count + 1);
        }

        return (offset, count);
    }

    private bool HasText()
    {
        var pixels = screen.Read(512, ListTop + 2, 200, 60);
        return pixels.AsSpan().Length - pixels.AsSpan().Count(pixels[0]) > 200;
    }

    private bool FindSquares()
    {
        var pixels = screen.Read(0, ListTop + 16, 60, 1);
        var first = Array.IndexOf(pixels, FirstRow);
        if (first < 0)
        {
            return false;
        }

        _squareX = first + 6;
        return true;
    }

    private static int GetRow(uint color)
        => color >= FirstRow && (color - FirstRow) % 64 == 0 && (color - FirstRow) / 64 < 100_000 ? (int)((color - FirstRow) / 64) : -1;
}
