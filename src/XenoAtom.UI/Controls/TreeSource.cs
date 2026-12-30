// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Runtime.InteropServices;

namespace XenoAtom.UI.Controls;

/// <summary>What can be in an item of a tree: a list of the app, or one that is read when somebody opens the item. Without both, nothing can be in it.</summary>
internal readonly record struct TreeChildren<T>(BindableList<T>? Items, LazyItems<T>? Lazy)
{
    public BindableList<T>? List => Lazy?.Items ?? Items;
}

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

    /// <summary>Called in the middle of a write: the rows have to be found again.</summary>
    void OnTouched();

    /// <summary>An item has another key now, and is still the same.</summary>
    void OnKeyChanged(TKey old, TKey key);

    /// <summary>An item closes, and these rows of what is in it go. Nothing can be changed now.</summary>
    void OnHiding(int row, int count);
}

/// <summary>
/// The items of a tree as the rows of a list: those that are in no other one, and what is in each open one below it.
/// </summary>
/// <remarks>
/// All rows are in one flat list, so a row is found by its index at once, and a change moves those behind it as one block of memory. That is fast enough for very many: for 100,000 rows it is less
/// than a megabyte. Each open item has a run that hears of its own list. After a change only this list is looked at, and the rows of all others stay.
/// </remarks>
internal sealed class TreeSource<T, TKey>(BindableList<T> roots, Func<T, TreeChildren<T>> getChildren) : ItemsSource<T>
    where TKey : notnull
{
    // Above this it is faster to begin anew, and nobody can follow what goes where.
    private const int MostChanges = 64;

    // So deep is no tree but one that goes in circles.
    private const int MostLevels = 1000;

    private readonly List<Node> _rows = [];
    private readonly List<ListChange> _changes = [];
    private readonly HashSet<Branch> _branches = [];
    private readonly List<Branch> _touched = [];
    private readonly List<Branch> _work = [];

    // Memory that is used again: the rows that come, the children after a change, and what a branch has heard.
    private readonly List<Node> _made = [];
    private readonly List<Node?> _next = [];
    private readonly List<ListChange> _news = [];

    // How many rows there are on each level.
    private readonly List<int> _levels = [];

    private ITreeOwner<T, TKey> _owner = null!;
    private Branch? _root;
    private ItemsQuery<T> _query;
    private ItemSelection<TKey>? _expanded;
    private int _expandedVersion;
    private Node? _toggled;
    private bool _isOld = true;
    private bool _isLive;
    private bool _hasMany;
    private long _position;

    // The item that takes the place of the current one, when that has gone.
    private Node? _current;

    /// <inheritdoc/>
    public override int Count => _rows.Count;

    /// <inheritdoc/>
    public override T this[int index] => _rows[index].Item;

    /// <summary>Gets the deepest level of all rows.</summary>
    public int DeepestLevel => Math.Max(0, _levels.Count - 1);

    /// <summary>Gets the row of the item to which the keys go on when the current one has gone, or -1.</summary>
    public int Successor => _current is { } node && _root is not null ? FindRow(node) : -1;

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
    public override bool IsLoaded(int index) => !_rows[index].IsFailure;

    /// <inheritdoc/>
    public override bool HasFailed(int index) => _rows[index].IsFailure;

    /// <inheritdoc/>
    public override int FindLoaded(int index)
    {
        while (index < _rows.Count && _rows[index].IsFailure)
        {
            index++;
        }

        return index;
    }

    /// <inheritdoc/>
    public override ItemRow CreateWaitingRow(ItemsView list) => new TreeFailureRow(list);

    /// <summary>Gets how deep a row is.</summary>
    public int GetLevel(int index) => _rows[index].Level;

    /// <summary>Gets the row of the item around one, or -1.</summary>
    public int GetParent(int index) => _rows[index].Parent is { Parent: not null } parent ? FindRow(parent) : -1;

    /// <summary>Gets the row after an item and all that is in it.</summary>
    public int GetEnd(int index) => index + _rows[index].Size;

    /// <summary>Gets whether an item is open.</summary>
    public bool IsOpen(int index) => _rows[index].Branch is not null;

    /// <summary>Gets the items in one that are read when somebody opens it, or <see langword="null"/>. For a failure they are those that could not be read.</summary>
    public LazyItems<T>? GetLazy(int index) => (_rows[index].IsFailure ? _rows[index].Parent! : _rows[index]).Children.Lazy;

    /// <summary>Gets whether there is something in an item, or whether nobody knows yet. A run that asks hears of a change.</summary>
    public bool HasChildren(int index)
    {
        var node = _rows[index];
        return node.Children switch
        {
            { Lazy: { } lazy } => !lazy.IsLoaded || lazy.Items.Count > 0,
            { Items: { } items } => items.Count > 0,
            _ => false,
        };
    }

    /// <summary>Gets which one of those beside each other an item is, and how many these are.</summary>
    public (int Index, int Count) GetPlaceInLevel(int index)
    {
        var node = _rows[index];
        if (node.IsFailure)
        {
            return (0, 1);
        }

        var children = node.Parent!.Branch!.Children;
        return (FindChild(children, node), children.Count);
    }

    /// <summary>Finds an item among those that are in another one.</summary>
    /// <param name="parent">The row of the other one, or -1 for those that are in none.</param>
    /// <param name="key">The key.</param>
    /// <returns>Its row, or -1.</returns>
    public int FindIn(int parent, TKey key)
    {
        var comparer = _owner.Expanded.Comparer;
        if ((parent < 0 ? _root : _rows[parent].Branch) is { } branch)
        {
            foreach (var child in branch.Children)
            {
                if (comparer.Equals(child.Key, key))
                {
                    return FindRow(child);
                }
            }
        }

        return -1;
    }

    /// <summary>Gets the keys of an item and of all in it that is here and can be opened, open or not.</summary>
    /// <param name="index">The row of the item.</param>
    /// <param name="withEmpty">Whether also those with nothing in them count, or with nothing that has been read yet.</param>
    public List<TKey> GetKeysBelow(int index, bool withEmpty)
    {
        var keys = new List<TKey>();
        Add(_rows[index].Item, _rows[index].Children, _rows[index].Level);
        return keys;

        void Add(T item, TreeChildren<T> children, int level)
        {
            if (children.List is not { } items || (items.Count == 0 && !withEmpty))
            {
                return;
            }

            VerifyLevel(level);
            keys.Add(_owner.GetKey(item));
            foreach (var child in items)
            {
                Add(child, getChildren(child), level + 1);
            }
        }
    }

    /// <summary>Says that the next change of what is open is about this row only.</summary>
    public void Toggles(int index) => _toggled = _rows[index];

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
        _current = _owner.LastCurrent is >= 0 and var last && last < _rows.Count ? _rows[last] : null;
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
        position = _position;
        changes = CollectionsMarshal.AsSpan(_changes);
        return isKnown;
    }

    private void Begin()
    {
        EndAll();
        _root = new Branch(this, new Node(null, default!, default!, new TreeChildren<T>(roots, null), -1));
        _root.Node.Branch = _root;
        _made.Clear();
        Fill(_root);
        _rows.AddRange(_made);
        foreach (var node in _made)
        {
            CountLevel(node, 1);
        }

        _made.Clear();
        _current = null;
        _hasMany = true;
    }

    private void EndAll()
    {
        foreach (var branch in _branches)
        {
            branch.End();
        }

        _branches.Clear();
        _touched.Clear();
        _rows.Clear();
        _levels.Clear();
        (_root, _current, _toggled) = (null, null, null);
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

        if (_toggled is { IsGone: false } toggled && expanded.Version == _expandedVersion + 1)
        {
            Open(toggled, expanded);
            return;
        }

        // From the end on, so that the rows before stay where they are.
        for (var i = _rows.Count - 1; i >= 0; i = Math.Min(i, _rows.Count) - 1)
        {
            if (!_rows[i].IsFailure)
            {
                Open(_rows[i], expanded);
            }
        }
    }

    /// <summary>Opens or closes an item as somebody wants it.</summary>
    private void Open(Node node, ItemSelection<TKey> expanded)
    {
        var isOpen = node.Children.List is not null && expanded.Contains(node.Key);
        if (isOpen == (node.Branch is not null))
        {
            return;
        }

        var row = FindRow(node);
        if (isOpen)
        {
            _made.Clear();
            AddBranch(node);
            InsertRows(row + 1, node.Parent);
        }
        else
        {
            _owner.OnHiding(row + 1, node.Size - 1);
            Close(node, row);
        }
    }

    private void Close(Node node, int row)
    {
        var count = node.Size - 1;
        if (_current is { } current && current.IsIn(node))
        {
            _current = node;
        }

        RemoveRows(row + 1, count, node);
        End(node.Branch!);
        node.Branch = null;
    }

    /// <summary>Lets an item be open, and adds the rows of what is in it to <see cref="_made"/>.</summary>
    private void AddBranch(Node node)
    {
        VerifyLevel(node.Level);
        Fill(node.Branch = new Branch(this, node));
    }

    private void VerifyLevel(int level)
    {
        if (level >= MostLevels)
        {
            throw new InvalidOperationException($"{_owner} is more than {MostLevels} levels deep. An item seems to be in itself.");
        }
    }

    /// <summary>Adds the rows of all that is in an open item to <see cref="_made"/>.</summary>
    private void Fill(Branch branch)
    {
        _ = branch.Update();
        _news.Clear();
        var first = _made.Count;
        if (branch.HasFailed)
        {
            _made.Add(branch.Failure = Node.CreateFailure(branch.Node));
        }

        var count = branch.View.Count;
        branch.Children.Capacity = Math.Max(branch.Children.Capacity, count);
        for (var i = 0; i < count; i++)
        {
            Add(branch, i, branch.View[i]);
        }

        branch.Rows = _made.Count - first;
    }

    /// <summary>Makes a node, and adds its row to <see cref="_made"/> with those of what is in it.</summary>
    private void Add(Branch branch, int index, T item)
    {
        var node = new Node(branch.Node, item, _owner.GetKey(item), getChildren(item), branch.Node.Level + 1) { PlaceHint = index };
        branch.Children.Insert(index, node);
        _made.Add(node);
        if (node.Children.List is not null && _expanded!.Contains(node.Key))
        {
            AddBranch(node);
        }
    }

    /// <summary>Looks at a list that has changed.</summary>
    private void Update(Branch branch)
    {
        _news.Clear();
        _ = branch.Update();
        if (branch.HasFailed != (branch.Failure is not null))
        {
            var row = FindRow(branch.Node) + 1;
            if (branch.HasFailed)
            {
                _made.Clear();
                _made.Add(branch.Failure = Node.CreateFailure(branch.Node));
                InsertRows(row, branch.Node);
            }
            else
            {
                _current = ReferenceEquals(_current, branch.Failure) ? branch.Node : _current;
                branch.Failure = null;
                RemoveRows(row, 1, branch.Node);
            }
        }

        if (branch.IsKnown && _news is [])
        {
            return;
        }

        if (branch.IsKnown && _news is [{ Kind: not ListChangeKind.Move } only])
        {
            var (index, count) = (only.Index, only.Count);
            switch (only.Kind)
            {
                case ListChangeKind.Insert:
                    InsertChildren(branch, index, count);
                    break;
                case ListChangeKind.Remove:
                    RemoveChildren(branch, index, count);
                    break;
                case ListChangeKind.Replace:
                    for (var i = index; i < index + count; i++)
                    {
                        SetItem(branch.Children[i], branch.View[i]);
                    }

                    break;
            }

            return;
        }

        FindAgain(branch);
    }

    /// <summary>
    /// Takes more than one change. The items can be read only as they are after the last one, so first it is found out which nodes stay where, and then the others go and come. An item that has gone and
    /// come again is found by its key, and what is in it stays open.
    /// </summary>
    private void FindAgain(Branch branch)
    {
        _next.Clear();
        if (branch.IsKnown)
        {
            _next.AddRange(branch.Children);
            foreach (var change in _news)
            {
                Apply(change);
            }
        }

        var count = branch.View.Count;
        CollectionsMarshal.SetCount(_next, branch.IsKnown ? _next.Count : count);
        if (!branch.IsKnown)
        {
            CollectionsMarshal.AsSpan(_next).Clear();
        }

        foreach (var node in _next)
        {
            node?.IsKept = true;
        }

        Dictionary<TKey, Node>? gone = null;
        foreach (var child in branch.Children)
        {
            if (!child.IsKept)
            {
                (gone ??= new Dictionary<TKey, Node>(_expanded!.Comparer))[child.Key] = child;
            }
        }

        for (var i = 0; i < count && gone is not null; i++)
        {
            if (_next[i] is null && gone.Remove(_owner.GetKey(branch.View[i]), out var node))
            {
                _next[i] = node;
                node.IsKept = true;
            }
        }

        // From the end on: those that have gone, as many together as possible.
        for (var i = branch.Children.Count - 1; i >= 0; i--)
        {
            var end = i + 1;
            while (i >= 0 && !branch.Children[i].IsKept)
            {
                i--;
            }

            if (i + 1 < end)
            {
                RemoveChildren(branch, i + 1, end - i - 1);
            }
        }

        for (var i = 0; i < count;)
        {
            if (_next[i] is not { } node)
            {
                var first = i;
                while (i < count && _next[i] is null)
                {
                    i++;
                }

                InsertChildren(branch, first, i - first);
                continue;
            }

            node.IsKept = false;
            if (!ReferenceEquals(branch.Children[i], node))
            {
                MoveChild(branch, node, i);
            }

            SetItem(node, branch.View[i]);
            i++;
        }

        _next.Clear();
    }

    /// <summary>Takes a change of the numbers only.</summary>
    private void Apply(in ListChange change)
    {
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                var old = _next.Count;
                CollectionsMarshal.SetCount(_next, old + change.Count);
                var next = CollectionsMarshal.AsSpan(_next);
                next[change.Index..old].CopyTo(next[(change.Index + change.Count)..]);
                next.Slice(change.Index, change.Count).Clear();
                break;
            case ListChangeKind.Remove:
                _next.RemoveRange(change.Index, change.Count);
                break;
            case ListChangeKind.Move:
                var moved = _next.GetRange(change.OldIndex, change.Count);
                _next.RemoveRange(change.OldIndex, change.Count);
                _next.InsertRange(change.Index, moved);
                break;
        }
    }

    private void InsertChildren(Branch branch, int index, int count)
    {
        var row = index < branch.Children.Count ? FindRow(branch.Children[index]) : FindRow(branch.Node) + 1 + branch.Rows;
        _made.Clear();
        if (count > 1)
        {
            // Each one alone would move all behind it.
            var after = branch.Children.GetRange(index, branch.Children.Count - index);
            branch.Children.RemoveRange(index, after.Count);
            for (var i = index; i < index + count; i++)
            {
                Add(branch, i, branch.View[i]);
            }

            branch.Children.AddRange(after);
        }
        else
        {
            Add(branch, index, branch.View[index]);
        }

        InsertRows(row, branch.Node);
    }

    private void RemoveChildren(Branch branch, int index, int count)
    {
        var (children, rows) = (branch.Children, 0);
        var row = FindRow(children[index]);
        for (var i = index; i < index + count; i++)
        {
            rows += children[i].Size;
        }

        for (var node = _current; node is not null; node = node.Parent)
        {
            if (ReferenceEquals(node.Parent, branch.Node))
            {
                if (FindChild(children, node) is var place && place >= index && place < index + count)
                {
                    // The one behind it, or before it, or the one around it.
                    _current = index + count < children.Count ? children[index + count] : index > 0 ? children[index - 1] : branch.Node.Parent is null ? null : branch.Node;
                }

                break;
            }
        }

        RemoveRows(row, rows, branch.Node);
        children.RemoveRange(index, count);
    }

    private void MoveChild(Branch branch, Node node, int index)
    {
        var children = branch.Children;
        var (old, size) = (FindChild(children, node), node.Size);

        // All before the new place are right already, so it comes from behind.
        var (from, to) = (FindRow(node), FindRow(children[index]));
        children.RemoveAt(old);
        children.Insert(index, node);
        var rows = CollectionsMarshal.AsSpan(_rows)[to..(from + size)];
        rows[..(from - to)].Reverse();
        rows[(from - to)..].Reverse();
        rows.Reverse();
        Tell(new ListChange(ListChangeKind.Move, to, size, from));
    }

    /// <summary>The same item is another object now, or something in it has changed.</summary>
    private void SetItem(Node node, T item)
    {
        var (key, children) = (_owner.GetKey(item), getChildren(item));
        var isSame = EqualityComparer<T>.Default.Equals(node.Item, item);
        var hasSameKey = _expanded!.Comparer.Equals(node.Key, key);
        node.Item = item;
        if (!hasSameKey)
        {
            _owner.OnKeyChanged(node.Key, key);
            node.Key = key;
        }

        var row = isSame && children == node.Children ? -1 : FindRow(node);
        if (children != node.Children)
        {
            var wasOpen = node.Branch is not null;
            if (wasOpen)
            {
                Close(node, row);
            }

            node.Children = children;
            if (children.List is not null && (_expanded.Contains(key) || (wasOpen && !hasSameKey)))
            {
                _made.Clear();
                AddBranch(node);
                InsertRows(row + 1, node.Parent);
            }
        }

        if (!isSame)
        {
            Tell(new ListChange(ListChangeKind.Replace, row, 1, row));
        }
    }

    /// <summary>Puts the rows of <see cref="_made"/> into the others.</summary>
    /// <param name="row">Where.</param>
    /// <param name="around">The first item around them that does not count them yet. One that has just been opened does.</param>
    private void InsertRows(int row, Node? around)
    {
        var count = _made.Count;
        if (count == 0)
        {
            return;
        }

        _rows.InsertRange(row, _made);
        for (var i = 0; i < count; i++)
        {
            _made[i].RowHint = row + i;
            CountLevel(_made[i], 1);
        }

        AddRows(around, count);
        Tell(new ListChange(ListChangeKind.Insert, row, count, row));
        _made.Clear();
    }

    private void RemoveRows(int row, int count, Node parent)
    {
        for (var i = row; i < row + count; i++)
        {
            var node = _rows[i];
            CountLevel(node, -1);
            node.IsGone = true;
            if (node.Branch is { } branch)
            {
                End(branch);
            }
        }

        _rows.RemoveRange(row, count);
        AddRows(parent, -count);
        if (count > 0)
        {
            Tell(new ListChange(ListChangeKind.Remove, row, count, row));
        }
    }

    private static void AddRows(Node? node, int count)
    {
        for (; node is not null; node = node.Parent)
        {
            node.Branch!.Rows += count;
        }
    }

    private void CountLevel(Node node, int by)
    {
        while (_levels.Count <= node.Level)
        {
            _levels.Add(0);
        }

        _levels[node.Level] += by;
        while (_levels is [.., 0])
        {
            _levels.RemoveAt(_levels.Count - 1);
        }
    }

    private void End(Branch branch)
    {
        branch.End();
        _branches.Remove(branch);
    }

    private void Tell(in ListChange change)
    {
        if (_changes.Count == MostChanges)
        {
            _hasMany = true;
        }
        else
        {
            _changes.Add(change);
        }
    }

    private int FindRow(Node node) => node.Parent is null ? -1 : node.RowHint = Find(CollectionsMarshal.AsSpan(_rows), node, node.RowHint);

    private static int FindChild(List<Node> children, Node node) => node.PlaceHint = Find(CollectionsMarshal.AsSpan(children), node, node.PlaceHint);

    /// <summary>Finds a node from where it was the last time. Mostly it is still near.</summary>
    private static int Find(ReadOnlySpan<Node> nodes, Node node, int hint)
    {
        var (before, after) = (Math.Min(hint, nodes.Length - 1), hint + 1);
        while (before >= 0 || after < nodes.Length)
        {
            if (before >= 0)
            {
                if (ReferenceEquals(nodes[before], node))
                {
                    return before;
                }

                before--;
            }

            if (after < nodes.Length)
            {
                if (ReferenceEquals(nodes[after], node))
                {
                    return after;
                }

                after++;
            }
        }

        return -1;
    }

    /// <summary>An item with a row, or the reason why there are none.</summary>
    private sealed class Node(Node? parent, T item, TKey key, TreeChildren<T> children, int level)
    {
        public Node? Parent => parent;

        public int Level => level;

        public T Item { get; set; } = item;

        public TKey Key { get; set; } = key;

        public TreeChildren<T> Children { get; set; } = children;

        /// <summary>What is in it, while it is open.</summary>
        public Branch? Branch { get; set; }

        public bool IsFailure { get; private init; }

        /// <summary>Whether it stays after some changes. It is <see langword="false"/> again after them.</summary>
        public bool IsKept { get; set; }

        /// <summary>Whether it has no row any more.</summary>
        public bool IsGone { get; set; }

        public int RowHint { get; set; }

        public int PlaceHint { get; set; }

        /// <summary>The number of rows, with those of what is in it.</summary>
        public int Size => 1 + (Branch?.Rows ?? 0);

        public static Node CreateFailure(Node parent) => new(parent, default!, default!, default, parent.Level + 1) { IsFailure = true };

        public bool IsIn(Node node)
        {
            for (var around = parent; around is not null; around = around.Parent)
            {
                if (ReferenceEquals(around, node))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>What is in an open item. It hears of the changes of this list only.</summary>
    private sealed class Branch : Run
    {
        private readonly TreeSource<T, TKey> _tree;
        private long _position;

        // What this tree shows, so that nobody cancels it.
        private LazyItems<T>? _seen;
        private bool _hasAsked;

        public Branch(TreeSource<T, TKey> tree, Node node)
        {
            (_tree, Node) = (tree, node);
            var items = new ListItems<T>(node.Children.List!);
            if (tree._query.IsEmpty)
            {
                View = items;
            }
            else
            {
                var view = new ViewedItems<T>(items);
                view.Set(tree._query);
                View = view;
            }

            tree._branches.Add(this);
            if (tree._isLive && node.Children.Lazy is { } lazy)
            {
                _seen = lazy;
                lazy.ViewerCount++;
            }
        }

        public Node Node { get; }

        public ItemsSource<T> View { get; }

        public List<Node> Children { get; } = [];

        /// <summary>The row that says why the items could not be read.</summary>
        public Node? Failure { get; set; }

        /// <summary>The number of rows of all that is in it.</summary>
        public int Rows { get; set; }

        public bool IsKnown { get; private set; }

        public bool HasFailed { get; private set; }

        public void End()
        {
            Dispose();
            if (_seen is { } lazy)
            {
                _seen = null;
                lazy.ViewerCount--;
            }
        }

        public override string ToString() => $"Items in {Node.Item} of {_tree._owner}";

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
            if (Node.Children.Lazy is { } lazy)
            {
                HasFailed = lazy.Error is not null;
                if (lazy is { IsLoaded: false, IsLoading: false, Error: null } && _tree._isLive && !_hasAsked)
                {
                    // Once. When the app cancels it, this must not begin again until somebody opens the item again.
                    _hasAsked = true;

                    // It is code of the app, which has no place in the middle of a layout.
                    lazy.Items.Dispatcher.Post(static state => _ = ((LazyItems<T>)state!).LoadAsync(), lazy);
                }
            }

            IsKnown = View.TryGetChanges(ref _position, out var changes);
            _tree._news.AddRange(changes);
        }
    }
}
