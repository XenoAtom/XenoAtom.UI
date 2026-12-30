// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The items of another source that match a filter, in another order. It keeps one number for each. After some changes it looks only at the items that they have touched, and tells the list what
/// has changed in it, so that the rows keep their place. After many, and with another query, it begins anew.
/// </summary>
/// <remarks>Items that are equal for the order stay in the order of the source.</remarks>
internal sealed class ViewedItems<T>(ItemsSource<T> source) : ItemsSource<T>
{
    // Above this it is faster to begin anew, and nobody can follow what goes where.
    private const int MostChanges = 64;

    // The index in the source of each item that is shown.
    private readonly List<int> _shown = [];

    // Which items of the source have to be looked at, and whether they were there before.
    private readonly List<(int Start, int End, bool WasThere)> _touched = [];
    private readonly List<int> _again = [];
    private readonly List<ListChange> _changes = [];
    private ItemsQuery<T> _query;
    private bool _isOld = true;
    private int _sourceCount;
    private long _sourcePosition;
    private long _position;

    /// <inheritdoc/>
    public override int Count => _shown.Count;

    /// <inheritdoc/>
    public override T this[int index] => source[_shown[index]];

    /// <summary>Says which items are there. The next <see cref="TryGetChanges"/> looks at them.</summary>
    public void Set(in ItemsQuery<T> query)
    {
        if (query != _query)
        {
            (_query, _isOld) = (query, true);
        }
    }

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        var isKnown = source.TryGetChanges(ref _sourcePosition, out var news);

        // The filter and the order are code of the app. What they read is not what the list depends on, and after an error everything is looked at again.
        using var untracked = Run.Untracked();
        var wasOld = _isOld;
        _isOld = true;
        _changes.Clear();
        isKnown = isKnown && !wasOld && TryFollow(news);
        if (!isKnown)
        {
            _changes.Clear();
            Begin();
        }

        _isOld = false;
        _position += isKnown && _changes.Count == 0 ? 0 : 1;
        position = _position;
        changes = CollectionsMarshal.AsSpan(_changes);
        return isKnown;
    }

    private void Begin()
    {
        _shown.Clear();
        var count = _sourceCount = source.Count;
        if (_query.Order is null)
        {
            for (var i = 0; i < count; i++)
            {
                if (IsShown(i))
                {
                    _shown.Add(i);
                }
            }

            return;
        }

        // The items beside each other: a sort asks for each of them many times.
        var items = ArrayPool<T>.Shared.Rent(count);
        try
        {
            for (var i = 0; i < count; i++)
            {
                items[i] = source[i];
                if (_query.Filter?.Invoke(items[i]) != false)
                {
                    _shown.Add(i);
                }
            }

            CollectionsMarshal.AsSpan(_shown).Sort(new Comparer(items, _query.Order));
        }
        finally
        {
            // Also what is no longer used by the app must not live on here.
            Array.Clear(items, 0, count);
            ArrayPool<T>.Shared.Return(items);
        }
    }

    /// <summary>Takes some changes of the source.</summary>
    /// <returns>Whether that was possible. Otherwise what is shown can be anything.</returns>
    private bool TryFollow(ReadOnlySpan<ListChange> news)
    {
        _touched.Clear();
        foreach (var change in news)
        {
            // First only the numbers: an item can be asked for when all changes are known, because the source has only what is there after the last one.
            if (!TryMove(change))
            {
                return false;
            }
        }

        _again.Clear();
        foreach (var (start, end, wasThere) in _touched)
        {
            if (wasThere && (end - start > MostChanges || !TryLookAgain(start, end)))
            {
                return false;
            }
        }

        if (!TryPlaceAgain())
        {
            return false;
        }

        foreach (var (start, end, wasThere) in _touched)
        {
            for (var i = start; !wasThere && i < end; i++)
            {
                if (IsShown(i) && !TryInsert(i))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool TryMove(in ListChange change)
    {
        var (index, count) = (change.Index, change.Count);
        var shown = CollectionsMarshal.AsSpan(_shown);
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                if (index < _sourceCount)
                {
                    foreach (ref var number in shown)
                    {
                        number += number >= index ? count : 0;
                    }
                }

                _sourceCount += count;
                return TryTouch(change, wasThere: false);
            case ListChangeKind.Remove:
                if (!TryRemove(index, index + count))
                {
                    return false;
                }

                if (index + count < _sourceCount)
                {
                    foreach (ref var number in CollectionsMarshal.AsSpan(_shown))
                    {
                        number -= number >= index ? count : 0;
                    }
                }

                _sourceCount -= count;
                return TryTouch(change, wasThere: false);
            case ListChangeKind.Move when count <= MostChanges:
                foreach (ref var number in shown)
                {
                    number = ItemRows.MoveIndex(number, change);
                }

                return TryTouch(change, wasThere: true);
            case ListChangeKind.Replace:
                return TryTouch(change, wasThere: true);
            default:
                return false;
        }
    }

    /// <summary>Remembers the items of a change, and where those of the changes before are now.</summary>
    private bool TryTouch(in ListChange change, bool wasThere)
    {
        var (index, count) = (change.Index, change.Count);
        for (var i = _touched.Count - 1; i >= 0; i--)
        {
            var (start, end, isOld) = _touched[i];
            switch (change.Kind)
            {
                case ListChangeKind.Insert when end > index && start < index:
                    // It comes between those that wait. The part after it goes on alone.
                    _touched[i] = (start, index, isOld);
                    _touched.Add((index + count, end + count, isOld));
                    continue;
                case ListChangeKind.Insert when start >= index:
                    (start, end) = (start + count, end + count);
                    break;
                case ListChangeKind.Remove:
                    (start, end) = (Move(start), Move(end));
                    break;
                case ListChangeKind.Move:
                    // It is rare that something moves together with other changes.
                    return false;
                case ListChangeKind.Replace when start < index + count && end > index:
                    if (start <= index && end >= index + count)
                    {
                        return true;
                    }

                    return false;
            }

            if (start >= end)
            {
                _touched.RemoveAt(i);
                continue;
            }

            _touched[i] = (start, end, isOld);
        }

        if (change.Kind == ListChangeKind.Remove)
        {
            return true;
        }

        if (_touched.Count > 0 && _touched[^1] is var (from, to, wasLast) && to == index && wasLast == wasThere)
        {
            _touched[^1] = (from, to + count, wasThere);
            return true;
        }

        _touched.Add((index, index + count, wasThere));
        return _touched.Count <= MostChanges;

        int Move(int place) => place <= index ? place : Math.Max(index, place - count);
    }

    /// <summary>Takes out the items of the source from one index to another.</summary>
    private bool TryRemove(int first, int end)
    {
        for (var i = _shown.Count - 1; i >= 0; i--)
        {
            if (_shown[i] < first || _shown[i] >= end)
            {
                if (_query.Order is null && _touched.Count == 0 && _shown[i] < first)
                {
                    // They are in the order of the source.
                    break;
                }

                continue;
            }

            var last = i;
            while (i > 0 && _shown[i - 1] >= first && _shown[i - 1] < end)
            {
                i--;
            }

            _shown.RemoveRange(i, last - i + 1);
            if (!TryTell(new ListChange(ListChangeKind.Remove, i, last - i + 1, 0)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Looks whether items that were there before still match the filter.</summary>
    private bool TryLookAgain(int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            var (place, isShown) = (_shown.IndexOf(i), IsShown(i));
            if (place >= 0 && !isShown)
            {
                _shown.RemoveAt(place);
                if (!TryTell(new ListChange(ListChangeKind.Remove, place, 1, 0)))
                {
                    return false;
                }
            }
            else if (isShown)
            {
                _again.Add(i);
            }
        }

        return _again.Count <= MostChanges;
    }

    /// <summary>Brings the items to their place that were there before and have changed.</summary>
    private bool TryPlaceAgain()
    {
        var isInOrder = true;
        foreach (var number in _again)
        {
            var place = _shown.IndexOf(number);
            isInOrder &= place >= 0 && (place == 0 || Compare(_shown[place - 1], number) < 0) && (place == _shown.Count - 1 || Compare(number, _shown[place + 1]) < 0);
        }

        if (isInOrder)
        {
            foreach (var number in _again)
            {
                if (!TryTell(new ListChange(ListChangeKind.Replace, _shown.IndexOf(number), 1, 0)))
                {
                    return false;
                }
            }

            return true;
        }

        if (_again is [var only] && _shown.IndexOf(only) is >= 0 and var old)
        {
            _shown.RemoveAt(old);
            var place = FindPlace(only);
            _shown.Insert(place, only);
            return TryTell(new ListChange(ListChangeKind.Move, place, 1, old)) && TryTell(new ListChange(ListChangeKind.Replace, place, 1, 0));
        }

        // All of them go first, because the others are in order only without them.
        foreach (var number in _again)
        {
            if (_shown.IndexOf(number) is >= 0 and var place)
            {
                _shown.RemoveAt(place);
                if (!TryTell(new ListChange(ListChangeKind.Remove, place, 1, 0)))
                {
                    return false;
                }
            }
        }

        foreach (var number in _again)
        {
            if (!TryInsert(number))
            {
                return false;
            }
        }

        return true;
    }

    private bool TryInsert(int number)
    {
        var place = FindPlace(number);
        _shown.Insert(place, number);
        return TryTell(new ListChange(ListChangeKind.Insert, place, 1, 0));
    }

    private int FindPlace(int number)
    {
        var (start, end) = (0, _shown.Count);
        if (end > 0 && Compare(_shown[^1], number) < 0)
        {
            // What comes at the end of the source mostly comes at the end here.
            return end;
        }

        while (start < end)
        {
            var middle = (start + end) / 2;
            (start, end) = Compare(_shown[middle], number) < 0 ? (middle + 1, end) : (start, middle);
        }

        return start;
    }

    private bool TryTell(in ListChange change)
    {
        if (change.Kind == ListChangeKind.Insert && _changes.Count > 0 && _changes[^1] is { Kind: ListChangeKind.Insert } last && last.Index + last.Count == change.Index)
        {
            _changes[^1] = last with { Count = last.Count + change.Count };
            return true;
        }

        _changes.Add(change);
        return _changes.Count <= MostChanges;
    }

    private bool IsShown(int number) => _query.Filter?.Invoke(source[number]) != false;

    private int Compare(int a, int b) => _query.Order?.Invoke(source[a], source[b]) is { } order and not 0 ? order : a.CompareTo(b);

    private readonly struct Comparer(T[] items, Comparison<T> order) : IComparer<int>
    {
        public int Compare(int a, int b) => order(items[a], items[b]) is not 0 and var result ? result : a.CompareTo(b);
    }
}
