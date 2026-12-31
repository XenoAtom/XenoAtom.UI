// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Text;

/// <summary>
/// A text as a list of pieces of two buffers: the text at the start, and all that was written since. No buffer loses anything, so a piece that has left the text can
/// come back, and undo needs no copy of it.
/// </summary>
/// <remarks>It comes from XenoAtom.Terminal.UI, where it is the text of the editors too.</remarks>
internal sealed class TextPieceTable
{
    private readonly List<TextPiece> _pieces = [];
    private string _original = "";
    private char[] _added = [];
    private int _addedLength;

    public int Length { get; private set; }

    /// <summary>Gets how many pieces the text has.</summary>
    public int Count => _pieces.Count;

    /// <summary>Begins again with a text.</summary>
    public void Load(string text)
    {
        _pieces.Clear();
        (_original, _addedLength, Length) = (text, 0, text.Length);
        if (text.Length > 0)
        {
            _pieces.Add(new TextPiece(TextPieceSource.Original, 0, text.Length));
        }
    }

    /// <summary>Begins again with a text that nobody has as a string. It allocates nothing once the buffer is large enough.</summary>
    public void Load(ReadOnlySpan<char> text)
    {
        _pieces.Clear();
        (_original, _addedLength, Length) = ("", 0, text.Length);
        if (!text.IsEmpty)
        {
            _pieces.Add(Add(text));
        }
    }

    /// <summary>Writes a text into the buffer, not yet into the text.</summary>
    public TextPiece Add(ReadOnlySpan<char> text)
    {
        var start = _addedLength;
        var length = checked(start + text.Length);
        if (_added.Length < length)
        {
            Array.Resize(ref _added, Math.Max(length, Math.Max(64, (int)Math.Min((uint)_added.Length * 2, (uint)Array.MaxLength))));
        }

        text.CopyTo(_added.AsSpan(start));
        _addedLength = length;
        return new TextPiece(TextPieceSource.Added, start, text.Length);
    }

    /// <summary>Gives the room of a text back that was written into the buffer. Nobody can have it any more, nor what was written after it.</summary>
    public void Forget(in TextPiece piece)
    {
        if (piece.Length > 0)
        {
            _addedLength = piece.Start;
        }
    }

    /// <summary>Puts pieces into the place of a part of the text.</summary>
    /// <param name="start">Where the part begins.</param>
    /// <param name="length">Its length.</param>
    /// <param name="pieces">What comes for it.</param>
    /// <param name="removed">Gets the pieces of the part at its end, or <see langword="null"/>.</param>
    public void Replace(int start, int length, ReadOnlySpan<TextPiece> pieces, List<TextPiece>? removed)
    {
        var first = SplitAt(start);
        var end = SplitAt(start + length);
        var old = CollectionsMarshal.AsSpan(_pieces)[first..end];
        removed?.AddRange(old);
        _pieces.RemoveRange(first, end - first);
        _pieces.InsertRange(first, pieces);
        Length -= length;
        foreach (var piece in pieces)
        {
            Length += piece.Length;
        }

        // The pieces from outside do not fit together, or somebody has joined them already.
        TryJoin(_pieces, first + pieces.Length);
        TryJoin(_pieces, first);
    }

    public void CopyTo(int start, Span<char> destination)
    {
        foreach (var piece in CollectionsMarshal.AsSpan(_pieces))
        {
            if (destination.IsEmpty)
            {
                break;
            }

            if (start >= piece.Length)
            {
                start -= piece.Length;
                continue;
            }

            var text = GetText(piece)[start..];
            text = text[..Math.Min(text.Length, destination.Length)];
            text.CopyTo(destination);
            destination = destination[text.Length..];
            start = 0;
        }
    }

    public override string ToString() => string.Create(Length, this, static (destination, table) => table.CopyTo(0, destination));

    /// <summary>Joins a piece with the one before it, when they are neighbors in their buffer.</summary>
    public static void TryJoin(List<TextPiece> pieces, int index)
    {
        if (index > 0 && index < pieces.Count && pieces[index - 1] is var left && pieces[index] is var right && left.Source == right.Source && left.Start + left.Length == right.Start)
        {
            pieces[index - 1] = left with { Length = left.Length + right.Length };
            pieces.RemoveAt(index);
        }
    }

    private ReadOnlySpan<char> GetText(in TextPiece piece)
        => (piece.Source == TextPieceSource.Original ? _original.AsSpan() : _added).Slice(piece.Start, piece.Length);

    /// <summary>Makes a piece begin at a place.</summary>
    /// <returns>The index of the piece.</returns>
    private int SplitAt(int position)
    {
        for (var i = 0; i < _pieces.Count; i++)
        {
            if (position == 0)
            {
                return i;
            }

            var piece = _pieces[i];
            if (position < piece.Length)
            {
                _pieces[i] = piece with { Length = position };
                _pieces.Insert(i + 1, new TextPiece(piece.Source, piece.Start + position, piece.Length - position));
                return i + 1;
            }

            position -= piece.Length;
        }

        return _pieces.Count;
    }
}

internal enum TextPieceSource : byte
{
    Original,
    Added,
}

internal readonly record struct TextPiece(TextPieceSource Source, int Start, int Length);
