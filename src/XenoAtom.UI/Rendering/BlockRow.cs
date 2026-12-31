// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Rendering;

/// <summary>The places of blocks that fill a bar from end to end, the same for a progress bar and a meter.</summary>
internal static class BlockRow
{
    // As many as the marks that a picture that repeats can have.
    private const int Most = 1024;

    /// <summary>Gets the blocks for a bar. The space changes so that the last one ends with the bar, but it is at least half of the one that is asked for: then the blocks are shorter.</summary>
    /// <param name="length">The length of the bar.</param>
    /// <param name="block">The length of a block.</param>
    /// <param name="space">The space between two of them.</param>
    /// <returns>The length of a block, the distance from one to the next one, and how many there are.</returns>
    public static (double Length, double Pitch, int Count) Get(double length, double block, double space)
    {
        block = Math.Min(block, length);
        var gaps = (int)Math.Clamp(Math.Round((length - block) / (block + space)), 0, Most - 1);
        if (gaps == 0)
        {
            return (block, 0, 1);
        }

        block = Math.Min(block, (length - (gaps * space / 2)) / (gaps + 1));
        return (block, (length - block) / gaps, gaps + 1);
    }
}
