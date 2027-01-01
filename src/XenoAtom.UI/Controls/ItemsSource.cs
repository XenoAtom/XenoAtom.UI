// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Where a list has its items from. Only one list asks it.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal abstract class ItemsSource<T>
{
    /// <summary>Gets the number of rows: one for each item, and one for each header.</summary>
    public abstract int Count { get; }

    /// <summary>Gets the number of items.</summary>
    public virtual int ItemCount => Count;

    /// <summary>Gets the item of a row.</summary>
    public abstract T this[int index] { get; }

    /// <summary>Gets whether the current item can still be there when nobody finds it after a change, because its page is not here.</summary>
    public virtual bool CanMissCurrent => IsPaged;

    /// <summary>Gets whether a row has no item, because it is the header of a group.</summary>
    public virtual bool IsHeader(int index) => false;

    /// <summary>Gets the group of a row, and the rows that belong to it with its header, or nothing when there are no groups.</summary>
    public virtual (ListGroup Group, int First, int End)? FindGroup(int index) => null;

    /// <summary>Finds the row of the header of a group, or -1.</summary>
    public virtual int FindHeader(string name) => -1;

    /// <summary>Gets an item by its number among all items, also one in a closed group, which has no row.</summary>
    public virtual T GetItem(int item) => this[item];

    /// <summary>Gets how many items are before a row.</summary>
    public virtual int GetItemsBefore(int index) => index;

    /// <summary>Gets the row of an item by its number among all items. An item in a closed group has that of the header.</summary>
    public virtual int GetRow(int item) => item;

    /// <summary>Gets whether the rows are still those from before, because it takes a moment to sort or filter all items.</summary>
    public virtual bool IsArranging => false;

    /// <summary>Gets whether items are not here before somebody needs them. Then nobody can look at all of them.</summary>
    public virtual bool IsPaged => false;

    /// <summary>Gets whether the item of a row is here. A header has none.</summary>
    public virtual bool IsLoaded(int index) => true;

    /// <summary>Gets whether a row stands for no item at all, such as one that says why the items could not be read.</summary>
    public virtual bool HasNoItem(int index) => IsHeader(index);

    /// <summary>Makes a row for an item that is not here.</summary>
    public virtual ItemRow CreateWaitingRow(ItemsView list) => throw new NotSupportedException();

    /// <summary>Gets whether the item of a row could not be loaded.</summary>
    public virtual bool HasFailed(int index) => false;

    /// <summary>Finds the first row from an index on whose item is here, or the number of rows.</summary>
    public virtual int FindLoaded(int index) => index;

    /// <summary>Hears which rows the list has now.</summary>
    /// <param name="rows">The rows in their order.</param>
    /// <param name="isShown">Whether the list can be seen, also without a row.</param>
    public virtual void Need(ReadOnlySpan<ItemRow> rows, bool isShown)
    {
    }

    /// <summary>Gets items that are not here, without keeping them.</summary>
    /// <returns>The items, or <see langword="null"/> when that was not possible.</returns>
    public virtual Task<IReadOnlyList<T>?> LoadRangeAsync(int start, int count, CancellationToken cancellationToken) => throw new NotSupportedException();

    /// <summary>Gets whether a list without items has something to say about where they are.</summary>
    public virtual bool HasState => false;

    /// <summary>Makes the visual that says it, and shows the usual one when there are no items.</summary>
    public virtual Visual CreateState(Func<Func<Visual>?> getEmpty) => throw new NotSupportedException();

    /// <summary>Gets or sets what is called when other items are here, outside of a layout.</summary>
    public Action? Changed { get; set; }

    /// <summary>Gets what has changed. A run that calls this runs again after the next change.</summary>
    /// <param name="position">Up to where the list knows the changes. It is another one afterwards when there was one.</param>
    /// <param name="changes">The changes in the order in which they have happened. They are there until the next call.</param>
    /// <returns><see langword="false"/> when all items can be other ones.</returns>
    public abstract bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes);
}

/// <summary>The items of a list of the app.</summary>
internal sealed class ListItems<T>(BindableList<T> items) : ItemsSource<T>
{
    /// <summary>Gets the list of the app.</summary>
    public BindableList<T> Items => items;

    /// <inheritdoc/>
    public override int Count => items.Count;

    /// <inheritdoc/>
    public override T this[int index] => items[index];

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes) => items.TryGetChanges(ref position, out changes);
}
