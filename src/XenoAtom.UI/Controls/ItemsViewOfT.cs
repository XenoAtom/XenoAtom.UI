// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using XenoAtom.UI.Helpers;
using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What all lists have in common that show the items of a type. See <see cref="ItemsView"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <remarks>
/// A key belongs to one item, and says which one is selected and which one is the current one. The list does not look for a key that is there twice, because this would cost much for
/// very many items. Both rows are shown then, and are selected together. When one of the two items is written over the other one, what somebody has begun in its row stays there.
/// </remarks>
public abstract partial class ItemsView<T, TKey> : ItemsView, IRowItems<T>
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

    // With items that are loaded later: whether the two keys are known, the row that had the current one, and whether that item has not come again since all items were other ones.
    private bool _isCurrentKnown;
    private bool _isRangeKnown;
    private bool _isCurrentMissing;
    private int _currentRow = -1;

    // The name of the group whose header is the current row, and whether somebody has closed or opened one.
    private string? _currentGroup;
    private bool _hasTurnedGroups;

    // A row that was selected before its item was there, or -1, and what gets the keys of a range.
    private (int Index, ItemSelection<TKey> Selection, int Version)? _selectsLater;
    private Func<State<ListGroup>, Visual>? _groupHeader;
    private CancellationTokenSource? _rangeWork;

    // The keys that are looked for after a change, and where they are. It is used again and again.
    private Dictionary<TKey, int>? _wanted;

    // Where the source has the items of the rows that are seen, while their new order comes.
    private readonly List<int> _seenNumbers = [];

    // Shows the actions of the rows, when the app has some.
    private RowActions<T>? _actions;

    // Somebody has selected something, so the selection outlives a hot reload.
    private bool _isUsed;

    private protected ItemsView(ItemsSource<T> source, Func<T, TKey> getKey)
    {
        ArgumentNullException.ThrowIfNull(getKey);
        (_source, _items, _getKey) = (source, source, getKey);
        source.Changed = OnSourceChanged;
    }

    /// <summary>Called when somebody wants to use an item: with a double click, with Enter, or with a screen reader.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? Activated;

    /// <summary>
    /// Called when somebody wants to open an item beside what is open, such as in a new tab: with the middle button, or with Ctrl (Command on macOS) and Enter. Where not several items can be selected,
    /// also with Ctrl and a click. The selection stays as it is.
    /// </summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? ActivatedApart;

    /// <summary>Gets or sets which items are selected. The app can read and change it, and share it.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ItemSelection<TKey> Selection { get; set; } = new();

    /// <summary>Gets or sets what gets the text by which somebody finds an item with the first letters of it. Without it the text of an item that is a string is taken.</summary>
    [Bindable]
    public partial Func<T, string?>? ItemText { get; set; }

    /// <summary>Gets or sets what says whether the list shows an item, or <see langword="null"/> for all. <c>Filter</c> binds it.</summary>
    /// <remarks>
    /// What the filter reads of an item is no dependency. An item that is written again into the <see cref="BindableList{T}"/> is looked at again, and <see cref="Refresh"/> looks at all.
    /// </remarks>
    [Bindable]
    public partial Func<T, bool>? ItemFilter { get; set; }

    /// <summary>
    /// Gets or sets what compares two items for the order of the rows, or <see langword="null"/> for the order of the items. Items that are equal stay in their order.
    /// <c>Order</c> binds it.
    /// </summary>
    /// <remarks>
    /// What it reads of an item is no dependency, as with <see cref="ItemFilter"/>. A <see cref="LogView"/> and a <see cref="DocumentFlow"/> keep their items in their order, and throw an
    /// <see cref="InvalidOperationException"/> when they show them.
    /// </remarks>
    [Bindable]
    public partial Comparison<T>? ItemOrder { get; set; }

    /// <summary>
    /// Gets or sets what gets the name of the group of an item, or <see langword="null"/> without groups. Items with the same name are together under a header, which stays at the top while its
    /// items are scrolled.
    /// </summary>
    /// <remarks>
    /// The header is a row too and has an index, but it is no item: nobody can select it, and the keys go past it. What the function reads of an item is no dependency, as with
    /// <see cref="ItemFilter"/>. A <see cref="TreeView{T, TKey}"/>, a <see cref="LogView"/> and a <see cref="DocumentFlow"/> cannot have groups, and throw an
    /// <see cref="InvalidOperationException"/> when they show their items.
    /// </remarks>
    [Bindable]
    public partial Func<T, string>? ItemGroup { get; set; }

    /// <summary>Gets or sets what compares the names of two groups, or <see langword="null"/> for the alphabet.</summary>
    [Bindable]
    public partial Comparison<string>? GroupOrder { get; set; }

    /// <summary>Gets or sets what makes the visual of a header, or <see langword="null"/> for one with the name and the number of the items. Another group can get the visual later, as with a row.</summary>
    [Bindable]
    public partial Func<State<ListGroup>, Visual>? GroupHeader { get; set; }

    /// <summary>
    /// Gets or sets what a user can do with an item: buttons at the end of its row, which are there while the pointer is over the row or the keys have gone to it. They are also the first entries of its
    /// menu, for who has no pointer, and when a narrow row has no room for all of them. By default there are none.
    /// </summary>
    /// <remarks>
    /// A button is about the item of its row, whatever is selected. A menu for several items does not have it: <see cref="ItemMenu"/> has what is for all of them. A <see cref="LogView"/> and a
    /// <see cref="DocumentFlow"/> have rows without buttons, and throw an <see cref="InvalidOperationException"/> when they show them.
    /// With a <see cref="BindableList{T}"/> the app can add and remove actions later.
    /// </remarks>
    [Bindable]
    public partial IReadOnlyList<ItemAction<T>> ItemActions { get; set; } = [];

    /// <summary>
    /// Gets or sets what makes the menu of an item, or <see langword="null"/>. It opens with the button behind the <see cref="ItemActions"/>, with the right button, with a finger that stays, and
    /// with the menu key.
    /// </summary>
    /// <remarks>
    /// It is about all selected items when the row is one of them, see <see cref="ItemMenu{T}"/>. When one of them is not loaded, no menu opens, because the app could not do the same with all. An
    /// app with a <c>ContextMenu</c> at the list keeps that for the right button and the key.
    /// </remarks>
    [Bindable]
    public partial ItemMenu<T>? ItemMenu { get; set; }

    [Bindable]
    private protected partial int Refreshes { get; set; }

    /// <summary>Gets which items the list shows. A run that reads it runs again when it is another one.</summary>
    private protected virtual ItemsQuery<T> Query => new(ItemFilter, ItemOrder, ItemGroup, GroupOrder, UIStrings.Of(this).Language, Refreshes);

    /// <summary>Gets the query of a list whose items stay in their order.</summary>
    /// <exception cref="InvalidOperationException">The app wants another order, or groups.</exception>
    private protected ItemsQuery<T> GetFilterOnly(Func<T, bool>? filter)
        => ItemOrder is null && ItemGroup is null ? new(filter, null, null, null, null, Refreshes)
            : throw new InvalidOperationException($"{this} keeps its items in their order, so it cannot sort or group them.");

    /// <summary>Gets a number that is another one after each change of what the list shows.</summary>
    private protected int ItemsVersion { get; private set; }

    /// <summary>Gets whether the items are loaded when somebody looks at them.</summary>
    private protected bool IsPaged => _source.IsPaged;

    /// <inheritdoc/>
    private protected override bool HasActivation => HasListener(ActivatedEvent);

    /// <inheritdoc/>
    private protected sealed override bool HasActivationApart => HasListener(ActivatedApartEvent);

    /// <summary>Gets the current item as the list has seen it last. The items can have changed since.</summary>
    [Bindable]
    private partial (bool IsHere, T? Item) CurrentItem { get; set; }

    /// <summary>Asks the <see cref="ItemFilter"/> and the <see cref="ItemOrder"/> again for all items, because something in them has changed.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Refresh()
    {
        VerifyAccess();
        Refreshes = Bind.Refreshes.Peek() + 1;
    }

    /// <summary>Gets the item to which the keys have gone.</summary>
    /// <param name="item">The item.</param>
    /// <returns>Whether there is one. One that is still on its way does not count.</returns>
    public bool TryGetCurrent([MaybeNullWhen(false)] out T item)
    {
        (var isHere, item) = CurrentItem;
        return isHere;
    }

    /// <summary>Finds an item by its key, with the comparer of the <see cref="Selection"/>. It looks at one after the other.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The index of its row, or -1.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <remarks>It takes the last changes of the items first, so what has just been added is found. Of <see cref="PagedItems{T}"/> it knows only those that are here.</remarks>
    public int IndexOf(TKey key)
    {
        VerifyAccess();
        Sync();
        for (var i = _items.FindLoaded(0); i < _items.Count; i = _items.FindLoaded(i + 1))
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

    /// <summary>Gets the part for drag and drop. The list has it from the first call on.</summary>
    private protected RowDrag<T, TKey> Drags
    {
        get
        {
            if (RowDrag is not RowDrag<T, TKey> drags)
            {
                RowDrag = drags = new RowDrag<T, TKey>(this);
            }

            return drags;
        }
    }

    /// <summary>Gets the list of the app when the rows are its items in their order, and otherwise <see langword="null"/>.</summary>
    internal BindableList<T>? MovableItems => _view is null && _source is ListItems<T> source ? source.Items : null;

    /// <summary>Takes the changes of the items, before somebody uses an index.</summary>
    internal void UpdateNow() => Sync();

    /// <summary>Gets whether the rows have room for actions.</summary>
    private protected virtual bool HasRowActions => true;

    /// <inheritdoc/>
    private protected sealed override void UpdateActions()
    {
        var (actions, menu) = (ItemActions, ItemMenu);
        if (_actions is null)
        {
            if ((actions.Count > 0 ? actions[0].CreatePart : menu?.CreatePart) is not { } create)
            {
                return;
            }

            _actions = HasRowActions ? create(this, this) : throw new InvalidOperationException($"{this} has rows without actions and without a menu.");
        }

        _actions.Update(actions, menu);
    }

    /// <inheritdoc/>
    internal sealed override bool HasMenuFor(ItemRow row)
    {
        if (row.Slot is not Slot slot)
        {
            return false;
        }

        if (ItemMenu is { } menu && menu.ShownWhen?.Invoke(slot.Item.Value) != false)
        {
            return true;
        }

        var actions = ItemActions;
        for (var i = 0; i < actions.Count; i++)
        {
            if (actions[i].ShownWhen?.Invoke(slot.Item.Value) != false)
            {
                return true;
            }
        }

        return false;
    }

    State<T> IRowItems<T>.GetItemOf(ItemRow row) => ((Slot)row.Slot!).Item;

    object IRowItems<T>.GetKeyOf(ItemRow row) => ((Slot)row.Slot!).Key;

    bool IRowItems<T>.HasKey(ItemRow row, object key) => row.Slot is Slot slot && row.Bind.Index.Peek() >= 0 && Bind.Selection.Peek().Comparer.Equals(slot.Key, (TKey)key);

    bool IRowItems<T>.HasAll(object keys)
    {
        foreach (var key in (TKey[])keys)
        {
            if (IndexOf(key) < 0)
            {
                return false;
            }
        }

        return true;
    }

    IReadOnlyList<T>? IRowItems<T>.GetItemsWith(ItemRow row, out object? keys)
    {
        keys = null;
        Sync();
        if (row.Bind.Index.Peek() is not (>= 0 and var index) || GetDraggedRows(index) is not { } rows)
        {
            return null;
        }

        var items = new T[rows.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = _items[rows[i]];
        }

        keys = Array.ConvertAll(items, GetKey);
        return items;
    }

    /// <inheritdoc/>
    internal sealed override Func<(int First, int Count)?> WatchNew()
    {
        // To compare more of them would take longer than a frame.
        const int Most = 20_000;
        UpdateNow();
        if (RowCount > Most)
        {
            return static () => null;
        }

        var keys = new HashSet<TKey>(RowCount, Bind.Selection.Peek().Comparer);
        for (var i = 0; i < RowCount; i++)
        {
            if (GetKeyAt(i) is (true, { } key))
            {
                keys.Add(key);
            }
        }

        return () =>
        {
            UpdateNow();
            for (var i = 0; i < RowCount; i++)
            {
                if (!IsNew(i))
                {
                    continue;
                }

                var end = i + 1;
                while (end < RowCount && IsNew(end))
                {
                    end++;
                }

                return (i, end - i);
            }

            return null;
        };

        bool IsNew(int index) => GetKeyAt(index) is (true, { } key) && !keys.Contains(key);
    }

    /// <inheritdoc/>
    internal sealed override RectF64? FindInWindow(int index)
    {
        UpdateNow();
        if ((uint)index >= (uint)RowCount)
        {
            return null;
        }

        var (origin, bounds) = (Rows.GetPositionInWindow(), Rows.GetBounds(index));
        var (corner, viewport) = (ScrollPart.GetPositionInWindow(), ScrollPart.Bind.Viewport.Peek());
        var place = bounds.Offset(new SizeF64(origin.X, origin.Y));
        return place.Bottom < corner.Y + viewport.Top || place.Top > corner.Y + viewport.Bottom ? null : place;
    }

    /// <summary>Gets whether a row stands for no item at all.</summary>
    private protected bool HasNoItem(int row) => _items.HasNoItem(row);

    /// <summary>Gets the list of the app with the item of a row, and its index there, or nothing when the items come from a server.</summary>
    private protected (BindableList<T>? List, int Index) GetSourcePlace(int row) => _source switch
    {
        ListItems<T> { Items: var items } => (items, _view is null ? row : _view.GetNumber(row)),
        TreeSource<T, TKey> tree => tree.GetSourcePlace(row),
        _ => (null, -1),
    };

    /// <summary>Items into which something is written one after the other. Each is found again as it is then, whatever the app has done for those before it.</summary>
    private protected sealed class WrittenItems(ItemsView<T, TKey> owner)
    {
        private readonly Dictionary<BindableList<T>, FollowedItems<T, TKey>> _lists = new(ReferenceEqualityComparer.Instance as IEqualityComparer<BindableList<T>>);
        private readonly List<(TKey Key, FollowedItems<T, TKey>? List, int Number, int Row)> _items = [];

        /// <summary>Adds the item of a row. All are added before the first one is written.</summary>
        public void Add(int row) => _items.Add(Create(owner.GetKey(row), row));

        /// <summary>Gets an item.</summary>
        /// <returns>Whether it is still there.</returns>
        public bool TryGet(int index, [MaybeNullWhen(false)] out T item)
        {
            var (key, list, number, row) = _items[index];
            if (owner._source is not ListItems<T>)
            {
                // The item around it can have another list by now, and it can be in another one.
                owner.Sync();
                if (list is null || list.Find(number) < 0 || (owner._source is TreeSource<T, TKey> tree && !tree.HasList(list.List, row)))
                {
                    row = owner.Has(row, key) ? row : owner.IndexOf(key);
                    if (owner.GetKeyAt(row).IsHere)
                    {
                        _items[index] = Create(key, row);
                        item = owner._items[row];
                        return true;
                    }
                }
            }

            // A filter can hide it meanwhile, and its list still has it.
            var at = list?.Find(number) ?? -1;
            item = at >= 0 ? list!.List[at] : default;
            return at >= 0;
        }

        /// <summary>Takes over what the app has done with a value for an item.</summary>
        /// <param name="index">The number of the item.</param>
        /// <param name="item">What <see cref="TryGet"/> has given.</param>
        /// <param name="hasValue">Gets whether an item has the value.</param>
        /// <returns>Whether it is known which item it is now, or that it has gone.</returns>
        public bool OnWritten(int index, T item, Func<T, bool> hasValue)
        {
            var (key, list, number, row) = _items[index];
            var isKnown = list?.Follow(number, hasValue) ?? true;

            // An object can have got another key itself. For one in whose place another one has come it is the old key.
            key = list?.Find(number) is >= 0 and var at ? owner.GetKey(list.List[at]) : owner.GetKey(item);
            _items[index] = (key, list, number, row);
            return isKnown;
        }

        private (TKey Key, FollowedItems<T, TKey>? List, int Number, int Row) Create(TKey key, int row)
        {
            var (list, index) = owner.GetSourcePlace(row);
            if (list is null)
            {
                return (key, null, -1, row);
            }

            if (!_lists.TryGetValue(list, out var followed))
            {
                _lists.Add(list, followed = new FollowedItems<T, TKey>(list, owner.GetKey, owner.Bind.Selection.Peek().Comparer));
            }

            return (key, followed, followed.GetNumber(index), row);
        }
    }

    /// <summary>Gets a mark for <see cref="TryFollow"/>.</summary>
    private protected static long MarkChanges(BindableList<T>? list)
    {
        var position = 0L;
        _ = list?.TryGetChanges(ref position, out _);
        return position;
    }

    /// <summary>Follows an item in its list through what the app has done since a mark. The item can have another key now, so nobody could look for it.</summary>
    /// <param name="list">The list.</param>
    /// <param name="position">The mark.</param>
    /// <param name="index">Where the item was. It gets where it is now.</param>
    /// <returns>Whether it is there for sure.</returns>
    private protected static bool TryFollow(BindableList<T> list, long position, ref int index)
    {
        if (!list.TryGetChanges(ref position, out var changes))
        {
            return false;
        }

        var (place, isOut, isOther, hasOthers) = (index, false, false, false);
        foreach (var (kind, at, count, old) in changes)
        {
            switch (kind)
            {
                case ListChangeKind.Insert when isOut && count == 1:
                    // The app has taken it out, and puts the new one where it belongs.
                    (place, isOut) = (at, false);
                    break;
                case ListChangeKind.Insert when !isOut:
                    place += at <= place ? count : 0;
                    break;
                case ListChangeKind.Remove when !isOut && place >= at && place < at + count:
                    isOut = true;
                    break;
                case ListChangeKind.Remove when !isOut:
                    place -= at < place ? count : 0;
                    break;
                case ListChangeKind.Move when !isOut:
                    if (place >= old && place < old + count)
                    {
                        place += at - old;
                        break;
                    }

                    place -= old < place ? count : 0;
                    place += at <= place ? count : 0;
                    break;
                case ListChangeKind.Replace when !isOut && place >= at && place < at + count:
                    (isOther, hasOthers) = (true, hasOthers || count > 1);
                    break;
                case ListChangeKind.Replace:
                    hasOthers = true;
                    break;
            }
        }

        // An app can also sort its list by writing each item to another place.
        index = place;
        return !isOut && !(isOther && hasOthers) && place < list.Count;
    }

    /// <summary>Gets the items of some rows, also of those that are not here.</summary>
    /// <returns>The items, or <see langword="null"/> when there are other ones by now. It fails with what the function of the app throws.</returns>
    private protected Task<IReadOnlyList<T>?> LoadRowsAsync(int first, int count, CancellationToken cancellationToken) => _source.LoadRangeAsync(first, count, cancellationToken);

    /// <summary>Gets the key of a row, when it has an item that is here.</summary>
    internal (bool IsHere, TKey? Key) GetKeyAt(int index)
        => (uint)index < (uint)_items.Count && GetKind(index) == RowKind.Item ? (true, GetKey(index)) : default;

    /// <summary>Gets the text by which somebody finds the item of a row.</summary>
    internal string? GetText(int index) => GetItemText(index);

    /// <summary>Finds the row of an item that was at an index before, or -1.</summary>
    internal int FindRow(int index, TKey key) => Has(index, key) ? index : IndexOf(key);

    /// <summary>Finds the rows of items, in their order.</summary>
    internal List<int> FindRows(TKey[] keys)
    {
        Sync();
        var wanted = new HashSet<TKey>(keys, Bind.Selection.Peek().Comparer);
        var rows = new List<int>(keys.Length);
        for (var i = _items.FindLoaded(0); i < _items.Count && rows.Count < keys.Length; i = _items.FindLoaded(i + 1))
        {
            if (!_items.IsHeader(i) && wanted.Contains(GetKey(i)))
            {
                rows.Add(i);
            }
        }

        return rows;
    }

    /// <summary>Gets the rows that go with one: all that are selected when it is one of them, and otherwise only this one.</summary>
    /// <returns>The rows in their order, or <see langword="null"/> when the item of one of them is not here, so that nobody knows all.</returns>
    internal List<int>? GetDraggedRows(int index)
    {
        using var untracked = Run.Untracked();
        if (RowSelection == SelectionMode.None || !IsItemSelected(index) || !HasSeveralSelected)
        {
            return [index];
        }

        var selection = Bind.Selection.Peek();
        var rows = new List<int>();
        var hasMissing = false;
        for (var i = 0; i < _items.Count && (selection.HasAll || rows.Count < selection.Keys.Count); i++)
        {
            var kind = GetKind(i);
            hasMissing |= kind == RowKind.Waiting;
            if (kind == RowKind.Item && IsItemSelected(i))
            {
                rows.Add(i);
            }
        }

        return hasMissing && (selection.HasAll || rows.Count < selection.Keys.Count) ? null : rows;
    }

    /// <summary>Gets an item that is here.</summary>
    private protected bool TryGetItem(int index, [MaybeNullWhen(false)] out T item)
    {
        var isHere = (uint)index < (uint)_items.Count && GetKind(index) == RowKind.Item;
        item = isHere ? _items[index] : default;
        return isHere;
    }

    /// <summary>Gets the rows that a key such as Copy is about: all that are selected, and without one the current row.</summary>
    /// <returns>The rows in their order, or <see langword="null"/> when there is none, when a filter hides all that are selected, or when the item of one of them is not here.</returns>
    internal List<int>? GetRowsForKeys()
    {
        using var untracked = Run.Untracked();
        var current = CurrentIndex;
        if (RowSelection != SelectionMode.None && !Selection.IsEmpty && !(GetKeyAt(current).IsHere && IsItemSelected(current)))
        {
            // The user can take the current row out of the selection. Then nobody means it, also when a filter hides all that is selected.
            for (var i = 0; i < _items.Count; i++)
            {
                if (GetKind(i) == RowKind.Item && IsItemSelected(i))
                {
                    return GetDraggedRows(i);
                }
            }

            return null;
        }

        return GetKeyAt(current).IsHere ? GetDraggedRows(current) : null;
    }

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

        // The list has got the focus before, and wanted to show its first row then.
        Rows.Stay();
        if (list._isUsed && !Bind.Selection.IsBound && !ReferenceEquals(Bind.Selection.Peek(), list.Bind.Selection.Peek()))
        {
            _isUsed = true;
            var selection = Bind.Selection.Peek();
            selection.Change(selection.CopyFrom(list.Bind.Selection.Peek()));
        }

        if (list._hasTurnedGroups && !Bind.ClosedGroups.IsBound && (Bind.ClosedGroups.Peek(), list.Bind.ClosedGroups.Peek()) is ({ } closed, { } lastClosed) && !ReferenceEquals(closed, lastClosed))
        {
            _hasTurnedGroups = true;
            closed.Change(closed.CopyFrom(lastClosed));
        }

        if (list._isCurrentKnown && list.Bind.CurrentIndex.Peek() is >= 0 and var current)
        {
            SyncItems();
            var hasMoved = current >= _items.Count || !_items.IsLoaded(current) || !IsSameKey(GetKey(current), list._currentKey);
            SetCurrentIndex(hasMoved ? IndexOf(list._currentKey!) : current);
        }
    }

    /// <inheritdoc/>
    internal sealed override void SyncItems()
    {
        var isSame = UseView();
        var last = _position;
        FindSeenNumbers();
        var isKnown = _items.TryGetChanges(ref _position, out var changes) && isSame;
        IsArranging = _items.IsArranging;
        if (_items.ItemCount > 0 || !IsArranging)
        {
            HasNoItems = _items.ItemCount == 0;
        }

        if (isSame && last == _position)
        {
            return;
        }

        ItemsVersion++;

        // Keys and texts are code of the app, and what they read must not find the rows again.
        using var untracked = Run.Untracked();
        var (old, range, top) = (Bind.CurrentIndex.Peek(), RangeStart, GetSeenTop());
        var (first, end) = (0, _items.Count);
        if (isKnown)
        {
            (first, end) = (0, 0);
            foreach (var change in changes)
            {
                OrderVersion += change.Kind == ListChangeKind.Replace ? 0 : 1;
                OnChanging(change);
                ApplyChange(change);
                (first, end) = AddTouched(first, end, change);
            }

            // The current item has gone with its row, also when its page has been forgotten.
            _currentRow = _currentRow == old ? Bind.CurrentIndex.Peek() : _currentRow;
        }

        OrderVersion += isKnown ? 0 : 1;
        FindAgain(first, end, isReset: !isKnown, old, range, top);
        OnFoundAgain(isReset: !isKnown);
    }

    /// <summary>Called before the rows follow a change of the items.</summary>
    private protected virtual void OnChanging(in ListChange change)
    {
    }

    /// <summary>Called when the rows have their items again after changes.</summary>
    /// <param name="isReset">Whether all can have another order.</param>
    private protected virtual void OnFoundAgain(bool isReset)
    {
    }

    /// <summary>Before very many items get their new order, this keeps where the source has those that are found again after it.</summary>
    private void FindSeenNumbers()
    {
        _seenNumbers.Clear();
        if (_view is not { HasResult: true })
        {
            return;
        }

        using var untracked = Run.Untracked();
        Add(Bind.CurrentIndex.Peek());
        Add(RangeStart);
        foreach (var row in Rows.Rows)
        {
            Add(row.Bind.Index.Peek());
        }

        void Add(int index)
        {
            if ((uint)index < (uint)_view.Count && _view.GetNumber(index) is >= 0 and var number && !_seenNumbers.Contains(number))
            {
                _seenNumbers.Add(number);
            }
        }
    }

    /// <summary>Gets a number that changes when items have come, gone or moved. A page that is loaded changes none of this.</summary>
    private protected int OrderVersion { get; private set; }

    /// <inheritdoc/>
    internal override void UpdateItems()
    {
        SyncItems();
        if (TakeRowParts())
        {
            Rows.ForgetRows(RowKind.Item);
        }

        if (GroupHeader is var create && create != _groupHeader)
        {
            _groupHeader = create;
            Rows.ForgetRows(RowKind.Header);
        }
    }

    /// <summary>Lets the list show the items of the query.</summary>
    /// <returns>Whether it takes them from the same place as before.</returns>
    private bool UseView()
    {
        var query = Query;
        var last = _items;
        if (query.IsEmpty)
        {
            _view?.Stop();
            (_items, _view) = (_source, null);
        }
        else if (_source.IsPaged)
        {
            throw new InvalidOperationException($"{this} loads its items when somebody looks at them, so it cannot filter, sort or group them. Do this where they come from, with the function of {nameof(PagedItems<>)}.");
        }
        else
        {
            if (_view is null)
            {
                _items = _view = new ViewedItems<T>(_source);
                if (ItemsVersion > 0)
                {
                    // What the user sees already stays until very many items have their new order.
                    _view.ShowAll();
                }
            }

            _view.Application = SystemWindow?.Application;
            _view.Set(query, ClosedGroups);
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
        if (isReset)
        {
            // What was meant is not at this place any more.
            EndLater();
            FollowedRow = -1;
        }

        var hasLostCurrent = _isCurrentMissing || (old >= 0 && _isCurrentKnown && (isReset || !CanHave(Bind.CurrentIndex.Peek(), _currentKey)));
        var header = old >= 0 && !_isCurrentKnown ? _currentGroup : null;
        var hasLostRange = range >= 0 && _isRangeKnown && (isReset || !CanHave(RangeStart, _rangeKey));
        var comparer = Bind.Selection.Peek().Comparer;
        var wanted = _wanted is { } last && ReferenceEquals(last.Comparer, comparer) ? last : _wanted = new Dictionary<TKey, int>(comparer);
        ItemRow? followed = null;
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

                var index = row.Bind.Index.Peek();
                if (row.Kind == RowKind.Waiting)
                {
                    row.Index = isReset || GetKind(index) != RowKind.Waiting ? -1 : index;
                    continue;
                }

                var slot = (Slot)row.Slot!;
                if (!isReset && CanHave(index, slot.Key))
                {
                    if (_items.IsLoaded(index))
                    {
                        slot.Item.Value = _items[index];
                    }
                }
                else
                {
                    followed = !isReset && index >= 0 && index == FollowedRow && GetKind(index) == RowKind.Item ? row : followed;
                    row.Index = -1;
                    wanted[slot.Key] = -1;
                }
            }

            var missing = wanted.Count;
            foreach (var number in _seenNumbers)
            {
                // The source can have changed in the same frame. Then the item has another key, and is looked for below.
                if (_view!.TryFind(number, out var item, out var index) && GetKey(item) is var key && wanted.TryGetValue(key, out var place) && place < 0)
                {
                    // One that is in a closed group has no row.
                    wanted[key] = index < 0 || _items.IsHeader(index) ? -1 : index;
                    missing--;
                }
            }

            for (var i = _items.FindLoaded(first); i < end && missing > 0; i = _items.FindLoaded(i + 1))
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

            var found = hasLostCurrent ? wanted[_currentKey!] : header is not null ? _items.FindHeader(header) : -1;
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

            if (followed is { Slot: Slot edited } && followed.Bind.Index.Peek() < 0 && Rows.Find(FollowedRow) is null)
            {
                // Somebody has given the item another key.
                (edited.Key, edited.Item.Value) = (GetKey(FollowedRow), _items[FollowedRow]);
                followed.Index = FollowedRow;
            }

            // It can be among those that are not here. Until it comes there is no current one.
            _isCurrentMissing = (_source.CanMissCurrent || (_isCurrentMissing && _source.IsPaged)) && hasLostCurrent && found < 0;
            if (_isCurrentMissing)
            {
                CurrentIndex = -1;
            }

            var hasGone = !_isCurrentMissing && found < 0 && (hasLostCurrent || header is not null || (isReset && old >= 0));
            FinishChanges(_items.ItemCount, isReset ? _items.Count : -1, old, found, hasGone, top);
            if (isReset && !hasLostRange)
            {
                RangeStart = -1;
            }
            else if (!_isRangeKnown)
            {
                OnRangeStarted();
            }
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

    /// <summary>Gets whether a row has the item with a key, as far as somebody knows. An item that is not here has not changed.</summary>
    private bool CanHave(int index, TKey? key) => Has(index, key) || GetKind(index) == RowKind.Waiting;

    private bool Has(int index, TKey? key) => GetKind(index) == RowKind.Item && (uint)index < (uint)_items.Count && IsSameKey(GetKey(index), key);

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

        if (!_items.IsLoaded(index))
        {
            return _items.CreateWaitingRow(this);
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

        if (row.Slot is not Slot slot)
        {
            return;
        }

        var item = _items[index];
        var key = GetKey(item);
        if (!IsSameKey(slot.Key, key))
        {
            row.OnOtherItem();
        }

        slot.Key = key;
        slot.Item.Value = item;
    }

    private protected abstract ItemRow CreateRow(State<T> item);

    /// <summary>Looks at what the rows are made of.</summary>
    /// <returns>Whether it is something else than the last time, so that the rows have to be made again.</returns>
    private protected virtual bool TakeRowParts() => false;

    /// <summary>Gets the text of an item.</summary>
    private protected string? GetItemText(T item) => ItemText is { } get ? get(item) : GetDefaultText(item);

    /// <summary>Makes a line with the text of an item, for a list without a function of the app.</summary>
    private protected TextBlock CreateText(State<T> item) => new(() => GetItemText(item.Value)) { MaxLines = 1, Trimming = TextTrimming.End };

    /// <summary>Makes what the app shows of an item, or nothing without a function.</summary>
    private protected Visual? Create<TRow>(Func<State<T>, TRow, Visual>? create, State<T> item, TRow row)
        where TRow : ItemRow
        => create is null ? null : create(item, row) ?? throw new InvalidOperationException($"{this} has got no visual for {item.Value}.");

    /// <summary>Makes the row for the header of a group.</summary>
    private ItemRow CreateHeader(State<ListGroup> group)
    {
        var header = new ListHeader(this);
        header.SetContent(GroupHeader is { } create
            ? create(group) ?? throw new InvalidOperationException($"{this} has got no header for {group.Value}.")
            : new HStack(new TextBlock(() => group.Value.Name).Trimming(TextTrimming.End), new TextBlock().Color(() => IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff).Text(() => group.Value.Count.ToString("N0", CultureInfo.CurrentCulture))) { Spacing = 8 });
        return header;
    }

    /// <inheritdoc/>
    internal sealed override bool HasClosableGroups => ClosedGroups is not null;

    /// <inheritdoc/>
    internal sealed override bool IsClosedHeader(int index) => (uint)index < (uint)_items.Count && _items.IsHeader(index) && _items.FindGroup(index)!.Value.Group.IsClosed;

    /// <inheritdoc/>
    internal sealed override bool TurnGroup(int index, bool? isOpen)
    {
        Sync();
        if (!IsHeader(index) || Bind.ClosedGroups.Peek() is not { } closed)
        {
            return false;
        }

        var group = _items.FindGroup(index)!.Value.Group;
        if (isOpen == !group.IsClosed)
        {
            return false;
        }

        // The app hears of the set, and can change the items because of it.
        _hasTurnedGroups = true;
        SetCurrentIndex(index);
        if (group.IsClosed)
        {
            closed.Remove(group.Name);
        }
        else
        {
            closed.Add(group.Name);
        }

        Sync();
        ShowRow(_items.FindHeader(group.Name));
        return true;
    }

    /// <summary>Gets an item by its number, also one in a closed group.</summary>
    private protected T GetItemByNumber(int item) => _items.GetItem(item);

    /// <inheritdoc/>
    internal sealed override bool IsHeader(int index) => (uint)index < (uint)_items.Count && _items.IsHeader(index);

    /// <inheritdoc/>
    internal sealed override RowKind GetKind(int index)
        => (uint)index >= (uint)_items.Count ? RowKind.Item : _items.IsHeader(index) ? RowKind.Header : _items.IsLoaded(index) ? RowKind.Item : RowKind.Waiting;

    /// <inheritdoc/>
    internal sealed override void TellNeed(ReadOnlySpan<ItemRow> rows, bool isShown) => _source.Need(rows, isShown);

    /// <inheritdoc/>
    private protected sealed override bool HasFailed(int index) => _items.HasFailed(index);

    /// <inheritdoc/>
    private protected sealed override bool HasEmptyState => _source.HasState;

    /// <inheritdoc/>
    private protected sealed override Visual CreateEmpty() => _source.IsPaged ? _source.CreateState(() => EmptyContent) : EmptyContent!();

    /// <inheritdoc/>
    internal sealed override (int First, int End)? FindGroup(int index) => _items.FindGroup(index) is var (_, first, end) ? (first, end) : null;

    /// <inheritdoc/>
    private protected sealed override int GetItemsBefore(int index) => _items.GetItemsBefore(index);

    /// <inheritdoc/>
    private protected sealed override int GetRow(int item) => _items.GetRow(item);

    /// <inheritdoc/>
    private protected sealed override string? GetItemText(int index) => _items.IsLoaded(index) ? GetItemText(_items[index]) : null;

    /// <summary>Gets the text by which somebody finds an item when the app says nothing about it.</summary>
    private protected virtual string? GetDefaultText(T item) => item as string;

    /// <inheritdoc/>
    private protected sealed override bool IsItemSelected(int index) => _items.IsLoaded(index) ? Selection.Contains(GetKey(index)) : Selection.HasAll;

    /// <inheritdoc/>
    private protected sealed override bool HasSeveralSelected => Bind.Selection.Peek() is { } selection && (selection.HasAll || selection.Keys.Count > 1);

    /// <inheritdoc/>
    private protected sealed override void SelectOnly(int index)
    {
        EndLater();
        if (_items.IsLoaded(index))
        {
            Select(GetKey(index), static (selection, key) => selection.Set(key));
        }
        else
        {
            _selectsLater = (index, Bind.Selection.Peek(), Bind.Selection.Peek().Version);
        }
    }

    /// <inheritdoc/>
    private protected sealed override void Toggle(int index)
    {
        EndLater();
        if (_items.IsLoaded(index))
        {
            Select(GetKey(index), static (selection, key) =>
            {
                if (!selection.Remove(key))
                {
                    selection.Add(key);
                }
            });
        }
    }

    /// <inheritdoc/>
    private protected sealed override void SelectRange(int from, int to, bool keepsOthers)
    {
        EndLater();
        (from, to) = (Math.Min(from, to), Math.Max(from, to));
        var selection = Bind.Selection.Peek();
        var version = SelectKeys(GetKeys(from, to), keepsOthers);
        for (var i = from; _source.IsPaged && i <= to; i++)
        {
            if (!_items.IsLoaded(i))
            {
                SelectLater(from, to, keepsOthers, selection, version);
                return;
            }
        }
    }

    private int SelectKeys(IEnumerable<TKey> keys, bool keepsOthers) => Select((Keys: keys, Keeps: keepsOthers), static (selection, range) =>
    {
        if (range.Keeps)
        {
            selection.Add(range.Keys);
        }
        else
        {
            selection.Replace(range.Keys);
        }
    });

    /// <inheritdoc/>
    private protected sealed override int FindLoaded(int index) => _items.FindLoaded(index);

    /// <summary>Gets the key of the item that a row had at the last look, when somebody knows it.</summary>
    private protected bool TryGetLastKey(int index, [MaybeNullWhen(false)] out TKey key)
    {
        if (Rows.Find(index)?.Slot is Slot slot)
        {
            key = slot.Key;
            return true;
        }

        var isCurrent = _isCurrentKnown && index == Bind.CurrentIndex.Peek();
        key = isCurrent ? _currentKey : default;
        return isCurrent;
    }

    /// <inheritdoc/>
    private protected override void SelectAll()
    {
        EndLater();
        Select(0, static (selection, _) => selection.SetAll());
    }

    /// <inheritdoc/>
    private protected sealed override void SelectNothing()
    {
        EndLater();
        Select(0, static (selection, _) => selection.Clear());
    }

    /// <summary>Selects a range of which some items are not here. Their keys are asked for with one request.</summary>
    /// <param name="from">The first one.</param>
    /// <param name="to">The last one.</param>
    /// <param name="keepsOthers">Whether the items that are selected already stay so.</param>
    /// <param name="selection">The selection.</param>
    /// <param name="version">Its version. When it is another one, somebody else has selected something.</param>
    /// <param name="isIn">Which items of the range are meant, or <see langword="null"/> for all.</param>
    /// <remarks>Like a handler of an event: nobody waits for the end.</remarks>
    private async void SelectLater(int from, int to, bool keepsOthers, ItemSelection<TKey> selection, int version, bool[]? isIn = null)
    {
        if (!IsStill(selection, version))
        {
            // Who has heard of the items that are here has selected something else.
            return;
        }

        using var work = new CancellationTokenSource();
        _rangeWork = work;
        IReadOnlyList<T>? items = null;
        try
        {
            items = await _source.LoadRangeAsync(from, to - from + 1, work.Token);
        }
        catch (Exception)
        {
            // Somebody has selected something else, or the items could not be loaded. Then the list says why.
        }

        if (!ReferenceEquals(_rangeWork, work))
        {
            return;
        }

        // The app or somebody else can have selected something meanwhile.
        _rangeWork = null;
        if (items is not null && IsStill(selection, version))
        {
            SelectKeys(items.Where((_, i) => isIn is null || (i < isIn.Length && isIn[i])).Select(GetKey), keepsOthers);
        }
    }

    /// <summary>Gets whether nobody has changed the selection since it had a version.</summary>
    private protected bool IsStill(ItemSelection<TKey> selection, int version) => ReferenceEquals(selection, Bind.Selection.Peek()) && selection.Version == version;

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        base.OnDetached();
        EndLater();
        _view?.Stop();
        IsArranging = _items.IsArranging;
    }

    /// <summary>Forgets what waits for items to select them, because somebody has selected something else.</summary>
    private void EndLater()
    {
        FieldHelper.Clear(ref _selectsLater);
        _rangeWork?.Cancel();
        _rangeWork = null;
    }

    /// <summary>Other items are here. This is outside of a layout, so the app can hear of the selection.</summary>
    private void OnSourceChanged()
    {
        Sync();
        OnItemsLoaded();
        if (_selectsLater is var (index, selection, version) && (index != Bind.CurrentIndex.Peek() || _items.IsLoaded(index)))
        {
            FieldHelper.Clear(ref _selectsLater);
            if (index == Bind.CurrentIndex.Peek() && IsStill(selection, version))
            {
                SelectOnly(index);
            }
        }
    }

    /// <summary>Lets a person or a program change the selection.</summary>
    /// <returns>The version of the selection after this change. The app hears of it before this returns, and can change it again.</returns>
    private protected int Select<TState>(TState state, Action<ItemSelection<TKey>, TState> change)
    {
        var selection = Bind.Selection.Peek();
        var version = selection.Version;
        change(selection, state);
        var next = selection.Version;
        if (next != version)
        {
            _isUsed = true;
            OnSelected();
        }

        return next;
    }

    /// <summary>Called when a person or a program has changed the selection.</summary>
    private protected virtual void OnSelected() => Raise(SelectionChangedEvent);

    /// <inheritdoc/>
    private protected sealed override RoutedEventArgs? CreateActivation(int index) => HasListener(ActivatedEvent) && _items.IsLoaded(index) ? new ChosenEventArgs<T>(_items[index]) : null;

    /// <inheritdoc/>
    private protected sealed override void Activate(RoutedEventArgs activation) => Raise(ActivatedEvent, (ChosenEventArgs<T>)activation);

    /// <inheritdoc/>
    private protected sealed override void ActivateApart(int index)
    {
        if (_items.IsLoaded(index))
        {
            Raise(ActivatedApartEvent, new ChosenEventArgs<T>(_items[index]));
        }
    }

    /// <inheritdoc/>
    private protected sealed override void OnCurrentChanged()
    {
        var index = Bind.CurrentIndex.Peek();
        var isThere = index >= 0 && index < _items.Count;
        if (isThere && _items.IsLoaded(index))
        {
            (CurrentItem, _currentKey) = ((true, _items[index]), GetKey(index));
            (_isCurrentKnown, _isCurrentMissing, _currentRow) = (true, false, index);
        }
        else if (isThere && _items.IsHeader(index))
        {
            (CurrentItem, _currentGroup) = (default, _items.FindGroup(index)!.Value.Group.Name);
            (_isCurrentKnown, _isCurrentMissing) = (false, false);
            FieldHelper.Clear(ref _currentKey);
            return;
        }
        else if (!isThere || !_isCurrentKnown || index != _currentRow)
        {
            // Otherwise its page has only been forgotten.
            CurrentItem = default;
            _isCurrentKnown = false;
            _isCurrentMissing &= !isThere;
            if (!_isCurrentMissing)
            {
                FieldHelper.Clear(ref _currentKey);
            }
        }

        _currentGroup = null;
    }

    /// <inheritdoc/>
    private protected sealed override void OnRangeStarted()
    {
        _isRangeKnown = GetKind(RangeStart) == RowKind.Item && (uint)RangeStart < (uint)_items.Count;
        _rangeKey = _isRangeKnown ? GetKey(RangeStart) : default;
    }

    private protected IEnumerable<TKey> GetKeys(int first, int last)
    {
        for (var i = first; i <= last; i++)
        {
            if (GetKind(i) == RowKind.Item)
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
