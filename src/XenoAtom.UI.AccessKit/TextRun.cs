// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.AccessKit;

/// <summary>A part of a line of a text, with at most 255 characters as a person counts them.</summary>
/// <param name="Text">The text, with the end of the line.</param>
/// <param name="Start">The index of its first <see cref="char"/> in the whole text.</param>
/// <param name="Starts">The index in <paramref name="Text"/> at which each character starts.</param>
/// <param name="Lengths">The number of bytes of each character in UTF-8.</param>
/// <param name="WordStarts">The characters at which a word starts.</param>
/// <param name="ContinuesLine">Whether the one before is on the same line.</param>
internal sealed record TextRun(string Text, int Start, int[] Starts, byte[] Lengths, byte[] WordStarts, bool ContinuesLine)
{
    /// <summary>Gets whether it says the same to AccessKit.</summary>
    public bool Matches(TextRun other) => ContinuesLine == other.ContinuesLine && Text == other.Text && WordStarts.AsSpan().SequenceEqual(other.WordStarts);
}
