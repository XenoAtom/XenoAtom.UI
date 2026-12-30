// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Text;

namespace XenoAtom.UI.Text;

/// <summary>A part of a text in memory. What is in it never changes, so any thread can read it. One that is written goes on at its end, where nobody has looked yet.</summary>
/// <remarks>It has bytes when all of its characters are Latin-1, so a file in ASCII takes no more memory than on the disk.</remarks>
internal sealed class TextChunk
{
    /// <summary>The largest number of characters. A search for a line looks through one chunk.</summary>
    public const int MaxLength = 1 << 16;

    private const int LeastRoom = 256;

    // What is counted at once in a search for a line. Then its lines are looked at one by one.
    private const int Window = 1024;

    private readonly byte[]? _latin;
    private readonly char[]? _characters;

    public TextChunk(byte[] latin) => (_latin, Length) = (latin, latin.Length);

    private TextChunk(char[] characters, int length) => (_characters, Length) = (characters, length);

    /// <summary>Gets how many characters it has.</summary>
    public int Length { get; private set; }

    /// <summary>Gets how many characters can still be written.</summary>
    public int Room => _characters is { } characters ? characters.Length - Length : 0;

    /// <summary>Gets the memory that it takes.</summary>
    public int Bytes => _latin?.Length ?? _characters!.Length * sizeof(char);

    public char this[int index] => _latin is { } latin ? (char)latin[index] : _characters![index];

    /// <summary>Creates a chunk for a text that stays, in as little memory as possible.</summary>
    public static TextChunk Create(ReadOnlySpan<char> text)
    {
        if (text.ContainsAnyExceptInRange('\0', '\u00FF'))
        {
            return new TextChunk(text.ToArray(), text.Length);
        }

        var latin = GC.AllocateUninitializedArray<byte>(text.Length);
        Encoding.Latin1.GetBytes(text, latin);
        return new TextChunk(latin);
    }

    /// <summary>Makes chunks of a text of any length.</summary>
    /// <returns>One piece for each of them.</returns>
    public static TextEntry[] CreatePieces(ReadOnlySpan<char> text)
    {
        var pieces = new TextEntry[(text.Length + (long)MaxLength - 1) / MaxLength];
        for (var i = 0; i < pieces.Length; i++)
        {
            var part = text.Slice(i * MaxLength, Math.Min(MaxLength, text.Length - (i * MaxLength)));
            pieces[i] = Create(part).GetEntry(0, part.Length);
        }

        return pieces;
    }

    /// <summary>Creates a chunk to write into.</summary>
    /// <param name="room">For how many characters. It gets a little more, up to <see cref="MaxLength"/>.</param>
    public static TextChunk CreateOpen(int room) => new(new char[Math.Clamp(room, LeastRoom, MaxLength)], 0);

    /// <summary>Writes a text behind the last one. There must be <see cref="Room"/> for it.</summary>
    /// <returns>Where it begins.</returns>
    public int Append(ReadOnlySpan<char> text)
    {
        var start = Length;
        text.CopyTo(_characters.AsSpan(start));
        Length = start + text.Length;
        return start;
    }

    public void CopyTo(int start, Span<char> destination)
    {
        if (_latin is { } latin)
        {
            Encoding.Latin1.GetChars(latin.AsSpan(start, destination.Length), destination);
        }
        else
        {
            _characters.AsSpan(start, destination.Length).CopyTo(destination);
        }
    }

    /// <summary>Gets a piece of it, with its line breaks counted.</summary>
    public TextEntry GetEntry(int start, int length)
    {
        var breaks = _latin is { } latin
            ? CountBreaks<byte>(latin.AsSpan(start, length), (byte)'\r', (byte)'\n')
            : CountBreaks<char>(_characters.AsSpan(start, length), '\r', '\n');
        var edges = (length > 0 && this[start] == '\n' ? TextEdges.StartsWithLineFeed : 0) | (length > 0 && this[start + length - 1] == '\r' ? TextEdges.EndsWithReturn : 0);
        return new TextEntry(this, start, length, breaks, edges);
    }

    /// <summary>Finds the end of a line break in a piece. It looks at nothing behind the piece, so a <c>\r</c> at its end is a whole one.</summary>
    /// <param name="start">Where the piece begins.</param>
    /// <param name="length">Its length.</param>
    /// <param name="number">Which one, from 1.</param>
    /// <returns>How far it is from the start of the piece.</returns>
    public int FindBreakEnd(int start, int length, int number)
        => _latin is { } latin
            ? FindBreakEnd<byte>(latin.AsSpan(start, length), number, (byte)'\r', (byte)'\n')
            : FindBreakEnd<char>(_characters.AsSpan(start, length), number, '\r', '\n');

    public bool Contains(char character) => _latin is { } latin ? character <= '\u00FF' && latin.Contains((byte)character) : _characters.AsSpan(0, Length).Contains(character);

    /// <summary>Gets the line break that it has most.</summary>
    public LineBreak FindUsualLineBreak()
        => _latin is { } latin ? FindUsualLineBreak<byte>(latin.AsSpan(0, Length), (byte)'\r', (byte)'\n') : FindUsualLineBreak(_characters.AsSpan(0, Length));

    /// <summary>Gets the line break that a text has most.</summary>
    public static LineBreak FindUsualLineBreak(ReadOnlySpan<char> text) => FindUsualLineBreak(text, '\r', '\n');

    private static LineBreak FindUsualLineBreak<T>(ReadOnlySpan<T> text, T carriageReturn, T lineFeed) where T : unmanaged, IEquatable<T>
    {
        var (feeds, returns, both) = (0, 0, 0);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i].Equals(lineFeed))
            {
                feeds++;
            }
            else if (text[i].Equals(carriageReturn))
            {
                if (i + 1 < text.Length && text[i + 1].Equals(lineFeed))
                {
                    both++;
                    i++;
                }
                else
                {
                    returns++;
                }
            }
        }

        return both > 0 && both >= feeds && both >= returns ? LineBreak.CarriageReturnLineFeed : feeds >= returns ? LineBreak.LineFeed : LineBreak.CarriageReturn;
    }

    private static int CountBreaks<T>(ReadOnlySpan<T> text, T carriageReturn, T lineFeed) where T : unmanaged, IEquatable<T>
    {
        var count = text.Count(lineFeed);
        for (var rest = text; rest.IndexOf(carriageReturn) is >= 0 and var index; rest = rest[(index + 1)..])
        {
            // Together with the \n behind it, it is one.
            count += index + 1 < rest.Length && rest[index + 1].Equals(lineFeed) ? 0 : 1;
        }

        return count;
    }

    private static int FindBreakEnd<T>(ReadOnlySpan<T> text, int number, T carriageReturn, T lineFeed) where T : unmanaged, IEquatable<T>
    {
        var place = 0;
        while (text.Length - place > Window)
        {
            // No window ends in the middle of a line break.
            var end = place + Window;
            end += text[end - 1].Equals(carriageReturn) && text[end].Equals(lineFeed) ? 1 : 0;
            var count = CountBreaks(text[place..end], carriageReturn, lineFeed);
            if (count >= number)
            {
                break;
            }

            number -= count;
            place = end;
        }

        while (true)
        {
            var index = text[place..].IndexOfAny(carriageReturn, lineFeed);
            if (index < 0)
            {
                throw new InvalidOperationException("There is no such line break.");
            }

            place += index + 1;
            place += place < text.Length && text[place - 1].Equals(carriageReturn) && text[place].Equals(lineFeed) ? 1 : 0;
            if (--number == 0)
            {
                return place;
            }
        }
    }
}

/// <summary>What a part of a text begins and ends with, so that a <c>\r\n</c> over two parts is one line break.</summary>
[Flags]
internal enum TextEdges : byte
{
    None,
    StartsWithLineFeed = 1,
    EndsWithReturn = 2,
}

/// <summary>A piece of a chunk, or a node of the tree, with what is known about its text.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct TextEntry(object Item, int Start, int Length, int Breaks, TextEdges Edges)
{
    public TextChunk Chunk => (TextChunk)Item;

    public TextNode Node => (TextNode)Item;

    /// <summary>Gets what is known about the text of some parts together.</summary>
    /// <param name="length">The length of what is before.</param>
    /// <param name="breaks">Its line breaks.</param>
    /// <param name="edges">Its edges.</param>
    /// <param name="next">What comes after it.</param>
    public static void Add(ref int length, ref int breaks, ref TextEdges edges, in TextEntry next)
    {
        breaks += next.Breaks - ((edges & TextEdges.EndsWithReturn) != 0 && (next.Edges & TextEdges.StartsWithLineFeed) != 0 ? 1 : 0);
        edges = ((length == 0 ? next.Edges : edges) & TextEdges.StartsWithLineFeed) | (next.Edges & TextEdges.EndsWithReturn);
        length += next.Length;
    }
}
