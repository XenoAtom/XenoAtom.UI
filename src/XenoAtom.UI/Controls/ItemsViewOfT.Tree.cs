// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What a tree asks the control that shows it.</summary>
internal interface ITreeControl<T, TKey>
    where TKey : notnull
{
    /// <summary>Gets the part of a row that has the arrows.</summary>
    /// <param name="row">The place of the row.</param>
    RectF64 GetTreePlace(in RectF64 row) => row;

    /// <summary>Gets which items are open.</summary>
    ItemSelection<TKey> Expanded { get; }

    /// <summary>Gets which items of each level are there, and in which order.</summary>
    ItemsQuery<T> LevelQuery { get; }

    /// <summary>Gets what somebody looks for. What it finds keeps the items around it.</summary>
    Func<T, bool>? Search { get; }
}

/// <summary>A row of an item that can have others in it.</summary>
internal interface ITreeItemRow
{
    /// <summary>Gets whether a pointer is where a press opens and closes the item.</summary>
    bool HitsArrow(in PointerEvent e);

    /// <summary>Shows where the item is in the tree.</summary>
    void ShowPlace(int level, bool hasChildren, bool isExpanded, bool isLoading, SemanticPosition place);
}

/// <summary>What a control that can be a tree asks its tree. NativeAOT leaves the tree out of an app that never makes one.</summary>
internal interface ITreePart<TKey>
    where TKey : notnull
{
    /// <summary>Gets the deepest level of all rows.</summary>
    int DeepestLevel { get; }

    /// <inheritdoc cref="TreeView{T, TKey}.ExpandTo"/>
    void ExpandTo(int level);

    /// <inheritdoc cref="TreeView{T, TKey}.RevealAsync"/>
    Task<bool> RevealAsync(IReadOnlyList<TKey> path, CancellationToken cancellationToken);

    /// <inheritdoc cref="TreeView{T, TKey}.RevealAtAsync"/>
    Task<bool> RevealAtAsync(IReadOnlyList<TreeStep<TKey>> path, CancellationToken cancellationToken);

    /// <summary>Selects the rows. What is in a closed item is not meant, because nobody sees it.</summary>
    /// <returns>Whether it did. When items come in pages, nobody knows the keys of all rows.</returns>
    bool SelectRows();

    /// <summary>Gets where the keys go when the current item has gone.</summary>
    int FindSuccessor(int index);

    /// <summary>Tells the rows where they are in the tree.</summary>
    void ShowPlaces();

    /// <summary>The control has come into a window, or has left it.</summary>
    void Live(bool isLive);

    /// <summary>Opens or closes the item whose arrow somebody has pressed. A finger does it when it leaves, because it can still scroll.</summary>
    /// <returns>Whether it was an arrow.</returns>
    bool Press(ref PointerEvent e);

    /// <summary>A pointer has left.</summary>
    /// <returns>Whether it was on an arrow.</returns>
    bool Release(ref PointerEvent e);

    /// <summary>Nobody presses an arrow any more.</summary>
    void CancelPress();

    /// <summary>Does what the keys of a tree do, but for those that go from one item to another.</summary>
    /// <param name="e">The key.</param>
    /// <param name="current">The current row.</param>
    /// <param name="isBack">Whether the key goes back, such as Left.</param>
    /// <returns>Whether nothing more is to do with the key in this row.</returns>
    bool OnKey(ref KeyEvent e, int current, out bool isBack);

    /// <summary>Opens a closed item, or closes an open one, for a key.</summary>
    /// <returns>Whether there was something to open or to close.</returns>
    bool TryTurn(int index, bool isOpen);

    /// <summary>Goes to the item around one.</summary>
    /// <returns>Whether there is one.</returns>
    bool GoToParent(int index);

    /// <summary>Opens or closes the item of a row for a person or a program.</summary>
    bool Open(ItemRow row, bool isOpen);

    /// <summary>Opens the item of a row when it is closed, and the other way round.</summary>
    void Toggle(ItemRow row);

    /// <summary>Lets the user move the items to other places in the tree while a function says so.</summary>
    void LetMove(Func<bool> canMove);

    /// <summary>Reads again what is in an item, after it was not possible.</summary>
    void TryAgain(TreeWaitingRow row);

    /// <summary>What was open or selected with its old key is so with the new one, and what was the only closed one still is.</summary>
    void KeepRenamed();
}

public abstract partial class ItemsView<T, TKey>
{
    /// <summary>What a list does whose items have others in them. Only a tree has it, so that the other lists do not pay for it.</summary>
    private protected sealed class TreePart : ITreeOwner<T, TKey>, ITreePart<TKey>
    {
        private readonly ItemsView<T, TKey> _list;
        private readonly ITreeControl<T, TKey> _control;
        private readonly TreeSource<T, TKey> _tree;
        private readonly State<int> _deepestLevel = new(0);
        private readonly Computed<Found?> _found;
        private Found? _lastFound;

        // The row whose arrow a finger has pressed. The finger can still scroll.
        private ItemRow? _pressed;

        // Items that have another key since the last look, and are still the same.
        private List<(TKey Old, TKey Key)>? _renamed;

        // Selected items that the app has hidden since the last look.
        private List<TKey>? _hidden;

        // The last call of RevealAsync.
        private int _reveal;

        /// <summary>Gets the items.</summary>
        public TreeSource<T, TKey> Items => _tree;

        /// <inheritdoc/>
        public void LetMove(Func<bool> canMove) => _list.Drags.SetMove(_tree, (_, _) => canMove());

        public TreePart(ItemsView<T, TKey> list, TreeSource<T, TKey> tree)
        {
            (_list, _control, _tree) = (list, (ITreeControl<T, TKey>)list, tree);
            _found = new Computed<Found?>(Find);
            tree.SetOwner(this);
        }

        public TreeSource<T, TKey> Source => _tree;

        /// <inheritdoc/>
        public int DeepestLevel => _deepestLevel.Value;

        /// <summary>Gets which items are open now: those of the app, or those around what somebody looks for.</summary>
        public ItemSelection<TKey> Expanded => _found.Value is { } found ? found.Open : _control.Expanded;

        ItemsQuery<T> ITreeOwner<T, TKey>.LevelQuery
        {
            get
            {
                var query = _control.LevelQuery;
                if (query.Group is not null)
                {
                    throw new InvalidOperationException($"{_list} is a tree, so it cannot have groups.");
                }

                query = query with { Filter = _found.Value is { } found ? found.Shows : query.Filter, GroupOrder = null };
                return query.IsEmpty ? query with { Language = null } : query;
            }
        }

        int ITreeOwner<T, TKey>.LastCurrent => _list.Bind.CurrentIndex.Peek();

        bool ITreeOwner<T, TKey>.WantsHidden
        {
            get
            {
                using var untracked = Run.Untracked();
                return _list.Bind.Selection.Peek() is { HasAll: false, IsEmpty: false };
            }
        }

        TKey ITreeOwner<T, TKey>.GetKey(T item) => _list.GetKey(item);

        void ITreeOwner<T, TKey>.OnTouched() => _list.Rows.Invalidate();

        void ITreeOwner<T, TKey>.OnKeyChanged(TKey old, TKey key)
        {
            (_renamed ??= []).Add((old, key));
            KeepLater(isFirst: _renamed.Count == 1);
        }

        bool ITreeOwner<T, TKey>.TryGetLastKey(int lastRow, [MaybeNullWhen(false)] out TKey key) => _list.TryGetLastKey(lastRow, out key);

        void ITreeOwner<T, TKey>.OnHidden(TKey key)
        {
            if (_list.Bind.Selection.Peek().Contains(key))
            {
                (_hidden ??= []).Add(key);
                KeepLater(isFirst: _hidden.Count == 1);
            }
        }

        /// <inheritdoc/>
        public void ExpandTo(int level)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(level);
            _list.VerifyAccess();
            using var untracked = Run.Untracked();
            Expanded.Add(_tree.GetKeysTo(level));
        }

        /// <inheritdoc/>
        public async Task<bool> RevealAsync(IReadOnlyList<TKey> path, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(path);
            return await RevealAtAsync([.. path.Select(static key => new TreeStep<TKey>(key))], cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<bool> RevealAtAsync(IReadOnlyList<TreeStep<TKey>> path, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(path);
            _list.VerifyAccess();
            cancellationToken.ThrowIfCancellationRequested();
            var (reveal, ways, selection, window) = (++_reveal, _list.Ways, _list.Bind.Selection.Peek(), _list.SystemWindow);
            var version = selection.Version;
            PageHold<T>? hold = null;
            try
            {
                for (var i = 0; i < path.Count; i++)
                {
                    // While it waits, all rows can have moved.
                    _list.Sync();
                    var parent = FindOnPath(path, i);
                    if (i > 0 && parent < 0)
                    {
                        return false;
                    }

                    // The page of the one before is not needed any more: the item is open.
                    hold?.Dispose();
                    hold = _tree.Hold(parent, path[i].Place ?? 0);
                    if (hold is not null)
                    {
                        await hold.Loaded.WaitAsync(cancellationToken);
                        if (!IsStillWanted())
                        {
                            return false;
                        }

                        _list.Sync();
                    }

                    var row = FindOnPath(path, i + 1);
                    if (row < 0)
                    {
                        return false;
                    }

                    if (i == path.Count - 1)
                    {
                        _list.Go(row, KeyModifiers.None);
                        return true;
                    }

                    var lazy = _tree.GetItems(row).Lazy;
                    PeekExpanded().Add(path[i].Key);
                    if (lazy is { IsLoaded: false })
                    {
                        await lazy.LoadAsync().WaitAsync(cancellationToken);
                        if (!IsStillWanted() || !lazy.IsLoaded)
                        {
                            return false;
                        }
                    }
                }
            }
            finally
            {
                hold?.Dispose();
            }

            return false;

            bool IsStillWanted() => reveal == _reveal && ways == _list.Ways && _list.IsStill(selection, version) && (window is null || _list.SystemWindow is not null);
        }

        /// <inheritdoc/>
        public bool SelectRows()
        {
            if (_list.IsPaged)
            {
                return false;
            }

            if (_tree.Count > 0)
            {
                _list.SelectRange(0, _tree.Count - 1, keepsOthers: false);
            }

            return true;
        }

        /// <inheritdoc/>
        public int FindSuccessor(int index) => _tree.Successor is >= 0 and var next ? next : index;

        /// <inheritdoc/>
        public void ShowPlaces()
        {
            _deepestLevel.Value = _tree.DeepestLevel;
            foreach (var row in _list.Rows.Rows)
            {
                var index = row.Bind.Index.Peek();
                if (row is ITreeItemRow item)
                {
                    var isOpen = _tree.IsOpen(index);
                    var (place, count) = _tree.GetPlaceInLevel(index);
                    item.ShowPlace(_tree.GetLevel(index), _tree.HasChildren(index), isOpen, isOpen && _tree.GetItems(index).IsLoading, new SemanticPosition(place, count));
                }
                else if (row is TreeWaitingRow waiting && index >= 0)
                {
                    (waiting.Level, waiting.HasFailed, waiting.Message) = (_tree.GetLevel(index), _tree.HasFailed(index), _tree.GetError(index)?.Message ?? "");
                }
            }
        }

        /// <inheritdoc/>
        public void Live(bool isLive)
        {
            _pressed = null;
            _tree.Live(isLive);
        }

        /// <inheritdoc/>
        public bool Press(ref PointerEvent e)
        {
            if (e.Button != PointerButton.Left || _list.FindRow(e.Source) is not { } row || row is not ITreeItemRow item || !item.HitsArrow(e))
            {
                return false;
            }

            // Nobody drags the item from its arrow.
            e.IsHandled = true;
            _list.RowDrag?.Press(-1);
            if (e.Kind == PointerKind.Touch)
            {
                _pressed = row;
            }
            else
            {
                Toggle(row);
            }

            return true;
        }

        /// <inheritdoc/>
        public bool Release(ref PointerEvent e)
        {
            if (_pressed is not { } row)
            {
                return false;
            }

            _pressed = null;
            if (e.Button == PointerButton.Left && e is { IsInside: true, IsDragging: false })
            {
                e.IsHandled = true;
                Toggle(row);
            }

            return true;
        }

        /// <inheritdoc/>
        public void CancelPress() => _pressed = null;

        /// <inheritdoc/>
        public bool OnKey(ref KeyEvent e, int current, out bool isBack)
        {
            var forward = _list.IsRightToLeft ? Key.Left : Key.Right;
            var isArrow = e.Key is Key.Left or Key.Right;
            isBack = isArrow && e.Key != forward;
            if (current < 0 || (e.Modifiers & ~KeyModifiers.Alt) != 0)
            {
                return true;
            }

            var isAlone = e.Modifiers == KeyModifiers.None;
            if (_tree.HasFailed(current))
            {
                if (isAlone && e.Key is Key.Enter or Key.Space)
                {
                    e.IsHandled = true;
                    if (!e.IsRepeat)
                    {
                        _tree.GetItems(current).TryAgain();
                    }
                }
                else if (isAlone && isBack)
                {
                    e.IsHandled = true;
                    GoToParent(current);
                }

                return true;
            }

            if (isArrow && !isAlone)
            {
                e.IsHandled = true;
                OpenAll(current, !isBack);
                return true;
            }

            if (isAlone && e.PhysicalKey is PhysicalKey.NumPadAdd or PhysicalKey.NumPadSubtract)
            {
                e.IsHandled = true;
                _ = Open(current, e.PhysicalKey == PhysicalKey.NumPadAdd);
            }
            else if (isAlone && e.PhysicalKey == PhysicalKey.NumPadMultiply)
            {
                e.IsHandled = true;
                OpenAll(current, isOpen: true);
            }

            return e.IsHandled;
        }

        /// <inheritdoc/>
        public bool TryTurn(int index, bool isOpen) => _tree.HasChildren(index) && _tree.IsOpen(index) != isOpen && Open(index, isOpen);

        /// <summary>Goes to the first item in an open one.</summary>
        public void GoInto(int index)
        {
            if (_tree.GetEnd(index) > index + 1)
            {
                _list.Go(index + 1, KeyModifiers.None);
            }
        }

        /// <inheritdoc/>
        public bool GoToParent(int index)
        {
            var parent = _tree.GetParent(index);
            _list.Go(parent, KeyModifiers.None);
            return parent >= 0;
        }

        /// <inheritdoc/>
        public bool Open(ItemRow row, bool isOpen)
        {
            _list.Sync();
            return row.Bind.Index.Peek() is >= 0 and var index && Open(index, isOpen);
        }

        /// <inheritdoc/>
        public void Toggle(ItemRow row)
        {
            _list.Sync();
            if (row.Bind.Index.Peek() is >= 0 and var index)
            {
                _ = Open(index, !_tree.IsOpen(index));
            }
        }

        /// <inheritdoc/>
        public void TryAgain(TreeWaitingRow row)
        {
            _list.Sync();
            if (row.Bind.Index.Peek() is >= 0 and var index && index < _tree.Count && _tree.HasFailed(index))
            {
                _tree.GetItems(index).TryAgain();
            }
        }

        /// <inheritdoc/>
        public void KeepRenamed()
        {
            if (_renamed is not { Count: > 0 } renamed)
            {
                return;
            }

            _renamed = null;
            using var untracked = Run.Untracked();
            var (own, shown) = (_control.Expanded, Expanded);
            foreach (var (old, key) in renamed)
            {
                Rename(own, old, key);
                Rename(_list.Bind.Selection.Peek(), old, key);
                if (!ReferenceEquals(own, shown))
                {
                    Rename(shown, old, key);
                }
            }

            static void Rename(ItemSelection<TKey> keys, TKey old, TKey key)
            {
                var isIn = keys.Contains(old);
                if (isIn != keys.HasAll)
                {
                    _ = isIn ? keys.Remove(old) : keys.Add(old);
                    _ = isIn ? keys.Add(key) : keys.Remove(key);
                }
            }
        }

        private void KeepLater(bool isFirst)
        {
            if (isFirst && _list.SystemWindow?.Application is { } application)
            {
                // This can be the middle of a frame, in which nobody can change what is selected.
                application.Loop.Post(static state =>
                {
                    var part = (TreePart)state!;
                    part.KeepRenamed();
                    if (part._hidden is { } hidden)
                    {
                        part._hidden = null;
                        part._list.Bind.Selection.Peek().Remove(hidden);
                    }
                }, this);
            }
        }

        private ItemSelection<TKey> PeekExpanded()
        {
            using var untracked = Run.Untracked();
            return Expanded;
        }

        /// <summary>Finds the row of the last one of the first steps of a path, or -1.</summary>
        private int FindOnPath(IReadOnlyList<TreeStep<TKey>> path, int count)
        {
            var row = -1;
            for (var i = 0; i < count; i++)
            {
                var (parent, (key, place)) = (row, path[i]);
                row = place is { } known ? _tree.FindIn(parent, key, known) : -1;
                row = row < 0 ? _tree.FindIn(parent, key) : row;
                if (row < 0)
                {
                    break;
                }
            }

            return row;
        }

        /// <summary>Opens or closes an item.</summary>
        /// <returns>Whether it is so now. An item without something in it cannot be opened.</returns>
        private bool Open(int index, bool isOpen)
        {
            using var untracked = Run.Untracked();
            if (!_tree.IsLoaded(index) || (isOpen && !_tree.HasChildren(index)))
            {
                return false;
            }

            if (_tree.IsOpen(index) == isOpen)
            {
                return true;
            }

            var (expanded, key) = (Expanded, _list.GetKey(index));
            if (isOpen)
            {
                _tree.Toggles(index);
                _ = expanded.Add(key);
                if (_tree.GetItems(index) is { Error: not null } failed)
                {
                    failed.TryAgain();
                }
            }
            else
            {
                var lazy = _tree.GetItems(index).Lazy;
                LeaveBelow(index);
                _tree.Toggles(index);
                _ = expanded.Remove(key);
                _list.Sync();
                lazy?.CancelUnseen();
            }

            _list.Sync();
            return true;
        }

        /// <summary>Opens or closes an item with all in it that is here.</summary>
        private void OpenAll(int index, bool isOpen)
        {
            using var untracked = Run.Untracked();
            var keys = _tree.GetKeysBelow(index, withEmpty: !isOpen);
            if (isOpen)
            {
                Expanded.Add(keys);

                // What was never read has no keys below it, and begins with itself.
                _ = Open(index, isOpen: true);
            }
            else
            {
                var lazy = _tree.GetItems(index).Lazy;
                LeaveBelow(index);
                Expanded.Remove(keys);
                _list.Sync();
                lazy?.CancelUnseen();
            }

            _list.Sync();
        }

        /// <summary>What is hidden is neither the current item nor selected any more. Otherwise a key for the selection would do something with what nobody sees.</summary>
        private void LeaveBelow(int index)
        {
            var (end, current, selection) = (_tree.GetEnd(index), _list.Bind.CurrentIndex.Peek(), _list.Bind.Selection.Peek());
            var hidden = new List<TKey>();
            for (var i = _tree.FindLoaded(index + 1); i < end && !selection.HasAll && selection.Keys.Count > hidden.Count; i = _tree.FindLoaded(i + 1))
            {
                if (_list.GetKey(i) is var key && selection.Contains(key))
                {
                    hidden.Add(key);
                }
            }

            if (current > index && current < end)
            {
                _list.GoTo(index);
            }

            if (hidden.Count > 0)
            {
                _list.Select((hidden, _list.GetKey(index)), static (selection, keys) => selection.Replace([.. selection.Keys.Except(keys.hidden, selection.Comparer), keys.Item2]));
            }
        }

        /// <summary>Looks through all items that are here. It runs again when one of them has changed.</summary>
        private Found? Find()
        {
            if (_control.Search is not { } search || _tree.HasPagedRoots)
            {
                return _lastFound = null;
            }

            var (query, comparer, last) = (_control.LevelQuery, _control.Expanded.Comparer, _lastFound);
            var (hidden, parents) = (new HashSet<TKey>(comparer), new HashSet<TKey>(comparer));
            _tree.Search(search, query.Filter, hidden, parents);
            var isSameSearch = last is not null && last.Search == search && last.Filter == query.Filter;
            if (isSameSearch && last!.Hidden.SetEquals(hidden) && last.Parents.SetEquals(parents))
            {
                return last;
            }

            var open = new ItemSelection<TKey>(comparer);
            if (isSameSearch)
            {
                // What somebody has closed stays so, but what has come around a new find is open.
                using var untracked = Run.Untracked();
                open.CopyFrom(last!.Open);
                open.Add(parents.Where(key => !last.Parents.Contains(key)));
            }
            else
            {
                open.Add(parents);
            }

            return _lastFound = new Found(_list, search, query.Filter, hidden, parents, open);
        }

        /// <summary>What somebody has found in the tree.</summary>
        /// <param name="list">The list.</param>
        /// <param name="search">What they look for.</param>
        /// <param name="filter">What each level shows without the search.</param>
        /// <param name="hidden">The items that neither match, nor have one in them or around them that does. Without those in them.</param>
        /// <param name="parents">The items around those that match.</param>
        /// <param name="open">Which items are open during the search.</param>
        private sealed class Found(ItemsView<T, TKey> list, Func<T, bool> search, Func<T, bool>? filter, HashSet<TKey> hidden, HashSet<TKey> parents, ItemSelection<TKey> open)
        {
            public Func<T, bool> Search => search;

            public Func<T, bool>? Filter => filter;

            public HashSet<TKey> Hidden => hidden;

            public HashSet<TKey> Parents => parents;

            public ItemSelection<TKey> Open => open;

            /// <summary>Gets what each level shows. It is the same as long as this is.</summary>
            public Func<T, bool> Shows { get; } = item => (filter is null || filter(item)) && !hidden.Contains(list.GetKey(item));
        }
    }
}
