// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What all lists have in common that show the items of a type. See <see cref="ItemsView"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <remarks>
/// A key belongs to one item, and says which one is selected and which one is the current one. The list does not look for a key that is there twice, because this would cost much for
/// very many items. Both rows are shown then, and are selected together. When one of the two items is written over the other one, what somebody has begun in its row stays there.
/// </remarks>
public abstract partial class ItemsView<T, TKey> : ItemsView
    where TKey : notnull
{
    private readonly ItemsSource<T> _source;
    private readonly Func<T, TKey> _getKey;

    // What the list shows: the source, or a view of it.
    private ItemsSource<T> _items;
    private ViewedItems<T>? _view;

    // Where the rows are in the history of the list.
    private long _position;
    private TKey? _currentKey;
    private TKey? _rangeKey;

    // The keys that are looked for after a change, and where they are. It is used again and again.
    private Dictionary<TKey, int>? _wanted;

    // Somebody has selected something, so the selection outlives a hot reload.
    private bool _isUsed;

    private protected ItemsView(ItemsSource<T> source, Func<T, TKey> getKey)
    {
        ArgumentNullException.ThrowIfNull(getKey);
        (_source, _items, _getKey) = (source, source, getKey);
    }

    /// <summary>Called when somebody wants to use an item: with a double click, with Enter, or with a screen reader.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? Activated;

    /// <summary>Gets or sets which items are selected. The app can read and change it, and share it.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ItemSelection<TKey> Selection { get; set; } = new();

    /// <summary>Gets or sets what gets the text by which somebody finds an item with the first letters of it. Without it the text of an item that is a string is taken.</summary>
    [Bindable]
    public partial Func<T, string?>? ItemText { get; set; }

    /// <summary>Gets which items the list shows. A run that reads it runs again when it is another one.</summary>
    private protected virtual ItemsQuery<T> Query => default;

    /// <inheritdoc/>
    private protected override bool HasActivation => HasListener(ActivatedEvent);

    /// <summary>Gets the current item as the list has seen it last. The items can have changed since.</summary>
    [Bindable]
    private partial T? CurrentItem { get; set; }

    /// <summary>Gets the item to which the keys have gone.</summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether there is one.</returns>
    public bool TryGetCurrent([MaybeNullWhen(false)] out T item)
    {
        item = CurrentItem;
        return CurrentIndex >= 0;
    }

    /// <summary>Finds an item by its key, with the comparer of the <see cref="Selection"/>. It looks at one after the other.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The index of its row, or -1.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <remarks>It takes the last changes of the items first, so what has just been added is found.</remarks>
    public int IndexOf(TKey key)
    {
        VerifyAccess();
        Sync();
        for (var i = 0; i < _items.Count; i++)
        {
            if (Has(i, key))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The selection says which keys are the same, so that the current row and the selected rows agree.</summary>
    private bool IsSameKey(TKey a, TKey? b) => Bind.Selection.Peek().Comparer.Equals(a, b);

    internal T GetItem(int index) => _items[index];

    internal TKey GetKey(int index) => GetKey(_items[index]);

    internal TKey GetKey(T item) => _getKey(item) ?? throw new InvalidOperationException($"{this} has an item without a key: {item}.");

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is not ItemsView<T, TKey> list)
        {
            return;
        }

        if (list._isUsed && !Bind.Selection.IsBound && !ReferenceEquals(Bind.Selection.Peek(), list.Bind.Selection.Peek()))
        {
            _isUsed = true;
            Bind.Selection.Peek().CopyFrom(list.Bind.Selection.Peek());
        }

        if (list.Bind.CurrentIndex.Peek() is >= 0 and var current)
        {
            SyncItems();
            var hasMoved = current >= _items.Count || !IsSameKey(GetKey(current), list._currentKey);
            SetCurrentIndex(hasMoved ? IndexOf(list._currentKey!) : current);
        }
    }

    /// <inheritdoc/>
    internal sealed override void SyncItems()
    {
        var isSame = UseView();
        var last = _position;
        var isKnown = _items.TryGetChanges(ref _position, out var changes) && isSame;
        if (isSame && last == _position)
        {
            return;
        }

        // Keys and texts are code of the app, and what they read must not find the rows again.
        using var untracked = Run.Untracked();
        var (old, range, top) = (Bind.CurrentIndex.Peek(), RangeStart, GetSeenTop());
        var (first, end) = (0, _items.Count);
        if (isKnown)
        {
            (first, end) = (0, 0);
            foreach (var change in changes)
            {
                ApplyChange(change);
                (first, end) = AddTouched(first, end, change);
            }
        }

        FindAgain(first, end, isReset: !isKnown, old, range, top);
    }

    /// <summary>Lets the list show the items of the query.</summary>
    /// <returns>Whether it takes them from the same place as before.</returns>
    private bool UseView()
    {
        var query = Query;
        var last = _items;
        if (query.IsEmpty)
        {
            (_items, _view) = (_source, null);
        }
        else
        {
            _items = _view ??= new ViewedItems<T>(_source);
            _view.Set(query);
        }

        return ReferenceEquals(last, _items);
    }

    /// <summary>Widens a range, so that it has each item that a change has written, brought or moved, and still those from before.</summary>
    private static (int First, int End) AddTouched(int first, int end, in ListChange change)
    {
        var (index, after) = (change.Index, change.Index + change.Count);
        switch (change.Kind)
        {
            case ListChangeKind.Insert:
                (first, end) = (first >= index ? first + change.Count : first, end > index ? end + change.Count : end);
                break;
            case ListChangeKind.Remove:
                (first, end) = (Move(first), Move(end));
                return first < end ? (first, end) : (0, 0);
            case ListChangeKind.Move:
                (index, after) = (Math.Min(index, change.OldIndex), Math.Max(after, change.OldIndex + change.Count));
                break;
        }

        return first < end ? (Math.Min(first, index), Math.Max(end, after)) : (index, after);

        int Move(int place) => place <= index ? place : Math.Max(index, place - (after - index));
    }

    /// <summary>
    /// Gives the rows their items, after changes. An item can have another place without a change that says so: the app has sorted the list by writing each item to its new place, or has
    /// taken all out and in again. Such an item is found by its key, among those that the changes have touched.
    /// </summary>
    private void FindAgain(int first, int end, bool isReset, int old, int range, double top)
    {
        var hasLostCurrent = old >= 0 && (isReset || !Has(Bind.CurrentIndex.Peek(), _currentKey));
        var hasLostRange = range >= 0 && (isReset || !Has(RangeStart, _rangeKey));
        var comparer = Bind.Selection.Peek().Comparer;
        var wanted = _wanted is { } last && ReferenceEquals(last.Comparer, comparer) ? last : _wanted = new Dictionary<TKey, int>(comparer);
        try
        {
            if (hasLostCurrent)
            {
                wanted[_currentKey!] = -1;
            }

            if (hasLostRange)
            {
                wanted[_rangeKey!] = -1;
            }

            foreach (var row in Rows.Rows)
            {
                if (row.IsHeader)
                {
                    FindGroupAgain(row, isReset);
                    continue;
                }

                var (slot, index) = ((Slot)row.Slot!, row.Bind.Index.Peek());
                if (!isReset && Has(index, slot.Key))
                {
                    slot.Item.Value = _items[index];
                }
                else
                {
                    row.Index = -1;
                    wanted[slot.Key] = -1;
                }
            }

            for (var (i, missing) = (first, wanted.Count); i < end && missing > 0; i++)
            {
                if (_items.IsHeader(i))
                {
                    continue;
                }

                var key = GetKey(i);
                if (wanted.TryGetValue(key, out var place) && place < 0)
                {
                    wanted[key] = i;
                    missing--;
                }
            }

            var found = hasLostCurrent ? wanted[_currentKey!] : -1;
            if (hasLostRange)
            {
                RangeStart = wanted[_rangeKey!];
            }

            foreach (var row in Rows.Rows)
            {
                if (row.Slot is Slot slot && row.Bind.Index.Peek() < 0 && wanted[slot.Key] is >= 0 and var index)
                {
                    // The first of two rows with the same key gets the item.
                    wanted[slot.Key] = -1;
                    row.Index = index;
                    slot.Item.Value = _items[index];
                }
            }

            FinishChanges(_items.ItemCount, isReset ? _items.Count : -1, old, found, hasLostCurrent && found < 0, top);
        }
        finally
        {
            wanted.Clear();
        }
    }

    /// <summary>The headers that can be seen show their group as it is now.</summary>
    private void FindGroupAgain(ItemRow row, bool isReset)
    {
        var index = row.Bind.Index.Peek();
        if (!isReset && (uint)index < (uint)_items.Count && _items.IsHeader(index))
        {
            ((State<ListGroup>)row.Slot!).Value = _items.FindGroup(index)!.Value.Group;
        }
        else
        {
            row.Index = -1;
        }
    }

    private bool Has(int index, TKey? key) => (uint)index < (uint)_items.Count && !_items.IsHeader(index) && IsSameKey(GetKey(index), key);

    /// <inheritdoc/>
    internal sealed override ItemRow CreateRow(int index)
    {
        using var untracked = Run.Untracked();
        if (_items.IsHeader(index))
        {
            var group = new State<ListGroup>(_items.FindGroup(index)!.Value.Group);
            var header = CreateHeader(group);
            header.Slot = group;
            return header;
        }

        var item = _items[index];
        var slot = new Slot(new State<T>(item), GetKey(item));
        var row = CreateRow(slot.Item);
        row.Slot = slot;
        return row;
    }

    /// <inheritdoc/>
    internal sealed override void SetItem(ItemRow row, int index)
    {
        using var untracked = Run.Untracked();
        if (row.Slot is State<ListGroup> group)
        {
            group.Value = _items.FindGroup(index)!.Value.Group;
            return;
        }

        var slot = (Slot)row.Slot!;
        var item = _items[index];
        slot.Key = GetKey(item);
        slot.Item.Value = item;
    }

    private protected abstract ItemRow CreateRow(State<T> item);

    /// <summary>Makes the row for the header of a group.</summary>
    private protected virtual ItemRow CreateHeader(State<ListGroup> group) => throw new NotSupportedException();

    /// <inheritdoc/>
    internal sealed override bool IsHeader(int index) => (uint)index < (uint)_items.Count && _items.IsHeader(index);

    /// <inheritdoc/>
    internal sealed override (int First, int End)? FindGroup(int index) => _items.FindGroup(index) is var (_, first, end) ? (first, end) : null;

    /// <inheritdoc/>
    private protected sealed override int GetItemsBefore(int index) => _items.GetItemsBefore(index);

    /// <inheritdoc/>
    private protected sealed override int GetRow(int item) => _items.GetRow(item);

    /// <inheritdoc/>
    private protected sealed override string? GetItemText(int index) => ItemText is { } get ? get(_items[index]) : _items[index] as string;

    /// <inheritdoc/>
    private protected sealed override bool IsItemSelected(int index) => Selection.Contains(GetKey(index));

    /// <inheritdoc/>
    private protected sealed override void SelectOnly(int index) => Select(GetKey(index), static (selection, key) => selection.Set(key));

    /// <inheritdoc/>
    private protected sealed override void Toggle(int index) => Select(GetKey(index), static (selection, key) =>
    {
        if (!selection.Remove(key))
        {
            selection.Add(key);
        }
    });

    /// <inheritdoc/>
    private protected sealed override void SelectRange(int from, int to, bool keepsOthers)
        => Select((List: this, From: Math.Min(from, to), To: Math.Max(from, to), Keeps: keepsOthers), static (selection, range) =>
        {
            var keys = range.List.GetKeys(range.From, range.To);
            if (range.Keeps)
            {
                selection.Add(keys);
            }
            else
            {
                selection.Replace(keys);
            }
        });

    /// <inheritdoc/>
    private protected sealed override void SelectAll() => Select(0, static (selection, _) => selection.SetAll());

    /// <summary>Lets a person or a program change the selection.</summary>
    private void Select<TState>(TState state, Action<ItemSelection<TKey>, TState> change)
    {
        var selection = Bind.Selection.Peek();
        var version = selection.Version;
        change(selection, state);
        if (selection.Version != version)
        {
            _isUsed = true;
            Raise(SelectionChangedEvent);
        }
    }

    /// <inheritdoc/>
    private protected sealed override RoutedEventArgs? CreateActivation(int index) => HasListener(ActivatedEvent) ? new ChosenEventArgs<T>(_items[index]) : null;

    /// <inheritdoc/>
    private protected sealed override void Activate(RoutedEventArgs activation) => Raise(ActivatedEvent, (ChosenEventArgs<T>)activation);

    /// <inheritdoc/>
    private protected sealed override void OnCurrentChanged()
        => (CurrentItem, _currentKey) = Bind.CurrentIndex.Peek() is >= 0 and var index && index < _items.Count ? (_items[index], GetKey(index)) : default;

    /// <inheritdoc/>
    private protected sealed override void OnRangeStarted() => _rangeKey = RangeStart is >= 0 and var index && index < _items.Count ? GetKey(index) : default;

    private IEnumerable<TKey> GetKeys(int first, int last)
    {
        for (var i = first; i <= last; i++)
        {
            if (!IsHeader(i))
            {
                yield return GetKey(i);
            }
        }
    }

    /// <summary>What a row keeps of its item.</summary>
    private sealed class Slot(State<T> item, TKey key)
    {
        public State<T> Item => item;

        public TKey Key { get; set; } = key;
    }
}
