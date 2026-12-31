// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;
using XenoAtom.Drawing.Text;

namespace XenoAtom.UI.Text;

/// <summary>
/// The carets of an editor, each with its selection, in the order of the text. Those that touch each other become one. One of them is the main one: an input method writes there,
/// and the view follows it. It knows no pixel.
/// </summary>
internal sealed class EditorCarets
{
    /// <summary>More of them help nobody, and each letter would take long.</summary>
    internal const int MaxCount = 10_000;

    private readonly List<EditorSelection> _items = [new EditorSelection(0)];

    // Where up and down come from, for each caret, or nothing while no caret has moved this way.
    private readonly List<double> _columns = [];
    private int _main;

    /// <summary>Gets the carets, the first one in the text first. There is always one.</summary>
    public ReadOnlySpan<EditorSelection> Items => CollectionsMarshal.AsSpan(_items);

    public int Count => _items.Count;

    public int MainIndex => _main;

    /// <summary>Gets the main caret.</summary>
    public EditorSelection Main => _items[_main];

    /// <summary>Gets a number that changes with the carets.</summary>
    public int Version { get; private set; }

    /// <summary>Gets whether a selection has text.</summary>
    public bool HasSelection
    {
        get
        {
            foreach (var item in Items)
            {
                if (!item.IsEmpty)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets how many characters are selected.</summary>
    public int SelectedLength
    {
        get
        {
            var length = 0;
            foreach (var item in Items)
            {
                length += item.Length;
            }

            return length;
        }
    }

    /// <summary>Gets where up and down come from, or <see cref="double.NaN"/>.</summary>
    public double GetColumn(int index) => index < _columns.Count ? _columns[index] : double.NaN;

    /// <summary>Leaves one caret.</summary>
    /// <returns>Whether this is a change.</returns>
    public bool Set(EditorSelection selection) => Set([selection], 0);

    /// <summary>Replaces all carets.</summary>
    /// <param name="selections">The carets, in any order. At least one.</param>
    /// <param name="main">The main one of them.</param>
    /// <param name="columns">Where up and down come from, for each of them, or nothing.</param>
    /// <returns>Whether this is a change.</returns>
    public bool Set(ReadOnlySpan<EditorSelection> selections, int main, ReadOnlySpan<double> columns = default)
    {
        ArgumentOutOfRangeException.ThrowIfZero(selections.Length, nameof(selections));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)main, (uint)selections.Length, nameof(main));
        if (selections.Length > MaxCount)
        {
            // The main one stays.
            var first = Math.Clamp(main - (MaxCount / 2), 0, selections.Length - MaxCount);
            selections = selections.Slice(first, MaxCount);
            columns = columns.IsEmpty ? columns : columns.Slice(first, MaxCount);
            main -= first;
        }

        var isSame = main == _main && selections.SequenceEqual(Items);
        if (!isSame)
        {
            // They can be a part of the list itself.
            CollectionsMarshal.SetCount(_items, Math.Max(_items.Count, selections.Length));
            selections.CopyTo(CollectionsMarshal.AsSpan(_items));
            CollectionsMarshal.SetCount(_items, selections.Length);
            _main = main;
        }

        CollectionsMarshal.SetCount(_columns, columns.Length);
        columns.CopyTo(CollectionsMarshal.AsSpan(_columns));
        if (!isSame)
        {
            Arrange();
            Version++;
        }

        return !isSame;
    }

    /// <summary>Adds a caret, which becomes the main one.</summary>
    /// <returns><see langword="false"/> when there are too many.</returns>
    public bool Add(EditorSelection selection)
    {
        if (_items.Count == MaxCount)
        {
            return false;
        }

        _columns.Clear();
        _items.Add(selection);
        _main = _items.Count - 1;
        Arrange();
        Version++;
        return true;
    }

    /// <summary>Takes a caret away. The last one stays.</summary>
    public void RemoveAt(int index)
    {
        if (_items.Count > 1)
        {
            _items.RemoveAt(index);
            _columns.Clear();
            _main = Math.Min(_main > index ? _main - 1 : _main, _items.Count - 1);
            Version++;
        }
    }

    /// <summary>Changes the main caret and leaves the others.</summary>
    public void SetMain(EditorSelection selection)
    {
        if (_items[_main] != selection)
        {
            _items[_main] = selection;
            _columns.Clear();
            Arrange();
            Version++;
        }
    }

    /// <summary>Follows changes of the text that have come from somewhere else.</summary>
    /// <returns>Whether a caret has another place.</returns>
    public bool Apply(ReadOnlySpan<TextChange> changes)
    {
        var hasMoved = false;
        foreach (ref var item in CollectionsMarshal.AsSpan(_items))
        {
            var moved = item;
            foreach (ref readonly var change in changes)
            {
                // What somebody else writes at the caret comes before it, and does not become a part of a selection.
                var (start, end) = (change.Move(moved.Start, staysBefore: false), change.Move(moved.End, staysBefore: !moved.IsEmpty));
                end = Math.Max(start, end);
                var isBackward = moved.Caret.Index < moved.Anchor;
                moved = new EditorSelection(isBackward ? end : start, moved.Caret with { Index = isBackward ? start : end });
            }

            hasMoved |= moved != item;
            item = moved;
        }

        if (hasMoved)
        {
            _columns.Clear();
            Arrange();
            Version++;
        }

        return hasMoved;
    }

    /// <summary>Takes the carets out of the characters, after a change has made one of two parts, such as a line break of <c>\r</c> and <c>\n</c>. One beyond the end goes to the end.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Whether a caret has another place.</returns>
    public bool Settle<T>(T text)
        where T : ICharacterSource
    {
        var hasMoved = false;
        foreach (ref var item in CollectionsMarshal.AsSpan(_items))
        {
            var caret = TextCharacters.FindStart(text, item.Caret.Index);
            var settled = new EditorSelection(item.IsEmpty ? caret : TextCharacters.FindStart(text, item.Anchor), item.Caret with { Index = caret });
            hasMoved |= settled != item;
            item = settled;
        }

        if (hasMoved)
        {
            _columns.Clear();
            Arrange();
            Version++;
        }

        return hasMoved;
    }

    /// <summary>Brings the carets into the order of the text, and joins those that touch.</summary>
    private void Arrange()
    {
        var items = CollectionsMarshal.AsSpan(_items);
        var isSorted = true;
        for (var i = 1; i < items.Length && isSorted; i++)
        {
            isSorted = items[i - 1].Start <= items[i].Start;
        }

        if (!isSorted)
        {
            // Two with the same place become one, so the main one is found again by its value.
            var main = items[_main];
            if (_columns.Count == items.Length)
            {
                items.Sort(CollectionsMarshal.AsSpan(_columns), Compare);
            }
            else
            {
                items.Sort(Compare);
            }

            _main = items.IndexOf(main);
        }

        var count = 1;
        for (var i = 1; i < items.Length; i++)
        {
            var (last, next) = (items[count - 1], items[i]);
            var touches = next.Start < last.End || (next.Start == last.End && (next.IsEmpty || last.IsEmpty));
            if (!touches)
            {
                items[count] = next;
                _main = _main == i ? count : _main;
                if (_columns.Count == items.Length)
                {
                    _columns[count] = _columns[i];
                }

                count++;
                continue;
            }

            // It goes into the direction of the one with a text.
            var isMain = _main == i || _main == count - 1;
            var (start, end) = (last.Start, Math.Max(last.End, next.End));
            var giver = last.IsEmpty ? next : last;
            items[count - 1] = giver.Start == start && giver.End == end ? giver
                : giver.Caret.Index < giver.Anchor ? new EditorSelection(end, new TextPosition(start)) : new EditorSelection(start, new TextPosition(end) { IsAfterPrevious = true });
            _main = isMain ? count - 1 : _main;
        }

        if (count < items.Length)
        {
            if (_columns.Count == items.Length)
            {
                CollectionsMarshal.SetCount(_columns, count);
            }

            CollectionsMarshal.SetCount(_items, count);
        }

        static int Compare(EditorSelection a, EditorSelection b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End);
    }
}
