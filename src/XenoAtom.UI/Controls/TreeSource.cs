// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>What a tree asks its control.</summary>
internal interface ITreeOwner<T, TKey>
    where TKey : notnull
{
    /// <summary>Gets which items are open.</summary>
    ItemSelection<TKey> Expanded { get; }

    /// <summary>Gets which items of each level are there, and in which order.</summary>
    ItemsQuery<T> LevelQuery { get; }

    /// <summary>Gets the row of the current item as it was before the last changes, or -1.</summary>
    int LastCurrent { get; }

    TKey GetKey(T item);

    /// <summary>Gets the key that the item of a row had before the last changes, when the control knows it.</summary>
    bool TryGetLastKey(int lastRow, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out TKey key);

    /// <summary>Called in the middle of a write: the rows have to be found again.</summary>
    void OnTouched();

    /// <summary>An item has another key now, and is still the same.</summary>
    void OnKeyChanged(TKey old, TKey key);

    /// <summary>Gets whether the control wants to know which items go when one around them closes.</summary>
    bool WantsHidden { get; }

    /// <summary>An item goes, because one around it closes. Nothing can be changed now.</summary>
    void OnHidden(TKey key);
}

/// <summary>
/// The items of a tree as the rows of a list: those that are in no other one, and what is in each open one below it.
/// </summary>
/// <remarks>
/// <para>
/// Nothing is kept for a row. Each open item has a <see cref="Branch"/> with the number of its children and those of them that are open, in their order. So a row is found by going down from the roots,
/// and an item with a million children costs as much as one with three, until somebody looks at them.
/// </para>
/// <para>Each branch is a run that hears of its own list. After a change only this list is looked at, and the rows of all others stay.</para>
/// </remarks>
internal sealed class TreeSource<T, TKey>(TreeItems<T> roots, Func<T, TreeItems<T>> getChildren) : ItemsSource<T>
    where TKey : notnull
{
    // Above this it is faster to begin anew, and nobody can follow what goes where.
    private const int MostChanges = 64;

    // So deep is no tree but one that goes in circles.
    private const int MostLevels = 1000;

    // So many new items are looked at one by one, whatever else is known of them.
    private const int FewItems = 10_000;

    private readonly List<ListChange> _changes = [];
    private readonly List<Branch> _touched = [];
    private readonly List<Branch> _work = [];

    // Memory that is used again: what a branch has heard, which of its items have to be looked at, and the branches that come and go.
    private readonly List<ListChange> _news = [];
    private readonly List<(int Start, int End, bool WasThere)> _again = [];
    private readonly List<(int Start, int End, bool WasThere)> _pieces = [];
    private readonly List<Branch> _moved = [];

    // How many rows there are on each level.
    private readonly List<int> _levels = [];

    private ITreeOwner<T, TKey> _owner = null!;
    private Branch? _root;
    private ItemsQuery<T> _query;
    private ItemSelection<TKey>? _expanded;
    private int _expandedVersion;
    private Spot? _toggled;
    private bool _isOld = true;
    private bool _isLive;
    private bool _hasMany;
    private long _position;

    // It is another one when a row can be at another place. Items that come later for rows that are there already change nothing of it.
    private int _structure;

    // The keys that are open. When two items have the same one for a moment and one of them closes, it can miss a key, but it never has one too many.
    private HashSet<TKey>? _openKeys;
    private int _pagedCount;

    // The rows beside each other that were found the last time. Who asks for one mostly asks for the next one then.
    private (int First, int End, Branch? Branch, int Child) _found;

    // Whether all pages around the current item are other ones now, so nobody knows where it is.
    private bool _missesCurrent;

    // The item that takes the place of the current one, when that has gone.
    private Spot? _current;

    /// <inheritdoc/>
    public override int Count => _root?.Rows ?? 0;

    /// <inheritdoc/>
    public override T this[int index] => GetItem(Find(index));

    /// <inheritdoc/>
    public override bool IsPaged => _pagedCount > 0 || roots.Paged is not null;

    /// <inheritdoc/>
    public override bool CanMissCurrent => _missesCurrent;

    /// <inheritdoc/>
    public override bool HasState => roots.Paged is { } paged && (paged.Count is null || paged.Error is not null);

    /// <summary>Gets the deepest level of all rows.</summary>
    public int DeepestLevel => Math.Max(0, _levels.Count - 1);

    /// <summary>Gets the row of the item to which the keys go on when the current one has gone, or -1.</summary>
    public int Successor => _current is { } spot && _root is not null ? GetRow(spot) : -1;

    public void SetOwner(ITreeOwner<T, TKey> owner) => _owner = owner;

    /// <summary>Begins to hear of changes, or ends it. While nobody hears of them, each question looks at all items again, and no list of the app knows the tree.</summary>
    public void Live(bool isLive)
    {
        (_isLive, _isOld) = (isLive, true);
        if (!isLive)
        {
            EndAll();
        }
    }

    /// <inheritdoc/>
    public override bool IsLoaded(int index) => IsLoaded(Find(index));

    /// <inheritdoc/>
    public override bool HasNoItem(int index) => Find(index).IsFailure;

    /// <inheritdoc/>
    public override bool HasFailed(int index) => Find(index) is var spot && (spot.IsFailure || (!IsLoaded(spot) && spot.Branch.View.HasFailed(spot.Child)));

    /// <inheritdoc/>
    public override int FindLoaded(int index)
    {
        while (index < Count)
        {
            var spot = Find(index);
            if (IsLoaded(spot))
            {
                return index;
            }

            var (branch, child) = spot;
            if (child < 0)
            {
                index++;
                continue;
            }

            // An item that is open is known also when its page has gone.
            var next = branch.View.FindLoaded(child);
            var open = branch.FindOpenFrom(child);
            next = open < branch.Open.Count ? Math.Min(next, branch.Open[open].Place) : next;
            index = next < branch.Count ? GetRow(new Spot(branch, next)) : GetStart(branch) + branch.Rows;
        }

        return Count;
    }

    /// <inheritdoc/>
    public override ItemRow CreateWaitingRow(ItemsView list) => new TreeWaitingRow(list);

    /// <inheritdoc/>
    public override Visual CreateState(Func<Func<Visual>?> getEmpty) => new PagedState<T>(roots.Paged!, getEmpty);

    /// <inheritdoc/>
    public override void Need(ReadOnlySpan<ItemRow> rows, bool isShown)
    {
        if (!IsPaged || _root is null)
        {
            return;
        }

        foreach (var row in rows)
        {
            if (row.Bind.Index.Peek() is not (>= 0 and var index) || index >= Count)
            {
                continue;
            }

            var (branch, child) = Find(index);
            if (child < 0)
            {
                continue;
            }

            branch.Need(child);
            if (branch.FindOpen(child) is { Items.Paged: not null } open && open.Count == 0)
            {
                // Somebody sees the open item, but nobody knows yet how many are in it.
                open.Need(0);
            }
        }

        if (isShown && _root.Rows == 0)
        {
            _root.Need(0);
        }

        TellNeed(_root);

        static void TellNeed(Branch branch)
        {
            branch.TellNeed();
            foreach (var open in branch.Open)
            {
                TellNeed(open);
            }
        }
    }

    /// <inheritdoc/>
    public override async Task<IReadOnlyList<T>?> LoadRangeAsync(int start, int count, CancellationToken cancellationToken)
    {
        var (items, end, version) = (new List<T>(), Math.Min(start + count, Count), _structure);
        for (var row = start; row < end;)
        {
            if (Find(row) is var spot && IsLoaded(spot))
            {
                items.Add(GetItem(spot));
                row++;
                continue;
            }

            var (branch, child) = spot;
            if (child < 0)
            {
                // It stands for no item. Who selects a range takes the one around it, which is in the range already or is the nearest one.
                items.Add(branch.Item);
                row++;
                continue;
            }

            // All that are missing beside each other, up to the next one that is open.
            var open = branch.FindOpenFrom(child);
            var most = Math.Min(end - row, (open < branch.Open.Count ? branch.Open[open].Place : branch.Count) - child);
            var missing = 1;
            while (missing < most && !branch.View.IsLoaded(child + missing))
            {
                missing++;
            }

            var loaded = await branch.View.LoadRangeAsync(child, missing, cancellationToken);
            if (loaded is null || loaded.Count != missing || version != _structure)
            {
                return null;
            }

            items.AddRange(loaded);
            row += missing;
        }

        return items;
    }

    /// <summary>Gets how deep a row is.</summary>
    public int GetLevel(int index) => Find(index).Branch.Level;

    /// <summary>Gets the row of the item around one, or -1.</summary>
    public int GetParent(int index) => GetStart(Find(index).Branch) - 1;

    /// <summary>Gets the row after an item and all that is in it.</summary>
    public int GetEnd(int index) => index + 1 + (FindOpen(index)?.Rows ?? 0);

    /// <summary>Gets whether an item is open.</summary>
    public bool IsOpen(int index) => FindOpen(index) is not null;

    /// <summary>Gets what is in an item. For a row without an item it is what the row stands for, which is on its way or could not be read.</summary>
    public TreeItems<T> GetItems(int index)
    {
        var spot = Find(index);
        if (!IsLoaded(spot))
        {
            return spot.Branch.Items;
        }

        // It is code of the app, which has nothing to do with what the one who asks depends on.
        using var untracked = Run.Untracked();
        return spot.Branch.FindOpen(spot.Child)?.Items ?? getChildren(GetItem(spot));
    }

    /// <summary>Gets the list with the item of a row, and its index there, or nothing when it comes from a server.</summary>
    public (BindableList<T>? List, int Index) GetSourcePlace(int index)
        => Find(index) is { IsFailure: false } spot && spot.Branch.Items.List is { } list ? (list, spot.Branch.View is ViewedItems<T> view ? view.GetNumber(spot.Child) : spot.Child) : (null, -1);

    /// <summary>Gets whether some rows have their items from a list. After an item has got another one, the old list is of no use any more.</summary>
    /// <param name="list">The list.</param>
    /// <param name="row">A row that probably has its item from there.</param>
    public bool HasList(BindableList<T> list, int row)
    {
        return (row < Count && ReferenceEquals(Find(row).Branch.Items.List, list)) || (_root is { } root && IsIn(root));

        bool IsIn(Branch branch)
        {
            if (ReferenceEquals(branch.Items.List, list))
            {
                return true;
            }

            foreach (var open in branch.Open)
            {
                if (IsIn(open))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets what is in an item, or for -1 those that are in no other one.</summary>
    public TreeItems<T> GetItemsIn(int parent) => parent < 0 ? roots : GetItems(parent);

    /// <summary>Gets whether the levels show only some of their items, or in another order than their lists.</summary>
    public bool HasQuery => !_query.IsEmpty;

    /// <summary>Gets why a row has no item, or <see langword="null"/> when it is on its way.</summary>
    public Exception? GetError(int index) => Find(index) is var spot && spot.IsFailure ? spot.Branch.Items.Error : spot.Branch.View.HasFailed(spot.Child) ? spot.Branch.Items.Paged?.Error : null;

    /// <summary>Gets whether there is something in an item, or whether nobody knows yet. A run that asks hears of a change.</summary>
    public bool HasChildren(int index) => IsLoaded(index) && GetItems(index).HasAny;

    /// <summary>Gets which one of those beside each other an item is, and how many these are.</summary>
    public (int Index, int Count) GetPlaceInLevel(int index) => Find(index) is { IsFailure: false } spot ? (spot.Child, spot.Branch.Count) : (0, 1);

    /// <summary>Finds an item among those that are in another one.</summary>
    /// <param name="parent">The row of the other one, or -1 for those that are in none.</param>
    /// <param name="key">The key.</param>
    /// <param name="place">Where it is among them, when somebody knows it, and otherwise -1.</param>
    /// <returns>Its row, or -1.</returns>
    public int FindIn(int parent, TKey key, int place = -1)
    {
        if ((parent < 0 ? _root : FindOpen(parent)) is not { } branch)
        {
            return -1;
        }

        var comparer = _owner.Expanded.Comparer;
        if (place >= 0)
        {
            var spot = new Spot(branch, place);
            return place < branch.Count && IsLoaded(spot) && comparer.Equals(_owner.GetKey(GetItem(spot)), key) ? GetRow(spot) : -1;
        }

        foreach (var open in branch.Open)
        {
            if (comparer.Equals(open.Key, key))
            {
                return GetRow(new Spot(branch, open.Place));
            }
        }

        for (var i = branch.View.FindLoaded(0); i < branch.Count; i = branch.View.FindLoaded(i + 1))
        {
            if (comparer.Equals(_owner.GetKey(branch.View[i]), key))
            {
                return GetRow(new Spot(branch, i));
            }
        }

        return -1;
    }

    /// <summary>Asks for the page of an item in another one, and keeps it until somebody has gone to it.</summary>
    /// <param name="parent">The row of the other one, which is open, or -1 for the items that are in none.</param>
    /// <param name="place">Where it is among them.</param>
    /// <returns>The page, or <see langword="null"/> when the item is here, or when the items do not come in pages.</returns>
    public PageHold<T>? Hold(int parent, int place)
        => (parent < 0 ? _root : FindOpen(parent)) is { Items.Paged: { } paged } && !paged.IsLoaded(place) ? new PageHold<T>(paged, place) : null;

    /// <summary>Gets the keys of an item and of all in it that is here and can be opened, open or not.</summary>
    /// <param name="index">The row of the item.</param>
    /// <param name="withEmpty">Whether also those with nothing in them count, or with nothing that has been read yet.</param>
    public List<TKey> GetKeysBelow(int index, bool withEmpty)
    {
        var keys = new List<TKey>();
        if (IsLoaded(index))
        {
            AddKeys(keys, this[index], GetItems(index), GetLevel(index), int.MaxValue, withEmpty);
        }

        return keys;
    }

    /// <summary>Gets the keys of all items down to a level that are here and have something in them.</summary>
    public List<TKey> GetKeysTo(int level)
    {
        var keys = new List<TKey>();
        foreach (var item in roots.GetHere())
        {
            AddKeys(keys, item, getChildren(item), 0, level, withEmpty: false);
        }

        return keys;
    }

    /// <summary>Gets whether the items that are in no other one come in pages. Then the server looks for something, and not the tree.</summary>
    public bool HasPagedRoots => roots.Paged is not null;

    /// <summary>Looks through all items that are here. The run that calls it hears of their changes. What comes in pages is not looked at, and neither is what is in it.</summary>
    /// <param name="search">What somebody looks for.</param>
    /// <param name="filter">What each level shows at most.</param>
    /// <param name="hidden">Gets the items that neither match, nor have one in them or around them that does. What is in them is not told.</param>
    /// <param name="parents">Gets the items around those that match.</param>
    public void Search(Func<T, bool> search, Func<T, bool>? filter, HashSet<TKey> hidden, HashSet<TKey> parents) => Search(roots, search, filter, hidden, parents, 0, isInMatch: false);

    /// <summary>Gives all items that match to a function, open or not. The run that calls it hears of changes in all lists.</summary>
    /// <param name="search">What somebody looks for, or <see langword="null"/>.</param>
    /// <param name="filter">What each level shows at most, or <see langword="null"/>. What is in an item that it hides does not count.</param>
    /// <param name="found">Gets the items.</param>
    /// <exception cref="InvalidOperationException">Some items come in pages.</exception>
    public void Visit(Func<T, bool>? search, Func<T, bool>? filter, Action<T> found) => Visit(roots, search, filter, found, 0);

    private void Visit(TreeItems<T> items, Func<T, bool>? search, Func<T, bool>? filter, Action<T> found, int level)
    {
        if (items.Paged is not null)
        {
            throw new InvalidOperationException($"{_owner} loads items when somebody looks at them, so it has no total of all. Use {nameof(DataGridColumn.Footer)} for what the server says.");
        }

        if (items.List is not { } list)
        {
            return;
        }

        VerifyLevel(level);
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            TreeItems<T> children;
            using (Run.Untracked())
            {
                if (filter is not null && !filter(item))
                {
                    continue;
                }

                if (search is null || search(item))
                {
                    found(item);
                }

                children = getChildren(item);
            }

            if (!children.IsNone)
            {
                Visit(children, search, filter, found, level + 1);
            }
        }
    }

    /// <returns>Whether one of the items or one in them matches.</returns>
    private bool Search(TreeItems<T> items, Func<T, bool> search, Func<T, bool>? filter, HashSet<TKey> hidden, HashSet<TKey> parents, int level, bool isInMatch)
    {
        if (items.List is not { } list)
        {
            return false;
        }

        VerifyLevel(level);
        var hasMatch = false;
        for (var i = 0; i < list.Count; i++)
        {
            var item = list[i];
            bool isMatch;
            TKey key;
            TreeItems<T> children;
            using (Run.Untracked())
            {
                // This is code of the app, and what it reads of an item is no dependency.
                if (filter is not null && !filter(item))
                {
                    continue;
                }

                (isMatch, key, children) = (search(item), _owner.GetKey(item), getChildren(item));
            }

            var hasMatchInside = Search(children, search, filter, hidden, parents, level + 1, isInMatch || isMatch);
            if (hasMatchInside)
            {
                parents.Add(key);
            }
            else if (!isMatch && !isInMatch)
            {
                hidden.Add(key);
            }

            hasMatch |= isMatch || hasMatchInside;
        }

        return hasMatch;
    }

    private void AddKeys(List<TKey> keys, T item, TreeItems<T> children, int level, int end, bool withEmpty)
    {
        if (children.IsNone || level >= end || (!withEmpty && !children.GetHere().Any()))
        {
            return;
        }

        VerifyLevel(level);
        keys.Add(_owner.GetKey(item));
        foreach (var child in children.GetHere())
        {
            AddKeys(keys, child, getChildren(child), level + 1, end, withEmpty);
        }
    }

    /// <summary>Says that the next change of what is open is about this row only.</summary>
    public void Toggles(int index) => _toggled = Find(index);

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes)
    {
        var (query, expanded) = (_owner.LevelQuery, _owner.Expanded);
        _ = expanded.IsEmpty;

        // Keys, the filter and the order are code of the app. What they read is not what the tree depends on, and after an error everything is looked at again.
        using var untracked = Run.Untracked();
        var isKnown = !_isOld && _isLive && query == _query && ReferenceEquals(expanded, _expanded);
        _isOld = true;
        _hasMany = false;
        _changes.Clear();
        _missesCurrent = false;
        _current = _owner.LastCurrent is >= 0 and var last && last < Count ? Find(last) : null;
        if (isKnown)
        {
            Follow(expanded);
        }
        else
        {
            (_query, _expanded) = (query, expanded);
            Begin();
        }

        (_expandedVersion, _toggled, _isOld) = (expanded.Version, null, false);
        isKnown &= !_hasMany;
        _position += isKnown && _changes.Count == 0 ? 0 : 1;
        _structure += isKnown ? 0 : 1;
        position = _position;
        changes = CollectionsMarshal.AsSpan(_changes);
        return isKnown;
    }

    private void Begin()
    {
        EndAll();
        _root = new Branch(this, null, default!, default!, 0, roots);
        Fill(_root);
        _current = null;
        _hasMany = true;
    }

    private void EndAll()
    {
        if (_root is { } root)
        {
            End(root);
        }

        _touched.Clear();
        _levels.Clear();
        (_root, _current, _toggled, _openKeys, _found) = (null, null, null, null, default);
    }

    /// <summary>Takes what has changed since the last time.</summary>
    private void Follow(ItemSelection<TKey> expanded)
    {
        _work.Clear();
        _work.AddRange(_touched);
        _touched.Clear();
        foreach (var branch in _work)
        {
            // The one around it can have taken it away.
            if (!branch.IsDisposed)
            {
                Update(branch);
            }
        }

        if (expanded.Version == _expandedVersion)
        {
            return;
        }

        if (_toggled is { Branch.IsDisposed: false, IsFailure: false } toggled && expanded.Version == _expandedVersion + 1)
        {
            Toggle(toggled, expanded);
            return;
        }

        CloseOthers(_root!, expanded);
        OpenOthers(_root!, expanded);
    }

    /// <summary>Opens or closes an item as somebody wants it.</summary>
    private void Toggle(Spot spot, ItemSelection<TKey> expanded)
    {
        var (branch, child) = spot;
        var open = branch.FindOpen(child);
        var key = open is not null ? open.Key : _owner.GetKey(GetItem(spot));
        if (expanded.Contains(key) == (open is not null))
        {
            return;
        }

        if (open is not null)
        {
            Close(open);
        }
        else
        {
            _again.Clear();
            Open(branch, child, GetItem(spot), key);
        }
    }

    /// <summary>Closes all items that are not open any more, the last ones first, so that the rows before stay where they are.</summary>
    private void CloseOthers(Branch branch, ItemSelection<TKey> expanded)
    {
        var hasMany = false;
        for (var i = branch.Open.Count - 1; i >= 0; i--)
        {
            var open = branch.Open[i];
            if (expanded.Contains(open.Key))
            {
                CloseOthers(open, expanded);
            }
            else if (!_hasMany)
            {
                Close(open);
            }
            else
            {
                // Each one alone would move all behind it.
                hasMany = true;
                Hide(open);
                End(open);
            }
        }

        if (hasMany)
        {
            branch.Open.RemoveAll(static open => open.IsDisposed);
            Recount(branch);
        }
    }

    /// <summary>Opens all items that are open now. What is in them comes as it is.</summary>
    private void OpenOthers(Branch branch, ItemSelection<TKey> expanded)
    {
        if (IsAllOpen(expanded))
        {
            return;
        }

        // Before the new ones, which have looked at their items already.
        for (var i = branch.Open.Count - 1; i >= 0; i--)
        {
            OpenOthers(branch.Open[i], expanded);
        }

        Scan(branch, 0, branch.Count, tells: true);
    }

    /// <summary>Gets whether each key that is open belongs to an item that is open already, so no other one needs to be asked for its key.</summary>
    private bool IsAllOpen(ItemSelection<TKey> expanded) => !expanded.HasAll && expanded.Keys.Count <= (_openKeys?.Count ?? 0);

    /// <summary>Opens those of some items that are open, and are not so yet.</summary>
    private void Scan(Branch branch, int first, int end, bool tells)
    {
        if (AddOpen(branch, first, end, tells) is > 0 and var rows)
        {
            AddRows(branch, rows);
        }
    }

    /// <summary>Opens those of some items that are open, and are not so yet.</summary>
    /// <returns>How many rows have come with them that nobody has counted yet.</returns>
    private int AddOpen(Branch branch, int first, int end, bool tells)
    {
        // Among a few new ones, one can have the key of an item that is open and about to go, such as a folder that the app brings to another one.
        var expanded = _expanded!;
        if (IsAllOpen(expanded) && (end - first > FewItems || expanded.Keys.Count == 0))
        {
            return 0;
        }

        List<Branch>? many = null;
        for (var i = branch.View.FindLoaded(first); i < end; i = branch.View.FindLoaded(i + 1))
        {
            var item = branch.View[i];
            var key = _owner.GetKey(item);
            if (!expanded.Contains(key) || branch.FindOpen(i) is not null)
            {
                continue;
            }

            if (tells && !_hasMany)
            {
                Open(branch, i, item, key);
            }
            else if (getChildren(item) is { IsNone: false } children)
            {
                (many ??= []).Add(Make(branch, i, item, key, children));
            }
        }

        if (many is null)
        {
            return 0;
        }

        // All at once. Each one alone would move all behind it.
        branch.Open.AddRange(many);
        branch.Open.Sort(static (a, b) => a.Place.CompareTo(b.Place));
        branch.ValidStarts = 0;
        var rows = 0;
        foreach (var open in many)
        {
            rows += open.Rows;
        }

        return rows;
    }

    private void Open(Branch branch, int child, T item, TKey key)
    {
        if (getChildren(item) is not { IsNone: false } children)
        {
            return;
        }

        var open = Make(branch, child, item, key, children);
        var index = branch.FindOpenFrom(child);
        branch.Open.Insert(index, open);
        branch.ValidStarts = Math.Min(branch.ValidStarts, index);
        AddRows(branch, open.Rows);
        Tell(ListChangeKind.Insert, GetStart(open), open.Rows);
    }

    /// <summary>Makes what is in an open item, with all that is open in it. The one around it does not know it yet.</summary>
    private Branch Make(Branch parent, int place, T item, TKey key, TreeItems<T> children)
    {
        VerifyLevel(parent.Level + 1);
        var branch = new Branch(this, parent, item, key, place, children);
        Fill(branch);
        return branch;
    }

    private void Close(Branch branch)
    {
        var (row, parent) = (GetStart(branch), branch.Parent!);
        Hide(branch);
        var index = parent.FindOpenFrom(branch.Place);
        parent.Open.RemoveAt(index);
        parent.ValidStarts = Math.Min(parent.ValidStarts, index);
        AddRows(parent, -branch.Rows);
        Tell(ListChangeKind.Remove, row, branch.Rows);
        End(branch);
    }

    /// <summary>What is in an item goes.</summary>
    private void Hide(Branch branch)
    {
        if (_owner.WantsHidden)
        {
            TellHidden(branch);
        }

        if (_current is { } current && IsIn(current.Branch, branch))
        {
            _current = new Spot(branch.Parent!, branch.Place);
        }
    }

    /// <summary>Tells the keys of all items in one that closes. A list in it can have changed since its rows were counted, and then those count that are there now.</summary>
    private void TellHidden(Branch branch)
    {
        var count = branch.View.Count;
        for (var i = branch.View.FindLoaded(0); i < count; i = branch.View.FindLoaded(i + 1))
        {
            _owner.OnHidden(_owner.GetKey(branch.View[i]));
        }

        foreach (var open in branch.Open)
        {
            if (!branch.View.IsLoaded(open.Place))
            {
                // Its page has gone, and its row has not.
                _owner.OnHidden(open.Key);
            }

            TellHidden(open);
        }
    }

    private void VerifyLevel(int level)
    {
        if (level >= MostLevels)
        {
            throw new InvalidOperationException($"{_owner} is more than {MostLevels} levels deep. An item seems to be in itself.");
        }
    }

    /// <summary>Looks at all items of a new branch.</summary>
    private void Fill(Branch branch)
    {
        _ = branch.Update();
        _news.Clear();
        branch.HasFailureRow = branch.HasFailed;
        branch.Count = branch.View.Count;
        branch.Rows = branch.OwnRows;
        CountLevel(branch.Level, branch.OwnRows);
        branch.Rows += AddOpen(branch, 0, branch.Count, tells: false);
    }

    /// <summary>Looks at a list that has changed.</summary>
    private void Update(Branch branch)
    {
        _news.Clear();
        _ = branch.Update();
        if (branch.HasFailed != branch.HasFailureRow)
        {
            var row = GetStart(branch);
            if (!branch.HasFailed && _current is { IsFailure: true } current && ReferenceEquals(current.Branch, branch))
            {
                _current = branch.Parent is { } parent ? new Spot(parent, branch.Place) : null;
            }

            branch.HasFailureRow = branch.HasFailed;
            CountLevel(branch.Level, branch.HasFailed ? 1 : -1);
            AddRows(branch, branch.HasFailed ? 1 : -1);
            Tell(branch.HasFailed ? ListChangeKind.Insert : ListChangeKind.Remove, row, 1);
        }

        if (!branch.IsKnown)
        {
            _news.Clear();
            BeginAgain(branch);
            return;
        }

        // First only the numbers: an item can be asked for when all changes are known, because the list has only what is there after the last one.
        _again.Clear();
        foreach (var change in _news)
        {
            Apply(branch, change);
        }

        _news.Clear();
        foreach (var (start, end, wasThere) in _again)
        {
            LookAgain(branch, start, end, wasThere);
        }
    }

    /// <summary>
    /// Nobody knows what has changed in a list. An item that is open and still there stays so, with what is in it. The list finds the rows again by their keys.
    /// </summary>
    private void BeginAgain(Branch branch)
    {
        _hasMany = true;
        _missesCurrent |= branch.Items.Paged is not null && _current is { } missed && IsIn(missed.Branch, branch);
        var (place, rows) = (_current is { } current && ReferenceEquals(current.Branch, branch) ? current.Child : -1, branch.Rows);
        Dictionary<TKey, Branch>? old = null;
        foreach (var open in branch.Open)
        {
            if (!(old ??= new Dictionary<TKey, Branch>(_expanded!.Comparer)).TryAdd(open.Key, open))
            {
                // Two items had the same key.
                Leave(open);
            }
        }

        branch.Open.Clear();
        branch.ValidStarts = 0;
        CountLevel(branch.Level, branch.View.Count - branch.Count);
        branch.Count = branch.View.Count;
        if (old is not null)
        {
            for (var i = branch.View.FindLoaded(0); i < branch.Count && old.Count > 0; i = branch.View.FindLoaded(i + 1))
            {
                var item = branch.View[i];
                if (!old.Remove(_owner.GetKey(item), out var open))
                {
                    continue;
                }

                if (getChildren(item) == open.Items)
                {
                    (open.Item, open.Place) = (item, i);
                    branch.Open.Add(open);
                }
                else
                {
                    Leave(open);
                }
            }

            foreach (var open in old.Values)
            {
                Leave(open);
            }
        }

        if (place >= 0)
        {
            _current = GetNearest(branch, place);
        }

        Recount(branch, rows);
        Scan(branch, 0, branch.Count, tells: false);

        void Leave(Branch open)
        {
            if (_current is { } inside && IsIn(inside.Branch, open))
            {
                _current = GetNearest(branch, open.Place);
            }

            End(open);
        }
    }

    /// <summary>Takes a change of the numbers, and tells it for the rows.</summary>
    private void Apply(Branch branch, in ListChange change)
    {
        var (index, count) = (change.Index, change.Count);
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
            {
                var row = GetRow(new Spot(branch, index));
                for (var i = branch.FindOpenFrom(index); i < branch.Open.Count; i++)
                {
                    branch.Open[i].Place += count;
                }

                MoveAgain(index, 0, 0, count);
                _again.Add((index, index + count, false));
                if (_current is { IsFailure: false } current && ReferenceEquals(current.Branch, branch) && current.Child >= index)
                {
                    _current = new Spot(branch, current.Child + count);
                }

                SetCount(branch, count, count);
                Tell(ListChangeKind.Insert, row, count);
                break;
            }

            case ListChangeKind.Remove:
            {
                var row = GetRow(new Spot(branch, index));
                var (first, end, rows) = (branch.FindOpenFrom(index), branch.FindOpenFrom(index + count), count);
                for (var i = first; i < end; i++)
                {
                    rows += branch.Open[i].Rows;
                }

                // The one behind it, or before it, or the one around it.
                var place = -1;
                if (_current is { } current && FindChildAround(current, branch) is >= 0 and var child)
                {
                    place = child >= index + count ? child - count : child >= index ? index : child;
                    if (child >= index && child < index + count)
                    {
                        _current = null;
                    }
                }

                for (var i = first; i < end; i++)
                {
                    End(branch.Open[i]);
                }

                branch.Open.RemoveRange(first, end - first);
                branch.ValidStarts = Math.Min(branch.ValidStarts, first);
                for (var i = first; i < branch.Open.Count; i++)
                {
                    branch.Open[i].Place -= count;
                }

                MoveAgain(index, count, 0, 0);
                SetCount(branch, -count, -rows);
                if (place >= 0 && (_current is null || ReferenceEquals(_current.Value.Branch, branch)))
                {
                    _current = GetNearest(branch, place);
                }

                Tell(ListChangeKind.Remove, row, rows);
                break;
            }

            case ListChangeKind.Move:
                Move(branch, change.OldIndex, index, count);
                break;
            case ListChangeKind.Replace:
                _again.Add((index, index + count, true));
                break;
        }
    }

    private void Move(Branch branch, int from, int to, int count)
    {
        var (row, rows) = (GetRow(new Spot(branch, from)), count);
        var (first, end) = (branch.FindOpenFrom(from), branch.FindOpenFrom(from + count));
        _moved.Clear();
        for (var i = first; i < end; i++)
        {
            rows += branch.Open[i].Rows;
            _moved.Add(branch.Open[i]);
        }

        var place = _current is { IsFailure: false } current && ReferenceEquals(current.Branch, branch) ? current.Child : -1;
        branch.Open.RemoveRange(first, _moved.Count);
        foreach (var open in branch.Open)
        {
            open.Place = MovePlace(open.Place);
        }

        foreach (var open in _moved)
        {
            open.Place = MovePlace(open.Place);
        }

        branch.Open.InsertRange(branch.FindOpenFrom(to), _moved);
        _moved.Clear();
        branch.ValidStarts = 0;
        _found = default;
        _current = place >= 0 ? new Spot(branch, MovePlace(place)) : _current;
        MoveAgain(from, count, to, count);
        Tell(ListChangeKind.Move, GetRow(new Spot(branch, to)), rows, row);

        int MovePlace(int old)
        {
            if (old >= from && old < from + count)
            {
                return old - from + to;
            }

            old -= old >= from + count ? count : 0;
            return old + (old >= to ? count : 0);
        }
    }

    /// <summary>The items that have to be looked at are at other places now.</summary>
    /// <param name="from">Where some were taken out.</param>
    /// <param name="removed">How many were.</param>
    /// <param name="to">Where they came in again.</param>
    /// <param name="inserted">How many came in. Without any that were taken out, these are new ones at <paramref name="from"/>.</param>
    private void MoveAgain(int from, int removed, int to, int inserted)
    {
        if (_again.Count == 0)
        {
            return;
        }

        _pieces.Clear();
        foreach (var (start, end, wasThere) in _again)
        {
            // What is before, in and behind the part that was taken out.
            Add(start, Math.Min(end, from), 0);
            if (removed > 0 && inserted > 0)
            {
                Keep(Math.Max(start, from) - from + to, Math.Min(end, from + removed) - from + to);
            }

            Add(Math.Max(start, from + removed), end, removed);

            void Add(int first, int last, int shift)
            {
                (first, last) = (first - shift, last - shift);
                var place = removed > 0 ? to : from;
                if (inserted == 0)
                {
                    Keep(first, last);
                    return;
                }

                Keep(first, Math.Min(last, place));
                Keep(Math.Max(first, place) + inserted, last + inserted);
            }

            void Keep(int first, int last)
            {
                if (first < last)
                {
                    _pieces.Add((first, last, wasThere));
                }
            }
        }

        _again.Clear();
        _again.AddRange(_pieces);
    }

    /// <summary>Looks at items that are new, or that are other objects now.</summary>
    private void LookAgain(Branch branch, int start, int end, bool wasThere)
    {
        if (!wasThere)
        {
            Scan(branch, start, end, tells: true);
            return;
        }

        // Those without rows of their own below them are told together.
        for (var i = start; i < end;)
        {
            var open = branch.FindOpenFrom(i);
            var next = Math.Min(end, open < branch.Open.Count ? branch.Open[open].Place + 1 : end);
            var row = GetRow(new Spot(branch, i));
            for (var child = i; branch.Items.Paged is null && !_hasMany && child < next; child++)
            {
                // The app has given an item another key. Of a page nobody knows whether these are the same items.
                if (branch.FindOpen(child) is null && GetLastRow(row + child - i) is >= 0 and var last && _owner.TryGetLastKey(last, out var old)
                    && _owner.GetKey(branch.View[child]) is var key && !_expanded!.Comparer.Equals(old, key))
                {
                    _owner.OnKeyChanged(old, key);
                }
            }

            Tell(ListChangeKind.Replace, row, next - i);
            i = next;
        }

        for (var i = branch.FindOpenFrom(start); i < branch.Open.Count && branch.Open[i].Place < end;)
        {
            // When it closes, the next one takes its place.
            var place = branch.Open[i].Place;
            SetItem(branch.Open[i]);
            i += i < branch.Open.Count && branch.Open[i].Place == place ? 1 : 0;
        }

        Scan(branch, start, end, tells: true);
    }

    /// <summary>An item that is open is another object now, or something in it has changed.</summary>
    private void SetItem(Branch open)
    {
        var (parent, place) = (open.Parent!, open.Place);
        if (!parent.View.IsLoaded(place))
        {
            return;
        }

        var item = parent.View[place];
        var key = _owner.GetKey(item);
        var hasSameKey = _expanded!.Comparer.Equals(open.Key, key);
        if (!hasSameKey && parent.Items.Paged is null)
        {
            _owner.OnKeyChanged(open.Key, key);
        }

        var isOpen = _expanded.Contains(key) || (!hasSameKey && parent.Items.Paged is null);
        if (isOpen && getChildren(item) == open.Items)
        {
            open.Item = item;
            if (!hasSameKey)
            {
                _ = _openKeys!.Remove(open.Key);
                _ = _openKeys.Add(key);
                open.Key = key;
            }

            return;
        }

        Close(open);
        if (isOpen)
        {
            Open(parent, place, item, key);
        }
    }

    /// <summary>Gets where a row was before all that was told until now, or -1 when it is new or nobody knows.</summary>
    private int GetLastRow(int row)
    {
        for (var i = _changes.Count - 1; i >= 0; i--)
        {
            var (kind, index, count, old) = _changes[i];
            switch (kind)
            {
                case ListChangeKind.Insert when row >= index:
                    if (row < index + count)
                    {
                        return -1;
                    }

                    row -= count;
                    break;
                case ListChangeKind.Remove when row >= index:
                    row += count;
                    break;
                case ListChangeKind.Move when row >= index && row < index + count:
                    row += old - index;
                    break;
                case ListChangeKind.Move:
                    row -= row >= index + count ? count : 0;
                    row += row >= old ? count : 0;
                    break;
            }
        }

        return _hasMany ? -1 : row;
    }

    private Spot? GetNearest(Branch branch, int child)
        => branch.Count > 0 ? new Spot(branch, Math.Clamp(child, 0, branch.Count - 1)) : branch.Parent is { } parent ? new Spot(parent, branch.Place) : null;

    /// <summary>Gets which item of a branch a row belongs to, or -1 when it is not in it.</summary>
    private static int FindChildAround(Spot spot, Branch branch)
    {
        for (var (around, child) = spot; ; (around, child) = (around.Parent, around.Place))
        {
            if (ReferenceEquals(around, branch))
            {
                return child;
            }

            if (around.Parent is null)
            {
                return -1;
            }
        }
    }

    private static bool IsIn(Branch? inner, Branch branch)
    {
        for (; inner is not null; inner = inner.Parent)
        {
            if (ReferenceEquals(inner, branch))
            {
                return true;
            }
        }

        return false;
    }

    private void SetCount(Branch branch, int items, int rows)
    {
        branch.Count += items;
        CountLevel(branch.Level, items);
        AddRows(branch, rows);
    }

    /// <summary>Counts the rows of a branch again, after many changes of what is open in it.</summary>
    private void Recount(Branch branch, int? before = null)
    {
        var (old, rows) = (before ?? branch.Rows, branch.OwnRows);
        foreach (var open in branch.Open)
        {
            rows += open.Rows;
        }

        branch.Rows = old;
        branch.ValidStarts = 0;
        AddRows(branch, rows - old);
    }

    /// <summary>Adds rows to a branch and to all around it.</summary>
    private void AddRows(Branch branch, int count)
    {
        _found = default;
        for (var around = branch; ; around = around.Parent)
        {
            around.Rows += count;
            if (around.Parent is not { } parent)
            {
                return;
            }

            // A new one is not among the others yet, and then none of them moves.
            parent.ValidStarts = Math.Min(parent.ValidStarts, parent.FindOpenFrom(around.Place) + 1);
        }
    }

    private void CountLevel(int level, int by)
    {
        while (_levels.Count <= level)
        {
            _levels.Add(0);
        }

        _levels[level] += by;
        while (_levels is [.., 0])
        {
            _levels.RemoveAt(_levels.Count - 1);
        }
    }

    /// <summary>Nobody needs a branch any more, and none of those in it.</summary>
    private void End(Branch branch)
    {
        foreach (var open in branch.Open)
        {
            End(open);
        }

        CountLevel(branch.Level, -branch.OwnRows);
        branch.End();
        _found = default;
    }

    private void Tell(ListChangeKind kind, int row, int count, int? old = null)
    {
        if (count == 0)
        {
            return;
        }

        _structure += kind == ListChangeKind.Replace ? 0 : 1;
        if (_hasMany)
        {
            return;
        }

        if (_changes.Count == MostChanges)
        {
            _hasMany = true;
        }
        else
        {
            _changes.Add(new ListChange(kind, row, count, old ?? row));
        }
    }

    private bool IsLoaded(in Spot spot) => !spot.IsFailure && (spot.Branch.View.IsLoaded(spot.Child) || spot.Branch.FindOpen(spot.Child) is not null);

    private T GetItem(in Spot spot)
    {
        var (branch, child) = spot;

        // The page of an item that is open can have gone.
        return child >= 0 && !branch.View.IsLoaded(child) && branch.FindOpen(child) is { } open ? open.Item : branch.View[child];
    }

    private Branch? FindOpen(int index) => Find(index) is { IsFailure: false } spot ? spot.Branch.FindOpen(spot.Child) : null;

    /// <summary>Gets the first row of what is in an open item.</summary>
    private static int GetStart(Branch branch) => branch.Parent is { } parent ? GetRow(new Spot(parent, branch.Place)) + 1 : 0;

    private static int GetRow(in Spot spot)
    {
        var (branch, child) = spot;
        return GetStart(branch) + (child < 0 ? 0 : (branch.HasFailureRow ? 1 : 0) + child + branch.GetRowsBefore(branch.FindOpenFrom(child)));
    }

    /// <summary>Finds the item of a row.</summary>
    private Spot Find(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Count);
        if (_found.Branch is { } last && row >= _found.First && row < _found.End)
        {
            return new Spot(last, _found.Child + row - _found.First);
        }

        var (branch, rest) = (_root!, row);
        while (true)
        {
            if (branch.HasFailureRow && rest-- == 0)
            {
                return new Spot(branch, -1);
            }

            // The last open item that begins at the row or before it.
            var (low, high) = (0, branch.Open.Count);
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (branch.Open[middle].Place + branch.GetRowsBefore(middle) <= rest)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            var (child, after) = (rest, low < branch.Open.Count ? branch.Open[low].Place : branch.Count - 1);
            if (low > 0)
            {
                var open = branch.Open[low - 1];
                var below = rest - open.Place - branch.GetRowsBefore(low - 1) - 1;
                if (below >= 0 && below < open.Rows)
                {
                    (branch, rest) = (open, below);
                    continue;
                }

                child = below < 0 ? open.Place : open.Place + 1 + below - open.Rows;
                after = below < 0 ? child : after;
            }

            // Up to the next one that is open, each row is the next item.
            _found = (row, row + after - child + 1, branch, child);
            return new Spot(branch, child);
        }
    }

    /// <summary>Where a row is: the number of an item in an open one, or -1 for the row that says why there is none.</summary>
    private readonly record struct Spot(Branch Branch, int Child)
    {
        public bool IsFailure => Child < 0;
    }

    /// <summary>What is in an open item. It hears of the changes of this list only.</summary>
    private sealed class Branch : Run
    {
        private readonly TreeSource<T, TKey> _tree;
        private long _position;

        // What this tree shows, so that nobody cancels it.
        private LazyItems<T>? _seen;
        private bool _hasAsked;

        public Branch(TreeSource<T, TKey> tree, Branch? parent, T item, TKey key, int place, TreeItems<T> items)
        {
            (_tree, Parent, Item, Key, Place, Items, Level) = (tree, parent, item, key, place, items, parent is null ? 0 : parent.Level + 1);
            if (items.Paged is { } paged)
            {
                // Its items have the order of where they come from.
                View = new PagedSource<T>(paged) { Changed = () => tree.Changed?.Invoke() };
                tree._pagedCount++;
            }
            else
            {
                View = new ListItems<T>(items.List!);
                if (!tree._query.IsEmpty)
                {
                    var view = new ViewedItems<T>(View);
                    view.Set(tree._query, closed: null);
                    View = view;
                }
            }

            if (parent is not null)
            {
                _ = (tree._openKeys ??= new HashSet<TKey>(tree._expanded!.Comparer)).Add(key);
            }

            if (tree._isLive && items.Lazy is { } lazy)
            {
                _seen = lazy;
                lazy.ViewerCount++;
            }
        }

        /// <summary>What is around it, or <see langword="null"/> for the items that are in no other one.</summary>
        public Branch? Parent { get; }

        /// <summary>The open item, and its key.</summary>
        public T Item { get; set; }

        public TKey Key { get; set; }

        /// <summary>The number of the open item among those beside it.</summary>
        public int Place { get; set; }

        /// <summary>The level of the items in it.</summary>
        public int Level { get; }

        public TreeItems<T> Items { get; }

        public ItemsSource<T> View { get; }

        /// <summary>The number of items in it.</summary>
        public int Count { get; set; }

        /// <summary>Those of its items that are open, in their order.</summary>
        public List<Branch> Open { get; } = [];

        /// <summary>The number of rows of all that is in it.</summary>
        public int Rows { get; set; }

        /// <summary>The number of rows without those of what is open in it.</summary>
        public int OwnRows => Count + (HasFailureRow ? 1 : 0);

        /// <summary>Of how many of <see cref="Open"/> it is known how many rows are in those before it.</summary>
        public int ValidStarts { get; set; }

        public bool IsKnown { get; private set; }

        public bool HasFailed { get; private set; }

        /// <summary>Whether there is a row that says why the items could not be read.</summary>
        public bool HasFailureRow { get; set; }

        private int RowsBefore { get; set; }

        /// <summary>Gets the rows that are in the open items before one of <see cref="Open"/>, or in all with their number.</summary>
        public int GetRowsBefore(int index)
        {
            if (index == 0)
            {
                return 0;
            }

            for (; ValidStarts < index; ValidStarts++)
            {
                Open[ValidStarts].RowsBefore = ValidStarts == 0 ? 0 : Open[ValidStarts - 1].RowsBefore + Open[ValidStarts - 1].Rows;
            }

            return Open[index - 1].RowsBefore + Open[index - 1].Rows;
        }

        /// <summary>Finds the first of <see cref="Open"/> that is at a place or behind it.</summary>
        public int FindOpenFrom(int child)
        {
            var (low, high) = (0, Open.Count);
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (Open[middle].Place < child)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        public Branch? FindOpen(int child) => FindOpenFrom(child) is var index && index < Open.Count && Open[index].Place == child ? Open[index] : null;

        /// <summary>Somebody looks at an item.</summary>
        public void Need(int child) => (View as PagedSource<T>)?.NeedItem(child);

        /// <summary>Asks for what somebody looks at since the last time, and forgets the rest.</summary>
        public void TellNeed() => (View as PagedSource<T>)?.EndNeed();

        public void End()
        {
            Dispose();
            if (Parent is not null)
            {
                _ = _tree._openKeys!.Remove(Key);
            }

            if (View is PagedSource<T> paged)
            {
                _tree._pagedCount--;
                paged.Leave();
            }

            if (_seen is { } lazy)
            {
                _seen = null;
                lazy.ViewerCount--;
            }
        }

        public override string ToString() => $"Items in {Item} of {_tree._owner}";

        protected override void Execute()
        {
            if (!_tree._isLive)
            {
                using var untracked = Untracked();
                Read();
                return;
            }

            Read();
        }

        protected override void OnInvalidated(in RunInvalidation invalidation)
        {
            _tree._touched.Add(this);
            _tree._owner.OnTouched();
        }

        private void Read()
        {
            HasFailed = Items.Error is not null && Parent is not null;
            if (Items.Lazy is { IsLoaded: false, IsLoading: false, Error: null } lazy && _tree._isLive && !_hasAsked)
            {
                // Once. When the app cancels it, this must not begin again until somebody opens the item again.
                _hasAsked = true;

                // It is code of the app, which has no place in the middle of a layout.
                lazy.Items.Dispatcher.Post(static state => _ = ((LazyItems<T>)state!).LoadAsync(), lazy);
            }

            IsKnown = View.TryGetChanges(ref _position, out var changes);
            _tree._news.AddRange(changes);
        }
    }
}
