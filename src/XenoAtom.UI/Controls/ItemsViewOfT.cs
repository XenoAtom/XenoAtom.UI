// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What all lists have in common that show the items of a type. See <see cref="ItemsView"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <remarks>
/// A key belongs to one item, and says which one is selected and which one is the current one. The list does not look for a key that is there twice, because this would cost much for
/// very many items. Both rows are shown then, and are selected together.
/// </remarks>
public abstract partial class ItemsView<T, TKey> : ItemsView
    where TKey : notnull
{
    private readonly BindableList<T> _items;
    private readonly Func<T, TKey> _getKey;

    // Where the rows are in the history of the list.
    private long _position;
    private TKey? _currentKey;

    // Somebody has selected something, so the selection outlives a hot reload.
    private bool _isUsed;

    private protected ItemsView(BindableList<T> items, Func<T, TKey> getKey)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(getKey);
        (_items, _getKey) = (items, getKey);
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

    /// <inheritdoc/>
    private protected override bool HasActivation => HasListener(ActivatedEvent);

    /// <summary>Gets the item to which the keys have gone.</summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether there is one.</returns>
    public bool TryGetCurrent([MaybeNullWhen(false)] out T item)
    {
        if (CurrentIndex is >= 0 and var index && index < _items.Count)
        {
            item = _items[index];
            return true;
        }

        item = default;
        return false;
    }

    /// <summary>Finds an item by its key, with the comparer of the <see cref="Selection"/>. It looks at one after the other.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The index, or -1.</returns>
    public int IndexOf(TKey key)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (IsSameKey(GetKey(i), key))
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
        var last = _position;
        var isKnown = _items.TryGetChanges(ref _position, out var changes);
        if (last == _position)
        {
            return;
        }

        // Keys and texts are code of the app, and what they read must not find the rows again.
        using var untracked = Run.Untracked();
        if (isKnown)
        {
            var isReplaced = false;
            foreach (var change in changes)
            {
                ApplyChange(change);
                isReplaced |= change.Kind == ListChangeKind.Replace;
            }

            if (isReplaced && Bind.CurrentIndex.Peek() is >= 0 and var current && !IsSameKey(GetKey(current), _currentKey))
            {
                // Somebody has sorted the list by writing each item to its new place.
                FindAgain();
            }
        }
        else
        {
            FindAgain();
        }

        // Only now the indices are those of the items in the list.
        OnCurrentChanged();
        for (var i = Rows.Rows.Length - 1; i >= 0; i--)
        {
            var row = Rows.Rows[i];
            var slot = (Slot)row.Slot!;
            var item = _items[row.Index];
            if (IsSameKey(GetKey(item), slot.Key))
            {
                slot.Item.Value = item;
            }
            else
            {
                Rows.Release(row);
            }
        }
    }

    /// <inheritdoc/>
    internal sealed override ItemRow CreateRow(int index)
    {
        using var untracked = Run.Untracked();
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
        var slot = (Slot)row.Slot!;
        var item = _items[index];
        slot.Key = GetKey(item);
        slot.Item.Value = item;
    }

    private protected abstract ItemRow CreateRow(State<T> item);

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
            if (!range.Keeps)
            {
                selection.Clear();
            }

            selection.Add(range.List.GetKeys(range.From, range.To));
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
    private protected sealed override void Activate(int index)
    {
        if (HasListener(ActivatedEvent))
        {
            Raise(ActivatedEvent, new ChosenEventArgs<T>(_items[index]));
        }
    }

    /// <inheritdoc/>
    private protected sealed override void OnCurrentChanged() => _currentKey = Bind.CurrentIndex.Peek() is >= 0 and var index && index < _items.Count ? GetKey(index) : default;

    private IEnumerable<TKey> GetKeys(int first, int last)
    {
        for (var i = first; i <= last; i++)
        {
            if (CanUse(i))
            {
                yield return GetKey(i);
            }
        }
    }

    /// <summary>Nobody knows what has changed, so the items that the list shows are found by their keys.</summary>
    private void FindAgain()
    {
        var (current, start) = (Bind.CurrentIndex.Peek(), RangeStart);
        var wanted = new Dictionary<TKey, int>(Bind.Selection.Peek().Comparer);
        if (current >= 0)
        {
            wanted[_currentKey!] = -1;
        }

        foreach (var row in Rows.Rows)
        {
            wanted[((Slot)row.Slot!).Key] = -1;
        }

        var missing = wanted.Count;
        for (var i = 0; i < _items.Count && missing > 0; i++)
        {
            ref var place = ref CollectionsMarshal.GetValueRefOrNullRef(wanted, GetKey(i));
            if (!Unsafe.IsNullRef(ref place) && place < 0)
            {
                place = i;
                missing--;
            }
        }

        var next = current >= 0 ? wanted[_currentKey!] : -1;
        foreach (var row in Rows.Rows)
        {
            // The first of two rows with the same key gets the item.
            ref var place = ref CollectionsMarshal.GetValueRefOrNullRef(wanted, ((Slot)row.Slot!).Key);
            (row.Index, place) = (place, -1);
        }

        ResetItems(_items.Count, next, start == current ? next : -1);
    }

    /// <summary>What a row keeps of its item.</summary>
    private sealed class Slot(State<T> item, TKey key)
    {
        public State<T> Item => item;

        public TKey Key { get; set; } = key;
    }
}
