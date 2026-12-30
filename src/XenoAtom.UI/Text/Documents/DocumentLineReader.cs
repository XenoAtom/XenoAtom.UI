// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Text;

/// <summary>Reads the lines of a text one after the other, see <see cref="TextSnapshot.ReadLines"/> and <see cref="TextDocument.ReadLines"/>. It allocates nothing.</summary>
/// <remarks>Do not copy it: both copies would give the same memory back. When a <see cref="TextDocument"/> changes, its reader has no use any more.</remarks>
public ref struct DocumentLineReader
{
    // Mostly many lines come with one copy.
    private const int UsualLength = 1 << 14;

    private readonly TextNode? _root;
    private readonly int _textLength;
    private PooledBuffer<char> _buffer;

    // What the buffer has: where it begins in the text, its length, and where the next line begins in it.
    private int _start;
    private int _length;
    private int _place;
    private int _next;
    private bool _isAtEnd;
    private bool _isPassed;

    internal DocumentLineReader(TextNode? root, int first)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)first, (uint)TextNode.GetLineCount(root), nameof(first));
        (_root, _next) = (root, first);
        (_textLength, _start) = root is null ? (0, 0) : (root.Length, TextNode.GetLineStart(root, first));
    }

    /// <summary>Gets where the line is.</summary>
    public DocumentLine Line { get; private set; }

    /// <summary>Gets the characters of the line, without its line break. They are gone with the next call of <see cref="MoveNext"/>.</summary>
    public readonly ReadOnlySpan<char> Text => _isPassed ? default : _buffer.Span.Slice(Line.Start - _start, Line.Length);

    /// <summary>Gets from which length on a line has no <see cref="Text"/>, so that nobody reads megabytes in vain. A line that is longer can still have one.</summary>
    internal int LongestText { get; init; } = int.MaxValue;

    /// <summary>Goes to the next line, the first time to the first one.</summary>
    /// <returns>Whether there is one.</returns>
    public bool MoveNext()
    {
        if (_isAtEnd)
        {
            return false;
        }

        // What was looked at already has no line break.
        _isPassed = false;
        for (var looked = 0;;)
        {
            if (looked > LongestText)
            {
                Line = TextNode.GetLine(_root, _next++);
                (_isPassed, _isAtEnd) = (true, Line.BreakLength == 0);
                (_start, _place, _length) = (Line.EndWithBreak, 0, 0);
                return true;
            }

            var text = _buffer.Span[_place.._length];
            var index = text[looked..].IndexOfAny('\r', '\n');
            var hasMore = _start + _length < _textLength;
            if (index >= 0 && (index += looked) + 1 is var end && (text[index] == '\n' || end < text.Length || !hasMore))
            {
                var breakLength = text[index] == '\r' && end < text.Length && text[end] == '\n' ? 2 : 1;
                Line = new DocumentLine(_next++, _start + _place, index, breakLength);
                _place += index + breakLength;
                return true;
            }

            if (!hasMore)
            {
                Line = new DocumentLine(_next, _start + _place, text.Length, 0);
                _isAtEnd = true;
                return true;
            }

            looked = index >= 0 ? index : text.Length;
            Fill();
        }
    }

    /// <summary>Gives the memory back.</summary>
    public void Dispose() => _buffer.Dispose();

    /// <summary>Reads more of the text behind the start of the line, which moves to the start of the memory.</summary>
    private void Fill()
    {
        var kept = _length - _place;
        if (_buffer.Length < Math.Max(UsualLength, kept * 2))
        {
            _buffer.Grow(_buffer.Span[_place.._length], UsualLength);
        }
        else
        {
            _buffer.Span[_place.._length].CopyTo(_buffer.Span);
        }

        (_start, _place) = (_start + _place, 0);
        var added = Math.Min(_buffer.Length - kept, _textLength - _start - kept);
        TextNode.CopyTo(_root!, _start + kept, _buffer.Span.Slice(kept, added));
        _length = kept + added;
    }
}
