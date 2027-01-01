// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using XenoAtom.UI.Helpers;

namespace XenoAtom.UI.Controls;

/// <summary>
/// The items of another source that match a filter, in another order. It keeps one number for each. After changes it compares only the items that they have touched, and tells the list what has
/// changed in it, so that the rows keep their place.
/// </summary>
/// <remarks>
/// <para>
/// Items that are equal for the order stay in the order of the source. With groups, each one begins with a row for its header. The numbers of the items are kept without the headers, and only what
/// the list asks for and hears counts rows.
/// </para>
/// <para>
/// With another query all items are looked at. When they are very many, <see cref="ItemsArranging{T}"/> does this in parts. Until it has the result, the former items stay in their former order:
/// those that have gone go, and new ones wait.
/// </para>
/// </remarks>
internal sealed class ViewedItems<T>(ItemsSource<T> source) : ItemsSource<T>
{
    /// <summary>Up to so many items are arranged at once, in the frame in which somebody asks for it.</summary>
    public const int MostAtOnce = 10_000;

    // With more changes than this nobody can follow what goes where, and the rows are found again by their keys.
    private const int MostChanges = 64;

    // With more places in the source that have changed, or more changes that wait for a result, it is faster to begin anew.
    private const int MostRuns = 4096;

    // So few are looked for one by one.
    private const int FewMarks = 32;

    // What stands for an item that has gone, until it is taken out.
    private const int Gone = int.MinValue;

    // The index in the source of each item that is shown.
    private readonly List<int> _shown = [];

    // For the items of the source after some changes: where they were before, in parts that have stayed together.
    private readonly List<SourceRun> _runs = [];

    // The places of those that are shown and may have another value, and then what goes out and comes in.
    private readonly List<int> _marks = [];
    private readonly List<int> _removed = [];
    private readonly List<int> _replaced = [];
    private readonly List<int> _added = [];
    private readonly List<ListChange> _changes = [];
    private bool _hasManyChanges;

    // The groups in their order, and after some changes the number of items before each one, and the row of its header.
    private readonly List<ListGroup> _groups = [];
    private readonly List<int> _starts = [];
    private readonly List<int> _headers = [];
    private ItemSelection<string>? _closed;
    private int _count;

    // A closed group has another number of items, and no row tells of it.
    private bool _hasOtherCount;

    // What is shown, and what somebody wants to see.
    private ItemsQuery<T> _query;
    private ItemsQuery<T> _wanted;
    private bool _isOld = true;
    private int _sourceCount;

    // What finds the wanted items, and what has changed in the source since it has begun. When that is too much, it begins again with its result on the screen.
    private ItemsArranging<T>? _work;
    private readonly List<ListChange> _later = [];
    private bool _isLaterUnknown;
    private State<int>? _result;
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

    /// <summary>Gets whether what is shown is not what was asked for yet.</summary>
    public override bool IsArranging => _work is not null;

    /// <summary>Gets whether the next <see cref="TryGetChanges"/> shows a result that has come late.</summary>
    public bool HasResult => _work is { IsDone: true };

    /// <summary>Gets the index in the source of the item in a row, or -1 for a header.</summary>
    public int GetNumber(int index) => IsHeader(index) ? -1 : _shown[GetItemsBefore(index)];

    /// <summary>Finds an item by its index in the source. With very many items that is much faster than to look for its key, because nobody has to ask them.</summary>
    /// <param name="number">The index in the source.</param>
    /// <param name="item">The item that is there now.</param>
    /// <param name="index">Its row, or that of the header of its closed group, or -1 when it is not shown.</param>
    public bool TryFind(int number, [MaybeNullWhen(false)] out T item, out int index)
    {
        (item, index) = (default, -1);
        if ((uint)number >= (uint)source.Count)
        {
            return false;
        }

        item = source[number];
        var place = _shown.IndexOf(number);
        index = place < 0 ? -1 : GetRow(place);
        return true;
    }

    /// <summary>Gets or sets the application, in whose frames very many items are arranged in parts, or <see langword="null"/> to do everything at once.</summary>
    public Application? Application { get; set; }

    /// <summary>Gets the number of items up to which they are arranged at once. A test takes another one.</summary>
    public int AtOnce { get; init; } = MostAtOnce;

    /// <summary>Says which items are there. The next <see cref="TryGetChanges"/> looks at them.</summary>
    /// <param name="query">The query.</param>
    /// <param name="closed">The names of the groups that show only their header, or <see langword="null"/>.</param>
    public void Set(in ItemsQuery<T> query, ItemSelection<string>? closed)
    {
        _closed = closed;
        if (query != _wanted)
        {
            if (_work is not null && query with { Version = 0 } != _wanted with { Version = 0 })
            {
                // Nobody wants to see its result any more. With only another version it is still nearer to what is wanted than what is there.
                Stop();
            }

            (_wanted, _isOld) = (query, true);
        }
    }

    /// <summary>Shows all items of the source for now. It is for a list that has shown them itself until somebody has sorted it.</summary>
    public void ShowAll()
    {
        _sourceCount = source.Count;
        CollectionsMarshal.SetCount(_shown, _sourceCount);
        var shown = CollectionsMarshal.AsSpan(_shown);
        for (var i = 0; i < shown.Length; i++)
        {
            shown[i] = i;
        }
    }

    /// <summary>Gives up what was not ready yet. Who asks for the items later begins it again.</summary>
    public void Stop()
    {
        _isOld |= _work is not null;
        _work?.Dispose();
        _work = null;
        _later.Clear();
        _isLaterUnknown = false;
    }

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        var isKnown = source.TryGetChanges(ref _sourcePosition, out var news);
        _ = _closed?.Keys;
        if (source.Count > AtOnce)
        {
            _ = (_result ??= new State<int>(0)).Value;
        }

        // The filter and the order are code of the app. What they read is not what the list depends on, and after an error everything is looked at again.
        using var untracked = Run.Untracked();
        var wasOld = _isOld;
        _isOld = true;
        _hasOtherCount = _hasManyChanges = false;
        _changes.Clear();
        _starts.Clear();
        _headers.Clear();
        try
        {
            isKnown = Update(isKnown, news, wasOld);
        }
        catch
        {
            // Without all groups nobody can say which row is a header.
            Stop();
            _groups.Clear();
            _shown.RemoveAll(number => number < 0 || number >= source.Count);
            throw;
        }

        var (start, row) = (0, 0);
        foreach (var group in _groups)
        {
            _starts.Add(start);
            _headers.Add(row);
            (start, row) = (start + group.Count, row + 1 + group.ShownCount);
        }

        if (!isKnown)
        {
            _changes.Clear();
        }

        _count = row;
        _isOld = false;
        _position += isKnown && _changes.Count == 0 && !_hasOtherCount ? 0 : 1;
        position = _position;
        changes = CollectionsMarshal.AsSpan(_changes);
        return isKnown;
    }

    /// <summary>Brings up to date what is shown.</summary>
    /// <param name="isKnown">Whether the changes of the source are known.</param>
    /// <param name="news">The changes of the source.</param>
    /// <param name="isOld">Whether something else is wanted than what was shown, or looked for, the last time.</param>
    /// <returns>Whether the changes of the list are known.</returns>
    private bool Update(bool isKnown, ReadOnlySpan<ListChange> news, bool isOld)
    {
        var isAtOnce = Application is null || source.Count <= AtOnce;
        if (_work is not null)
        {
            _isLaterUnknown |= isOld || !isKnown || _later.Count + news.Length > MostRuns;
            if (!_isLaterUnknown)
            {
                _later.AddRange(news);
            }

            if (isAtOnce && !_work.IsDone)
            {
                // Nearly all items have gone, so nobody has to wait for the others.
                Stop();
                isOld = true;
            }
        }
        else if (!isOld && !(isKnown && TryFollow(news, isArranged: true)))
        {
            (isKnown, isOld) = (false, true);
        }

        if (_work is null)
        {
            if (!isOld)
            {
                return TryTurnGroups() && !_hasManyChanges;
            }

            if (isAtOnce)
            {
                ArrangeNow();
                return false;
            }

            Begin();
        }

        if (_work!.IsDone)
        {
            TakeWork(isAtOnce);
            return false;
        }

        // Until then the former items stay, as far as they are still there.
        if (!isKnown || !TryFollow(news, isArranged: false))
        {
            KeepWhatIsThere();
            return false;
        }

        return TryTurnGroups() && !_hasManyChanges;
    }

    private void ArrangeNow()
    {
        using var work = new ItemsArranging<T>(source, _wanted);
        work.Run();
        Take(work);
    }

    private void Begin()
    {
        _later.Clear();
        _isLaterUnknown = false;
        _work = new ItemsArranging<T>(source, _wanted);
        _work.Start(Application!, () => _result!.Value = _result.Peek() + 1);
    }

    /// <summary>Shows a result that has come late, with what has changed since.</summary>
    /// <param name="isAtOnce">Whether nobody has to wait any more, because most items have gone, or because no window shows them.</param>
    private void TakeWork(bool isAtOnce)
    {
        using var work = _work!;
        _work = null;
        Take(work);
        if (_isLaterUnknown || !TryFollow(CollectionsMarshal.AsSpan(_later), isArranged: true))
        {
            KeepWhatIsThere();
            if (isAtOnce)
            {
                ArrangeNow();
            }
            else
            {
                Begin();
            }
        }

        _later.Clear();
    }

    private void Take(ItemsArranging<T> work)
    {
        var numbers = work.Numbers;
        _query = work.Query;
        _sourceCount = work.SourceCount;
        _shown.Clear();
        _shown.AddRange(numbers);
        _groups.Clear();
        foreach (var (name, count) in work.Groups)
        {
            _groups.Add(CreateGroup(name, count));
        }
    }

    /// <summary>After changes that nobody knows, the numbers can stand for other items. Those of no item go.</summary>
    private void KeepWhatIsThere()
    {
        var count = _sourceCount = source.Count;
        var (kept, start, end) = (0, 0, 0);
        if (_groups.Count == 0)
        {
            CollectionsMarshal.SetCount(_shown, Keep(0, _shown.Count));
            return;
        }

        for (var i = 0; i < _groups.Count; i++)
        {
            (start, end) = (end, end + _groups[i].Count);
            var before = kept;
            kept += Keep(start, end);
            _groups[i] = _groups[i] with { Count = kept - before };
        }

        _groups.RemoveAll(static group => group.Count == 0);
        CollectionsMarshal.SetCount(_shown, kept);

        int Keep(int from, int to)
        {
            var items = CollectionsMarshal.AsSpan(_shown);
            var place = kept;
            for (var i = from; i < to; i++)
            {
                if (items[i] >= 0 && items[i] < count)
                {
                    items[place++] = items[i];
                }
            }

            return place - kept;
        }
    }

    private ListGroup CreateGroup(string name, int count) => new(name, count) { IsClosed = _closed?.Contains(name) == true };

    /// <summary>Hides the items of the groups that somebody has closed, and shows those of the others. All items stay where they are.</summary>
    /// <returns>Whether the list can follow. Otherwise all rows can be other ones.</returns>
    private bool TryTurnGroups()
    {
        var row = 0;
        foreach (ref var group in CollectionsMarshal.AsSpan(_groups))
        {
            row++;
            if (_closed?.Contains(group.Name) == true != group.IsClosed)
            {
                group = group with { IsClosed = !group.IsClosed };
                Add(new ListChange(group.IsClosed ? ListChangeKind.Remove : ListChangeKind.Insert, row, group.Count, 0));
            }

            row += group.ShownCount;
        }

        return !_hasManyChanges;
    }

    /// <summary>Takes changes of the source, and brings the items that they have touched to their places.</summary>
    /// <param name="news">The changes.</param>
    /// <param name="isArranged">Whether what is shown matches the query. Otherwise new items wait, and the others stay where they are.</param>
    /// <returns>Whether that was possible. Otherwise what is shown can be anything.</returns>
    private bool TryFollow(ReadOnlySpan<ListChange> news, bool isArranged)
    {
        if (news.IsEmpty)
        {
            return true;
        }

        var before = _sourceCount;
        if (!TryFindRuns(news) || _sourceCount != source.Count || (isArranged && IsTooMuch()))
        {
            return false;
        }

        _marks.Clear();
        _removed.Clear();
        _replaced.Clear();
        _added.Clear();
        MoveNumbers(before, isArranged);
        if (isArranged)
        {
            LookAgain();
            foreach (var (old, start, count, _) in _runs)
            {
                for (var i = start; old < 0 && i < start + count; i++)
                {
                    if (IsShown(i))
                    {
                        _added.Add(i);
                    }
                }
            }
        }
        else
        {
            _replaced.AddRange(_marks);
        }

        if (_groups.Count == 0 && _replaced.Count == 0 && _removed is [var from] && _added is [var number] && _shown[from] == ~number)
        {
            // One item has another place.
            _shown.RemoveAt(from);
            var place = FindPlace(number, 0);
            _shown.Insert(place, number);
            Tell(new ListChange(ListChangeKind.Move, place, 1, from));
            Tell(new ListChange(ListChangeKind.Replace, place, 1, 0));
            return true;
        }

        TakeOut();
        foreach (var place in _replaced)
        {
            Tell(new ListChange(ListChangeKind.Replace, place, 1, 0));
        }

        PutIn();
        return !isArranged || _query.GroupOrder is null || AreGroupsInOrder();
    }

    /// <summary>Gets whether so many items have to be looked at that this takes longer than a frame has time.</summary>
    private bool IsTooMuch()
    {
        var count = 0;
        foreach (var run in _runs)
        {
            count += run.IsTouched ? run.Count : 0;
        }

        return count > AtOnce && Application is not null;
    }

    /// <summary>Finds where the items of the source were before some changes.</summary>
    /// <returns>Whether they are in few enough parts.</returns>
    private bool TryFindRuns(ReadOnlySpan<ListChange> news)
    {
        // First only the numbers: an item can be asked for when all changes are known, because the source has only what is there after the last one.
        _runs.Clear();
        _runs.Add(new SourceRun(0, 0, _sourceCount, IsTouched: false));
        foreach (var change in news)
        {
            var (index, count) = (change.Index, change.Count);
            switch (change.Kind)
            {
                case ListChangeKind.Insert:
                    _runs.Insert(Split(index), new SourceRun(-1, 0, count, IsTouched: true));
                    _sourceCount += count;
                    break;
                case ListChangeKind.Remove:
                    var removed = Split(index);
                    _runs.RemoveRange(removed, Split(index + count) - removed);
                    _sourceCount -= count;
                    break;
                case ListChangeKind.Move:
                    var (first, end) = (Split(change.OldIndex), Split(change.OldIndex + count));
                    SourceRun[] moved = [.. _runs[first..end]];
                    _runs.RemoveRange(first, end - first);
                    Touch(moved);
                    _runs.InsertRange(Split(index), moved);
                    break;
                default:
                    // A split makes the list longer, so the span comes after both.
                    var (start, after) = (Split(index), Split(index + count));
                    Touch(CollectionsMarshal.AsSpan(_runs)[start..after]);
                    break;
            }

            if (_runs.Count > MostRuns)
            {
                return false;
            }
        }

        var next = 0;
        foreach (ref var run in CollectionsMarshal.AsSpan(_runs))
        {
            run = run with { Start = next };
            next += run.Count;
        }

        return true;

        static void Touch(Span<SourceRun> runs)
        {
            foreach (ref var run in runs)
            {
                run = run with { IsTouched = true };
            }
        }

        // Makes a run begin at an index, and gets its number.
        int Split(int index)
        {
            var start = 0;
            for (var i = 0; i < _runs.Count; i++)
            {
                if (start == index)
                {
                    return i;
                }

                var run = _runs[i];
                if (index < start + run.Count)
                {
                    var count = index - start;
                    _runs[i] = run with { Count = count };
                    _runs.Insert(i + 1, run with { Old = run.Old < 0 ? -1 : run.Old + count, Count = run.Count - count });
                    return i + 1;
                }

                start += run.Count;
            }

            return _runs.Count;
        }
    }

    /// <summary>Gives the items that are shown their new numbers, and finds those that have gone, and those that may have another value.</summary>
    /// <param name="count">How many items the source had before.</param>
    /// <param name="isArranged">Whether an item that was hidden, and is not any more, comes in.</param>
    private void MoveNumbers(int count, bool isArranged)
    {
        var (isSame, known, touched) = (true, 0, 0);
        foreach (var run in _runs)
        {
            if (run.Old >= 0)
            {
                isSame &= run.Old == run.Start;
                known += run.Count;
                touched += run.IsTouched ? run.Count : 0;
            }
        }

        if (isSame && known == count && touched <= FewMarks)
        {
            // All have their number still: items have come at the end, or a few have another value.
            foreach (var (old, start, length, isTouched) in _runs)
            {
                for (var i = start; old >= 0 && isTouched && i < start + length; i++)
                {
                    if (_shown.IndexOf(i) is >= 0 and var place)
                    {
                        _marks.Add(place);
                    }
                    else if (isArranged && IsShown(i))
                    {
                        _added.Add(i);
                    }
                }
            }

            _marks.Sort();
            return;
        }

        // The new number of each old one, or -1 for one that has gone. One that was touched has its number below that.
        using var buffer = new PooledBuffer<int>(count);
        var numbers = buffer.Span;
        numbers.Fill(-1);
        foreach (var (old, start, length, isTouched) in _runs)
        {
            for (var i = 0; old >= 0 && i < length; i++)
            {
                numbers[old + i] = isTouched ? -2 - (start + i) : start + i;
            }
        }

        var shown = CollectionsMarshal.AsSpan(_shown);
        for (var place = 0; place < shown.Length; place++)
        {
            var number = numbers[shown[place]];
            if (number < 0)
            {
                if (number == -1)
                {
                    _removed.Add(place);
                    number = Gone;
                }
                else
                {
                    _marks.Add(place);
                    numbers[shown[place]] = -1;
                    number = -2 - number;
                }
            }

            shown[place] = number;
        }

        // What was touched and has its number still was hidden. With its new value it may be shown.
        foreach (var (old, start, length, isTouched) in _runs)
        {
            for (var i = 0; isArranged && isTouched && old >= 0 && i < length; i++)
            {
                if (numbers[old + i] != -1 && IsShown(start + i))
                {
                    _added.Add(start + i);
                }
            }
        }
    }

    /// <summary>Looks at the items that were there before and have been touched. One that is at another place now goes out and comes in again.</summary>
    private void LookAgain()
    {
        if (_marks.Count == 0)
        {
            return;
        }

        // What goes out has the complement of its number until it is taken out.
        var shown = CollectionsMarshal.AsSpan(_shown);

        // The next place of each with an item that nobody has touched. From the last one on, so nothing is looked at twice.
        using var buffer = new PooledBuffer<int>(_marks.Count);
        var nexts = buffer.Span;
        for (var i = _marks.Count - 1; i >= 0; i--)
        {
            var next = _marks[i] + 1;
            while (next < shown.Length && shown[next] < 0)
            {
                next++;
            }

            nexts[i] = i + 1 < _marks.Count && next == _marks[i + 1] ? nexts[i + 1] : next;
        }

        var (kept, last, group, groupEnd) = (-1, -1, 0, _groups.Count > 0 ? _groups[0].Count : 0);
        for (var i = 0; i < _marks.Count; i++)
        {
            var place = _marks[i];
            for (var before = place - 1; before > last; before--)
            {
                if (shown[before] >= 0)
                {
                    kept = before;
                    break;
                }
            }

            while (_groups.Count > 0 && place >= groupEnd)
            {
                groupEnd += _groups[++group].Count;
            }

            last = place;
            var number = shown[place];
            var isShown = IsShown(number);
            if (isShown
                && (_groups.Count == 0 || _groups[group].Name == GetName(_query.Group!, source[number]))
                && (kept < 0 || Compare(shown[kept], number) < 0)
                && (nexts[i] == shown.Length || Compare(number, shown[nexts[i]]) < 0))
            {
                kept = place;
                _replaced.Add(place);
                continue;
            }

            shown[place] = ~number;
            _removed.Add(place);
            if (isShown)
            {
                _added.Add(number);
            }
        }

        _removed.Sort();
    }

    /// <summary>Takes out what has gone, from the last one on, so the places before are still right.</summary>
    private void TakeOut()
    {
        if (_removed.Count == 0)
        {
            return;
        }

        for (var i = _removed.Count - 1; i >= 0; i--)
        {
            var end = i;
            while (i > 0 && _removed[i - 1] == _removed[i] - 1)
            {
                i--;
            }

            Tell(new ListChange(ListChangeKind.Remove, _removed[i], end - i + 1, 0));
        }

        // The places of those that are replaced are counted without the others.
        var shown = CollectionsMarshal.AsSpan(_shown);
        var gone = 0;
        foreach (ref var place in CollectionsMarshal.AsSpan(_replaced))
        {
            while (gone < _removed.Count && _removed[gone] < place)
            {
                gone++;
            }

            place -= gone;
        }

        var kept = _removed[0];
        for (var i = 0; i < _removed.Count; i++)
        {
            var start = _removed[i] + 1;
            var end = i + 1 < _removed.Count ? _removed[i + 1] : shown.Length;
            shown[start..end].CopyTo(shown[kept..]);
            kept += end - start;
        }

        CollectionsMarshal.SetCount(_shown, kept);
    }

    /// <summary>Brings new items, and those that were taken out, to their places.</summary>
    private void PutIn()
    {
        if (_added.Count == 0)
        {
            return;
        }

        var added = CollectionsMarshal.AsSpan(_added);
        if (added.Length > 1)
        {
            // Items come in each frame of a log, so this must not make a delegate.
            using var sort = new PartialSort<ByOrder>(added.Length);
            var order = new ByOrder(this);
            sort.Begin();
            added.CopyTo(sort.Numbers);
            sort.TryRun(ref order, WorkLimit.None);
            sort.Numbers.CopyTo(added);
        }

        // The place of each is found without the others, and then they are put in from the last one on, so nothing moves twice.
        using var buffer = new PooledBuffer<int>(added.Length);
        var places = buffer.Span;
        for (var i = 0; i < added.Length; i++)
        {
            places[i] = FindPlace(added[i], i == 0 ? 0 : places[i - 1]);
        }

        var end = _shown.Count;
        CollectionsMarshal.SetCount(_shown, end + added.Length);
        var shown = CollectionsMarshal.AsSpan(_shown);
        for (var i = added.Length - 1; i >= 0; i--)
        {
            shown[places[i]..end].CopyTo(shown[(places[i] + i + 1)..]);
            shown[places[i] + i] = added[i];
            end = places[i];
        }

        for (var i = 0; i < added.Length; i++)
        {
            Tell(new ListChange(ListChangeKind.Insert, places[i] + i, 1, 0));
        }
    }

    /// <summary>Gets whether the groups are still in order. It can come from the items themselves, so one that comes or goes can change it for all.</summary>
    private bool AreGroupsInOrder()
    {
        for (var i = 1; i < _groups.Count; i++)
        {
            if (_query.CompareNames(_groups[i - 1].Name, _groups[i].Name) >= 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Finds the place of an item among those that are shown, from one on.</summary>
    private int FindPlace(int number, int start)
    {
        var end = _shown.Count;
        if (end > start && Compare(_shown[^1], number) < 0)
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
    private void Tell(in ListChange change)
    {
        if (_groups.Count > 0 || (_query.Group is not null && change.Kind == ListChangeKind.Insert))
        {
            TellRows(change);
        }
        else
        {
            Add(change);
        }
    }

    private void TellRows(in ListChange change)
    {
        // The group, the number of items before it, and the row of its header.
        var (group, start, row) = (0, 0, 0);
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                {
                    var name = GetName(_query.Group!, source[_shown[change.Index]]);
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
                        AddItems(change with { Index = row + 1 + change.Index - start }, _groups[group]);
                        return;
                    }

                    var added = CreateGroup(name, 1);
                    _groups.Insert(group, added);
                    Add(new ListChange(ListChangeKind.Insert, row, 1 + added.ShownCount, 0));
                    return;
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
                            Add(new ListChange(ListChangeKind.Remove, row, 1 + old.ShownCount, 0));
                        }
                        else
                        {
                            _groups[group] = old with { Count = old.Count - count };
                            AddItems(new ListChange(ListChangeKind.Remove, row + 1 + first - start, count, 0), old);
                        }

                        if (first == change.Index)
                        {
                            return;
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

                AddItems(change with { Index = row + 1 + change.Index - start }, _groups[group]);
                return;
        }

        void GoOn()
        {
            (start, row) = (start + _groups[group].Count, row + 1 + _groups[group].ShownCount);
            group++;
        }
    }

    /// <summary>Tells of a change of some items in a group, which have no rows while it is closed.</summary>
    private void AddItems(in ListChange change, in ListGroup group)
    {
        if (group.IsClosed)
        {
            _hasOtherCount = true;
            return;
        }

        Add(change);
    }

    private void Add(in ListChange change)
    {
        if (change.Kind != ListChangeKind.Remove && change.Kind != ListChangeKind.Move && _changes.Count > 0 && _changes[^1] is var last && last.Kind == change.Kind && last.Index + last.Count == change.Index)
        {
            _changes[^1] = last with { Count = last.Count + change.Count };
            return;
        }

        _hasManyChanges |= _changes.Count == MostChanges;
        if (!_hasManyChanges)
        {
            _changes.Add(change);
        }
    }

    private bool IsShown(int number) => _query.Filter?.Invoke(source[number]) != false;

    private int Compare(int a, int b)
    {
        if (_query.Group is { } getName && _query.CompareNames(GetName(getName, source[a]), GetName(getName, source[b])) is not 0 and var groups)
        {
            return groups;
        }

        return _query.Order?.Invoke(source[a], source[b]) is { } order and not 0 ? order : a.CompareTo(b);
    }

    /// <summary>Gets the name of the group of an item.</summary>
    internal static string GetName(Func<T, string> getName, T item) => getName(item) ?? throw new InvalidOperationException($"An item has no group: {item}.");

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

    /// <summary>Some items of the source that were beside each other before, and still are.</summary>
    /// <param name="Old">The index of the first one before, or -1 for new ones.</param>
    /// <param name="Start">The index of the first one now.</param>
    /// <param name="Count">How many they are.</param>
    /// <param name="IsTouched">Whether they can have another value, or another place among those that are equal.</param>
    private readonly record struct SourceRun(int Old, int Start, int Count, bool IsTouched);

    /// <summary>Compares the items of the source with two numbers.</summary>
    private readonly struct ByOrder(ViewedItems<T> items) : IComparer<int>
    {
        public int Compare(int a, int b) => items.Compare(a, b);
    }
}
