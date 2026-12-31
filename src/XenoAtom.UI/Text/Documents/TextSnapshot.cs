// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Text;

/// <summary>A text as it was at one moment. It never changes, and any thread can read it, also after the document has gone on.</summary>
/// <remarks>
/// <para>It costs nearly nothing to make: it shares the memory with the <see cref="TextDocument"/>, whatever the size is. A place is found in a few steps, so ask for the parts that you need, and not for all of it.</para>
/// <code>
/// var snapshot = document.CurrentSnapshot;
/// var count = await Task.Run(() =>
/// {
///     var count = 0;
///     using var lines = snapshot.ReadLines(0);
///     while (lines.MoveNext())
///     {
///         count += lines.Text.Contains("TODO", StringComparison.Ordinal) ? 1 : 0;
///     }
///
///     return count;
/// });
/// </code>
/// </remarks>
public sealed class TextSnapshot
{
    internal TextSnapshot(TextNode? root, int version) => (Root, Version) = (root, version);

    /// <summary>Initializes a new instance of the <see cref="TextSnapshot"/> class.</summary>
    /// <param name="text">The text.</param>
    public TextSnapshot(ReadOnlySpan<char> text) => Root = TextNode.Create(TextChunk.CreatePieces(text), owner: 0);

    /// <summary>Makes a text of pieces.</summary>
    internal static TextSnapshot Create(List<TextEntry> pieces) => new(TextNode.Create(CollectionsMarshal.AsSpan(pieces), owner: 0), 0);

    /// <summary>Gets a text without a character.</summary>
    public static TextSnapshot Empty { get; } = new(null, 0);

    /// <summary>Gets the document that had this text, or <see langword="null"/> for a text of its own.</summary>
    internal TextDocument? Document { get; init; }

    /// <summary>Gets the number of the document when it had this text, see <see cref="TextDocument.Version"/>.</summary>
    public int Version { get; }

    /// <summary>Gets the number of characters of .NET.</summary>
    public int Length => TextNode.GetLength(Root);

    /// <summary>Gets the number of lines. There is always one. <c>\n</c>, <c>\r\n</c> and <c>\r</c> end a line, and nothing else does.</summary>
    public int LineCount => TextNode.GetLineCount(Root);

    internal TextNode? Root { get; }

    /// <summary>Gets a character. For more than one, <see cref="CopyTo"/> is much faster.</summary>
    /// <param name="index">Its place.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not in the text.</exception>
    public char this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)Length, nameof(index));
            return TextNode.GetCharacter(Root!, index);
        }
    }

    /// <summary>Copies a part of the text.</summary>
    /// <param name="start">Where it begins.</param>
    /// <param name="destination">What gets it. Its length says how much.</param>
    /// <exception cref="ArgumentOutOfRangeException">The part is not in the text.</exception>
    public void CopyTo(int start, Span<char> destination)
    {
        TextNode.VerifyRange(Root, start, destination.Length);
        if (!destination.IsEmpty)
        {
            TextNode.CopyTo(Root!, start, destination);
        }
    }

    /// <summary>Gets a part of the text.</summary>
    /// <param name="start">Where it begins.</param>
    /// <param name="length">Its length.</param>
    /// <returns>A copy of it.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The part is not in the text.</exception>
    public string GetText(int start, int length) => TextNode.GetText(Root, start, length);

    /// <summary>Gets the text of a line.</summary>
    /// <param name="line">The line.</param>
    /// <returns>A copy of it, without its line break.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The line is not in the text.</exception>
    public string GetText(DocumentLine line) => TextNode.GetText(Root, line.Start, line.Length);

    /// <summary>Gets where a line is.</summary>
    /// <param name="index">Its number, from 0.</param>
    /// <returns>The line.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is less than 0, or not less than <see cref="LineCount"/>.</exception>
    public DocumentLine GetLine(int index) => TextNode.GetLine(Root, index);

    /// <summary>Gets the number of the line of a place. A line break belongs to the line that it ends.</summary>
    /// <param name="position">The place, up to the end of the text.</param>
    /// <returns>The number, from 0.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is not in the text.</exception>
    public int GetLineIndex(int position)
    {
        TextNode.VerifyRange(Root, position, 0);
        return Root is { } root ? TextNode.GetLineIndex(root, position) : 0;
    }

    /// <summary>Reads one line after the other. This is much faster than <see cref="GetLine"/> for each of them.</summary>
    /// <param name="first">The number of the first line.</param>
    /// <returns>What reads them. Dispose it at the end.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="first"/> is less than 0, or not less than <see cref="LineCount"/>.</exception>
    public DocumentLineReader ReadLines(int first) => new(Root, first);

    /// <summary>Gets all of the text as one string. For a large text this takes a lot of memory.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => TextNode.GetText(Root, 0, Length);
}
