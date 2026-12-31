// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.UI.Text;

namespace XenoAtom.UI.Controls;

/// <summary>What can be folded in an editor, and what is folded. It knows places in the text and no heights.</summary>
internal sealed class EditorFolds
{
    /// <summary>The number of parts that can be folded at the same time. Each one costs a bit with each place that is looked for.</summary>
    public const int MaxClosed = 5_000;

    // By their first line. They go with the text until there are new ones.
    private List<TextFold> _found = [];
    private List<TextFold> _last = [];

    // By their start. One can be inside another one, and stays folded when that one is opened.
    private readonly List<ClosedFold> _closed = [];

    // The parts of the text that are not folded any more.
    private readonly List<TextRange> _opened = [];

    public ReadOnlySpan<TextFold> Found => CollectionsMarshal.AsSpan(_found);

    public ReadOnlySpan<ClosedFold> Closed => CollectionsMarshal.AsSpan(_closed);

    public void Clear()
    {
        _found.Clear();
        _closed.Clear();
    }

    /// <summary>Takes over what another editor with the same text has.</summary>
    public void TakeOver(EditorFolds other, int textLength)
    {
        Clear();
        _found.AddRange(other._found);
        foreach (var fold in other._closed)
        {
            if (fold.End <= textLength)
            {
                _closed.Add(fold);
            }
        }
    }

    /// <summary>Takes new ones. What is folded stays so, as long as there is still something to fold at its first line.</summary>
    /// <param name="folds">What was found.</param>
    /// <param name="changes">How the text has changed since then.</param>
    /// <param name="root">The text now.</param>
    /// <param name="isOther">Whether something is not as it was.</param>
    /// <returns>The parts of the text that are not folded any more.</returns>
    public ReadOnlySpan<TextRange> Set(List<TextFold> folds, ReadOnlySpan<TextChange> changes, TextNode? root, out bool isOther)
    {
        (_found, _last) = (_last, _found);
        _found.Clear();
        _found.AddRange(folds);
        MoveFound(changes);
        var count = TextNode.GetLineCount(root);
        _found.RemoveAll(fold => fold.FirstLineIndex < 0 || fold.LastLineIndex <= fold.FirstLineIndex || fold.LastLineIndex >= count);
        _found.Sort(static (first, second) => first.FirstLineIndex != second.FirstLineIndex ? first.FirstLineIndex.CompareTo(second.FirstLineIndex) : second.LastLineIndex.CompareTo(first.LastLineIndex));

        // At one line there is one mark, for the larger part.
        var kept = 0;
        foreach (var fold in Found)
        {
            if (kept == 0 || _found[kept - 1].FirstLineIndex != fold.FirstLineIndex)
            {
                _found[kept++] = fold;
            }
        }

        _found.RemoveRange(kept, _found.Count - kept);
        isOther = !Found.SequenceEqual(CollectionsMarshal.AsSpan(_last));
        _last.Clear();
        _opened.Clear();
        kept = 0;
        for (var i = 0; i < _closed.Count; i++)
        {
            var old = _closed[i];
            var isFound = TryFind(root is null ? 0 : TextNode.GetLineIndex(root, old.Start), out var fold);
            var end = isFound ? TextNode.GetLine(root, fold.LastLineIndex).End : old.Start;
            isOther |= !isFound || end != old.End;
            if (end < old.End)
            {
                _opened.Add(new TextRange(end, old.End));
            }

            if (isFound)
            {
                _closed[kept++] = old with { End = end };
            }
        }

        _closed.RemoveRange(kept, _closed.Count - kept);
        return CollectionsMarshal.AsSpan(_opened);
    }

    /// <summary>Goes with the text. A part in which something has changed is opened, so that nobody writes where it cannot be seen.</summary>
    /// <param name="changes">The changes, one after the other.</param>
    /// <param name="root">The text after them.</param>
    /// <param name="isTouched">Whether a change was next to something that stays folded.</param>
    /// <returns>The parts of the new text that are not folded any more.</returns>
    public ReadOnlySpan<TextRange> Apply(ReadOnlySpan<TextChange> changes, TextNode? root, out bool isTouched)
    {
        MoveFound(changes);
        _opened.Clear();
        isTouched = false;
        foreach (ref readonly var change in changes)
        {
            foreach (ref var range in CollectionsMarshal.AsSpan(_opened))
            {
                range = Move(range, change);
            }

            var kept = 0;
            for (var i = 0; i < _closed.Count; i++)
            {
                var fold = _closed[i];
                if (change.Start > fold.End)
                {
                    // A line break can become a part of the one that ends here.
                    isTouched |= change.Start <= fold.End + 2;
                }
                else if (change.Start + change.OldLength <= fold.Start && !(change.Start == fold.Start && change.NewLineCount > 1))
                {
                    fold = new ClosedFold(fold.Start + change.LengthDelta, fold.End + change.LengthDelta);
                    isTouched |= change.Start + change.NewLength == fold.Start;
                }
                else
                {
                    _opened.Add(Move(new TextRange(fold.Start, fold.End), change));
                    continue;
                }

                _closed[kept++] = fold;
            }

            _closed.RemoveRange(kept, _closed.Count - kept);
        }

        if (isTouched)
        {
            foreach (ref var fold in CollectionsMarshal.AsSpan(_closed))
            {
                // The line break where it begins can have got a \r before its \n.
                fold = fold with { Start = Math.Min(fold.Start, TextNode.GetLine(root, root is null ? 0 : TextNode.GetLineIndex(root, fold.Start)).End) };
            }
        }

        return CollectionsMarshal.AsSpan(_opened);

        static TextRange Move(TextRange range, in TextChange change)
        {
            var start = change.Move(range.Start, staysBefore: true);
            return new TextRange(start, Math.Max(start, change.Move(range.End, staysBefore: false)));
        }
    }

    /// <summary>Finds the part that begins at a line.</summary>
    public bool TryFind(int line, out TextFold fold)
    {
        var found = Found;
        var index = FindIndex(line);
        fold = index < found.Length ? found[index] : default;
        return index < found.Length && fold.FirstLineIndex == line;
    }

    /// <summary>Finds the smallest part around a line that is not folded.</summary>
    public bool TryFindAround(int line, TextNode? root, out TextFold fold)
    {
        var found = Found;
        for (var i = FindIndex(line + 1) - 1; i >= 0; i--)
        {
            fold = found[i];
            if (fold.LastLineIndex >= line && fold.LastLineIndex > fold.FirstLineIndex && !IsClosed(TextNode.GetLine(root, fold.FirstLineIndex).End))
            {
                return true;
            }
        }

        fold = default;
        return false;
    }

    /// <summary>Gets whether a part whose first line ends at a place is folded.</summary>
    public bool IsClosed(int start) => FindClosed(start) is var index && index < _closed.Count && _closed[index].Start == start;

    /// <summary>Folds a part.</summary>
    /// <returns>Whether it was open, and there are not too many.</returns>
    public bool Close(ClosedFold fold)
    {
        var index = FindClosed(fold.Start);
        if (_closed.Count >= MaxClosed || (index < _closed.Count && _closed[index].Start == fold.Start))
        {
            return false;
        }

        _closed.Insert(index, fold);
        return true;
    }

    /// <summary>Opens a part.</summary>
    /// <param name="index">Its index in <see cref="Closed"/>.</param>
    public void Open(int index) => _closed.RemoveAt(index);

    /// <summary>Finds the first part that is folded and does not begin before a place.</summary>
    private int FindClosed(int start)
    {
        var (first, end) = (0, _closed.Count);
        while (first < end)
        {
            var middle = (first + end) / 2;
            (first, end) = _closed[middle].Start < start ? (middle + 1, end) : (first, middle);
        }

        return first;
    }

    private int FindIndex(int line)
    {
        var (first, end) = (0, _found.Count);
        while (first < end)
        {
            var middle = (first + end) / 2;
            (first, end) = _found[middle].FirstLineIndex < line ? (middle + 1, end) : (first, middle);
        }

        return first;
    }

    private void MoveFound(ReadOnlySpan<TextChange> changes)
    {
        foreach (ref readonly var change in changes)
        {
            if (change.LineDelta == 0)
            {
                continue;
            }

            foreach (ref var fold in CollectionsMarshal.AsSpan(_found))
            {
                fold = new TextFold(Move(fold.FirstLineIndex, change), Move(fold.LastLineIndex, change));
            }
        }

        static int Move(int line, in TextChange change)
            => line >= change.FirstLineIndex + change.OldLineCount ? line + change.LineDelta : Math.Min(line, change.FirstLineIndex + change.NewLineCount - 1);
    }
}

/// <summary>A part of the text that is folded.</summary>
/// <param name="Start">The end of the line that is still seen.</param>
/// <param name="End">The end of the last line that is not.</param>
internal readonly record struct ClosedFold(int Start, int End);
