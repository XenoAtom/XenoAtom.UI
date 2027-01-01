// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The items of another source that match a filter, in another order. It keeps one number for each. After some changes it looks only at the items that they have touched, and tells the list what
/// has changed in it, so that the rows keep their place. After many, and with another query, it begins anew.
/// </summary>
/// <remarks>
/// Items that are equal for the order stay in the order of the source. With groups, each one begins with a row for its header. The numbers of the items are kept without the headers, and only what
/// the list asks for and hears counts rows.
/// </remarks>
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

    // The groups in their order, and after some changes the number of items before each one, and the row of its header.
    private readonly List<ListGroup> _groups = [];
    private readonly List<int> _starts = [];
    private readonly List<int> _headers = [];
    private ItemSelection<string>? _closed;
    private int _count;

    // A closed group has another number of items, and no row tells of it.
    private bool _hasOtherCount;
    private ItemsQuery<T> _query;
    private bool _isOld = true;
    private int _sourceCount;
    private long _sourcePosition;
    private long _position;

    /// <inheritdoc/>
    public override int Count => _groups.Count == 0 ? _shown.Count : _count;

    /// <inheritdoc/>
    public override int ItemCount => _shown.Count;

    /// <inheritdoc/>
    public override T this[int index] => source[_shown[GetItemsBefore(index)]];

    /// <inheritdoc/>
    public override T GetItem(int item) => source[_shown[item]];

    /// <inheritdoc/>
    public override bool IsHeader(int index) => _groups.Count > 0 && _headers[FindGroupIndex(index)] == index;

    /// <inheritdoc/>
    public override bool IsLoaded(int index) => !IsHeader(index);

    /// <inheritdoc/>
    public override int FindHeader(string name)
    {
        for (var i = 0; i < _groups.Count; i++)
        {
            if (_groups[i].Name == name)
            {
                return _headers[i];
            }
        }

        return -1;
    }

    /// <inheritdoc/>
    public override (ListGroup Group, int First, int End)? FindGroup(int index)
    {
        if (_groups.Count == 0)
        {
            return null;
        }

        var group = FindGroupIndex(index);
        var first = _headers[group];
        return (_groups[group], first, first + 1 + _groups[group].ShownCount);
    }

    /// <inheritdoc/>
    public override int GetItemsBefore(int index) => _groups.Count == 0 ? index : FindGroupIndex(index) is var group && _headers[group] == index ? _starts[group] : _starts[group] + index - _headers[group] - 1;

    /// <inheritdoc/>
    public override int GetRow(int item)
    {
        if (_groups.Count == 0)
        {
            return item;
        }

        var found = _starts.BinarySearch(item);
        var group = found >= 0 ? found : ~found - 1;
        return _groups[group].IsClosed ? _headers[group] : _headers[group] + 1 + item - _starts[group];
    }

    /// <summary>Says which items are there. The next <see cref="TryGetChanges"/> looks at them.</summary>
    /// <param name="query">The query.</param>
    /// <param name="closed">The names of the groups that show only their header, or <see langword="null"/>.</param>
    public void Set(in ItemsQuery<T> query, ItemSelection<string>? closed)
    {
        _closed = closed;
        if (query != _query)
        {
            (_query, _isOld) = (query, true);
        }
    }

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        var isKnown = source.TryGetChanges(ref _sourcePosition, out var news);
        _ = _closed?.Keys;

        // The filter and the order are code of the app. What they read is not what the list depends on, and after an error everything is looked at again.
        using var untracked = Run.Untracked();
        var wasOld = _isOld;
        _isOld = true;
        _hasOtherCount = false;
        _changes.Clear();
        _starts.Clear();
        _headers.Clear();
        try
        {
            isKnown = isKnown && !wasOld && TryFollow(news);
            if (!isKnown)
            {
                _changes.Clear();
                Begin();
            }
            else if (!TryTurnGroups())
            {
                _changes.Clear();
                isKnown = false;
            }
        }
        catch
        {
            // Without all groups nobody can say which row is a header.
            _groups.Clear();
            throw;
        }

        var (start, row) = (0, 0);
        foreach (var group in _groups)
        {
            _starts.Add(start);
            _headers.Add(row);
            (start, row) = (start + group.Count, row + 1 + group.ShownCount);
        }

        _count = row;
        _isOld = false;
        _position += isKnown && _changes.Count == 0 && !_hasOtherCount ? 0 : 1;
        position = _position;
        changes = CollectionsMarshal.AsSpan(_changes);
        return isKnown;
    }

    private ListGroup CreateGroup(string name, int count) => new(name, count) { IsClosed = _closed?.Contains(name) == true };

    /// <summary>Hides the items of the groups that somebody has closed, and shows those of the others. All items stay where they are.</summary>
    /// <returns>Whether the list can follow. Otherwise all rows can be other ones.</returns>
    private bool TryTurnGroups()
    {
        var (row, isKnown) = (0, true);
        foreach (ref var group in CollectionsMarshal.AsSpan(_groups))
        {
            row++;
            if (_closed?.Contains(group.Name) == true != group.IsClosed)
            {
                group = group with { IsClosed = !group.IsClosed };
                isKnown = isKnown && TryAdd(new ListChange(group.IsClosed ? ListChangeKind.Remove : ListChangeKind.Insert, row, group.Count, 0));
            }

            row += group.ShownCount;
        }

        return isKnown;
    }

    private void Begin()
    {
        _shown.Clear();
        _groups.Clear();
        var count = _sourceCount = source.Count;
        if (_query is { Order: null, Group: null })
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

            if (_query.Group is { } getName)
            {
                BeginGroups(items, getName);
                return;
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

    /// <summary>Puts the items of each group together, and sorts only within the groups.</summary>
    private void BeginGroups(T[] items, Func<T, string> getName)
    {
        // Many items have few groups, so a name is looked for only once for each item, and only the names of the groups are compared.
        var members = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        foreach (var number in _shown)
        {
            var name = GetName(getName, items[number]);
            if (!members.TryGetValue(name, out var numbers))
            {
                members.Add(name, numbers = []);
            }

            numbers.Add(number);
        }

        string[] names = [.. members.Keys];
        names.AsSpan().Sort(CompareNames);
        _shown.Clear();
        foreach (var name in names)
        {
            var numbers = members[name];
            if (_query.Order is { } order)
            {
                CollectionsMarshal.AsSpan(numbers).Sort(new Comparer(items, order));
            }

            _groups.Add(CreateGroup(name, numbers.Count));
            _shown.AddRange(numbers);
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

        return _query.GroupOrder is null || AreGroupsInOrder();
    }

    /// <summary>Gets whether the groups are still in order. It can come from the items themselves, so one that comes or goes can change it for all.</summary>
    private bool AreGroupsInOrder()
    {
        for (var i = 1; i < _groups.Count; i++)
        {
            if (CompareNames(_groups[i - 1].Name, _groups[i].Name) >= 0)
            {
                return false;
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
                if (_query is { Order: null, Group: null } && _touched.Count == 0 && _shown[i] < first)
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
            isInOrder &= place >= 0 && IsInItsGroup(place) && (place == 0 || Compare(_shown[place - 1], number) < 0) && (place == _shown.Count - 1 || Compare(number, _shown[place + 1]) < 0);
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

        if (_groups.Count == 0 && _again is [var only] && _shown.IndexOf(only) is >= 0 and var old)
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

    /// <summary>Tells the list of a change of the items, in rows. That a header has another number of items it finds by itself.</summary>
    private bool TryTell(in ListChange change) => _query.Group is { } getName ? TryTellRows(change, getName) : TryAdd(change);

    private bool TryTellRows(in ListChange change, Func<T, string> getName)
    {
        // The group, the number of items before it, and the row of its header.
        var (group, start, row) = (0, 0, 0);
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                {
                    var name = GetName(getName, source[_shown[change.Index]]);
                    while (group < _groups.Count && start + _groups[group].Count < change.Index)
                    {
                        GoOn();
                    }

                    // Between two groups it belongs to one of them, or to a new one.
                    if (group < _groups.Count && _groups[group].Name != name && start + _groups[group].Count == change.Index)
                    {
                        GoOn();
                    }

                    if (group < _groups.Count && _groups[group].Name == name)
                    {
                        _groups[group] = _groups[group] with { Count = _groups[group].Count + 1 };
                        return TryAddItems(change with { Index = row + 1 + change.Index - start }, _groups[group]);
                    }

                    var added = CreateGroup(name, 1);
                    _groups.Insert(group, added);
                    return TryAdd(new ListChange(ListChangeKind.Insert, row, 1 + added.ShownCount, 0));
                }

            case ListChangeKind.Remove:
                {
                    // From the last group on, so the rows before are still where they were.
                    var end = change.Index + change.Count;
                    while (start + _groups[group].Count < end)
                    {
                        GoOn();
                    }

                    while (true)
                    {
                        var (first, old) = (Math.Max(start, change.Index), _groups[group]);
                        var count = end - first;
                        if (count == old.Count)
                        {
                            _groups.RemoveAt(group);
                            if (!TryAdd(new ListChange(ListChangeKind.Remove, row, 1 + old.ShownCount, 0)))
                            {
                                return false;
                            }
                        }
                        else
                        {
                            _groups[group] = old with { Count = old.Count - count };
                            if (!TryAddItems(new ListChange(ListChangeKind.Remove, row + 1 + first - start, count, 0), old))
                            {
                                return false;
                            }
                        }

                        if (first == change.Index)
                        {
                            return true;
                        }

                        end = start;
                        group--;
                        (start, row) = (start - _groups[group].Count, row - 1 - _groups[group].ShownCount);
                    }
                }

            default:
                // It has stayed in its group.
                while (start + _groups[group].Count <= change.Index)
                {
                    GoOn();
                }

                return TryAddItems(change with { Index = row + 1 + change.Index - start }, _groups[group]);
        }

        void GoOn()
        {
            (start, row) = (start + _groups[group].Count, row + 1 + _groups[group].ShownCount);
            group++;
        }
    }

    /// <summary>Tells of a change of some items in a group, which have no rows while it is closed.</summary>
    private bool TryAddItems(in ListChange change, in ListGroup group)
    {
        _hasOtherCount |= group.IsClosed;
        return group.IsClosed || TryAdd(change);
    }

    /// <summary>Gets whether an item still has the name of the group in which it is.</summary>
    private bool IsInItsGroup(int place)
    {
        if (_query.Group is not { } getName)
        {
            return true;
        }

        var (group, start) = (0, 0);
        while (start + _groups[group].Count <= place)
        {
            start += _groups[group++].Count;
        }

        return _groups[group].Name == GetName(getName, source[_shown[place]]);
    }

    private bool TryAdd(in ListChange change)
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

    private int Compare(int a, int b)
    {
        if (_query.Group is { } getName && CompareNames(GetName(getName, source[a]), GetName(getName, source[b])) is not 0 and var groups)
        {
            return groups;
        }

        return _query.Order?.Invoke(source[a], source[b]) is { } order and not 0 ? order : a.CompareTo(b);
    }

    /// <summary>Two names that are only the same for the language are two groups.</summary>
    private int CompareNames(string a, string b)
        => a == b ? 0 : (_query.GroupOrder?.Invoke(a, b) ?? string.Compare(a, b, _query.Language, CompareOptions.IgnoreCase)) is not 0 and var order ? order : string.CompareOrdinal(a, b);

    private static string GetName(Func<T, string> getName, T item) => getName(item) ?? throw new InvalidOperationException($"An item has no group: {item}.");

    /// <summary>Finds the group of a row.</summary>
    private int FindGroupIndex(int index)
    {
        var (first, end) = (0, _groups.Count);
        while (end - first > 1)
        {
            var middle = (first + end) / 2;
            (first, end) = _headers[middle] <= index ? (middle, end) : (first, middle);
        }

        return first;
    }

    private readonly struct Comparer(T[] items, Comparison<T>? order) : IComparer<int>
    {
        public int Compare(int a, int b) => order?.Invoke(items[a], items[b]) is { } result and not 0 ? result : a.CompareTo(b);
    }
}
