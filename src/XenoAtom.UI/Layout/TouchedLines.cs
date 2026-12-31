// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI;

/// <summary>What a rectangle touches in a list: all lines from the one of an item to the one of another, and in a line with several items those between two sides.</summary>
/// <param name="First">The first item of the first line.</param>
/// <param name="Last">The last item of the last line. Without a line it is before <paramref name="First"/>.</param>
/// <param name="Left">Where the rectangle begins in a line, in pixels from its start. It is 0 where a line has one item.</param>
/// <param name="Right">Where it ends.</param>
internal readonly record struct TouchedLines(int First, int Last, int Left, int Right)
{
    /// <summary>Gets what touches nothing.</summary>
    public static TouchedLines None => new(0, -1, 0, 0);

    /// <summary>Gets whether it touches no line.</summary>
    public bool IsEmpty => Last < First;

    /// <summary>Gets whether an item is in one of the lines.</summary>
    public bool HasLineOf(int index) => index >= First && index <= Last;
}
