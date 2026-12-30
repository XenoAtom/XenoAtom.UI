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

    /// <summary>Gets whether a row has no item, because it is the header of a group.</summary>
    public virtual bool IsHeader(int index) => false;

    /// <summary>Gets the group of a row, and the rows that belong to it with its header, or nothing when there are no groups.</summary>
    public virtual (ListGroup Group, int First, int End)? FindGroup(int index) => null;

    /// <summary>Gets how many items are before a row.</summary>
    public virtual int GetItemsBefore(int index) => index;

    /// <summary>Gets the row of an item by its number among all items.</summary>
    public virtual int GetRow(int item) => item;

    /// <summary>Gets what has changed. A run that calls this runs again after the next change.</summary>
    /// <param name="position">Up to where the list knows the changes. It is another one afterwards when there was one.</param>
    /// <param name="changes">The changes in the order in which they have happened. They are there until the next call.</param>
    /// <returns><see langword="false"/> when all items can be other ones.</returns>
    public abstract bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes);
}

/// <summary>The items of a list of the app.</summary>
internal sealed class ListItems<T>(BindableList<T> items) : ItemsSource<T>
{
    /// <inheritdoc/>
    public override int Count => items.Count;

    /// <inheritdoc/>
    public override T this[int index] => items[index];

    /// <inheritdoc/>
    public override bool TryGetChanges(ref long position, out ReadOnlySpan<ListChange> changes) => items.TryGetChanges(ref position, out changes);
}
