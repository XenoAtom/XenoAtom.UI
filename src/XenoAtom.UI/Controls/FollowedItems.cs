// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// Knows which item of a list is which while the app writes into them one after the other. A write can put another object in the place of an item, give it another key, take it out and put it in again
/// elsewhere, and add others, such as a line of a log.
/// </summary>
internal sealed class FollowedItems<T, TKey>
    where TKey : notnull
{
    private const int New = -1;

    private readonly Func<T, TKey> _getKey;
    private readonly IEqualityComparer<TKey> _comparer;

    // For each item its number and its key. A place whose item was replaced has the negative number of the one that was there, until it is known what it has.
    private readonly List<(int Number, TKey Key)> _places;
    private readonly List<(int Number, TKey Key)> _gone = [];
    private readonly List<int> _new = [];
    private long _position;
    private int _next;
    private int _shift;

    public FollowedItems(BindableList<T> list, Func<T, TKey> getKey, IEqualityComparer<TKey> comparer)
    {
        (List, _getKey, _comparer) = (list, getKey, comparer);
        _places = new List<(int, TKey)>(list.Count);
        _ = list.TryGetChanges(ref _position, out _);
        foreach (var item in list)
        {
            _places.Add((_next++, getKey(item)));
        }
    }

    public BindableList<T> List { get; }

    /// <summary>Gets the number of an item, by which <see cref="Find"/> finds it later.</summary>
    public int GetNumber(int index)
    {
        _ = Follow(New, null);
        var (number, key) = _places[index];
        if (number == New)
        {
            number = _next++;
            _places[index] = (number, key);
        }

        return number;
    }

    /// <summary>Finds an item by its number.</summary>
    /// <returns>Where it is in the list, or -1 when it has gone.</returns>
    public int Find(int number)
    {
        // Most are as far from their first place as the last one.
        _ = Follow(New, null);
        var start = Math.Clamp(number + _shift, 0, Math.Max(0, _places.Count - 1));
        for (var i = 0; i <= Math.Max(start, _places.Count - 1 - start); i++)
        {
            var at = start + i < _places.Count && _places[start + i].Number == number ? start + i : start - i >= 0 && start - i < _places.Count && _places[start - i].Number == number ? start - i : -1;
            if (at >= 0)
            {
                _shift = at - number;
                return at;
            }
        }

        return -1;
    }

    /// <summary>Takes over what the app has done to the list.</summary>
    /// <param name="written">The number of the item into which something was written. It can have another key now.</param>
    /// <param name="hasValue">Gets whether an item has the value that was written.</param>
    /// <returns>Whether it is known where the written item is, or that it has gone.</returns>
    public bool Follow(int written, Func<T, bool>? hasValue)
    {
        var before = _position;
        if (!List.TryGetChanges(ref _position, out var changes))
        {
            // Too much has changed. Only the keys tell which item is which.
            _gone.AddRange(_places.Where(static place => place.Number >= 0));
            _places.Clear();
            _places.AddRange(Enumerable.Repeat((New, default(TKey)!), List.Count));
            return Match(0, _places.Count, written, hasValue);
        }

        if (_position == before)
        {
            TakeKey(written);
            return true;
        }

        // Only what is between the first and the last change can be new.
        var (first, behind) = (int.MaxValue, int.MaxValue);
        foreach (var (kind, at, count, old) in changes)
        {
            first = Math.Min(first, Math.Min(at, old));
            switch (kind)
            {
                case ListChangeKind.Insert:
                    _places.InsertRange(at, Enumerable.Repeat((New, default(TKey)!), count));
                    break;
                case ListChangeKind.Remove:
                    for (var i = at; i < at + count; i++)
                    {
                        Leave(_places[i]);
                    }

                    _places.RemoveRange(at, count);
                    behind = Math.Min(behind, _places.Count - at);
                    continue;
                case ListChangeKind.Replace:
                    for (var i = at; i < at + count; i++)
                    {
                        // The number of the first one that was there stays.
                        var number = _places[i].Number;
                        Leave(_places[i]);
                        _places[i] = (number >= 0 ? -2 - number : number, default!);
                    }

                    break;
                case ListChangeKind.Move:
                    var moved = _places.GetRange(old, count);
                    _places.RemoveRange(old, count);
                    _places.InsertRange(at, moved);
                    behind = Math.Min(behind, _places.Count - old - count);
                    break;
            }

            behind = Math.Min(behind, _places.Count - at - count);
        }

        return Match(first, _places.Count - behind, written, hasValue);

        void Leave((int Number, TKey Key) place)
        {
            if (place.Number >= 0)
            {
                _gone.Add(place);
            }
        }
    }

    /// <summary>Finds out what the new items of a part of the list are.</summary>
    private bool Match(int first, int end, int written, Func<T, bool>? hasValue)
    {
        for (var i = first; i < end; i++)
        {
            if (_places[i].Number < 0)
            {
                _new.Add(i);
            }
        }

        // First those with the same key: the app has put another object in the place of an item, or has brought it to another place.
        MatchKeys();

        // Then those that are still at their place, and have another key.
        for (var i = _new.Count - 1; i >= 0; i--)
        {
            var at = _new[i];
            if (_places[at].Number < New && TryTake(-2 - _places[at].Number))
            {
                _places[at] = (-2 - _places[at].Number, _getKey(List[at]));
                _new.RemoveAt(i);
            }
        }

        // The written one can be somewhere else with another key. Only its value tells it from others that are new.
        var (isKnown, found) = (true, -1);
        if (_new.Count > 0 && hasValue is not null && IsGone(written))
        {
            foreach (var at in _new)
            {
                if (hasValue(List[at]))
                {
                    (isKnown, found) = (found < 0, at);
                    if (!isKnown)
                    {
                        break;
                    }
                }
            }

            isKnown &= found >= 0;
        }

        foreach (var at in _new)
        {
            _places[at] = (at == found && isKnown ? written : New, _getKey(List[at]));
        }

        _new.Clear();
        _gone.Clear();
        TakeKey(written);
        return isKnown;
    }

    private void MatchKeys()
    {
        if ((long)_gone.Count * _new.Count <= 1024)
        {
            for (var i = 0; i < _new.Count; i++)
            {
                var key = _getKey(List[_new[i]]);
                var index = _gone.FindIndex(place => _comparer.Equals(place.Key, key));
                if (index >= 0)
                {
                    _places[_new[i]] = (_gone[index].Number, key);
                    _gone.RemoveAt(index);
                    _new.RemoveAt(i--);
                }
            }

            return;
        }

        var byKey = new Dictionary<TKey, Queue<int>>(_comparer);
        foreach (var (number, key) in _gone)
        {
            if (!byKey.TryGetValue(key, out var numbers))
            {
                byKey.Add(key, numbers = new Queue<int>());
            }

            numbers.Enqueue(number);
        }

        var taken = new HashSet<int>();
        _new.RemoveAll(at =>
        {
            var key = _getKey(List[at]);
            if (!byKey.TryGetValue(key, out var numbers) || !numbers.TryDequeue(out var number))
            {
                return false;
            }

            _places[at] = (number, key);
            return taken.Add(number);
        });
        _gone.RemoveAll(place => taken.Contains(place.Number));
    }

    private bool IsGone(int number) => _gone.Exists(place => place.Number == number);

    private bool TryTake(int number)
    {
        var index = _gone.FindIndex(place => place.Number == number);
        if (index < 0)
        {
            return false;
        }

        _gone.RemoveAt(index);
        return true;
    }

    /// <summary>An object can have another key without a word of its list.</summary>
    private void TakeKey(int written)
    {
        if (written >= 0 && written + _shift is >= 0 and var at && at < _places.Count && _places[at].Number == written)
        {
            _places[at] = (written, _getKey(List[at]));
        }
    }
}
