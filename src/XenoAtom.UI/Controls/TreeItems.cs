// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>
/// What is in an item of a tree: a list, items that are read when somebody opens the item, items that are read page by page, or nothing. Each of them becomes one by itself, so a function for the children
/// of an item just returns what the item has.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>
/// <list type="bullet">
/// <item><description>A <see cref="BindableList{T}"/> is for items that the app has anyway.</description></item>
/// <item><description><see cref="LazyItems{T}"/> read all items at once when somebody opens the item, such as those of a folder.</description></item>
/// <item><description><see cref="PagedItems{T}"/> read only what somebody looks at, and forget it later. They are for items with very many others in them, such as those of a server.</description></item>
/// </list>
/// The same item has to return the same object each time. Otherwise what is in it is read again.
/// </remarks>
/// <example>
/// <code>
/// var tree = new TreeView&lt;Folder, string&gt;(disk.Folders, static f => f.Path, static f => f.Children);
/// </code>
/// </example>
public readonly struct TreeItems<T> : IEquatable<TreeItems<T>>
{
    private readonly object? _items;

    private TreeItems(object? items) => _items = items;

    /// <summary>Gets what says that an item can have nothing in it.</summary>
    public static TreeItems<T> None => default;

    /// <summary>Gets whether an item can have nothing in it, so it has no arrow.</summary>
    public bool IsNone => _items is null;

    internal LazyItems<T>? Lazy => _items as LazyItems<T>;

    internal PagedItems<T>? Paged => _items as PagedItems<T>;

    /// <summary>Gets the list with all items, or <see langword="null"/> when they come in pages or there are none.</summary>
    internal BindableList<T>? List => _items as BindableList<T> ?? Lazy?.Items;

    /// <summary>Gets the list of the app, which holds the items whether the item is open or not, or <see langword="null"/> when they are read from somewhere.</summary>
    internal BindableList<T>? OwnList => _items as BindableList<T>;

    /// <summary>Gets whether there is something, or whether nobody knows yet. A run that asks hears of a change.</summary>
    internal bool HasAny => _items switch
    {
        BindableList<T> list => list.Count > 0,
        LazyItems<T> lazy => !lazy.IsLoaded || lazy.Items.Count > 0,
        PagedItems<T> paged => paged.Count is not 0,
        _ => false,
    };

    /// <summary>Gets whether the items, or the number of them, are on their way.</summary>
    internal bool IsLoading => Lazy?.IsLoading ?? (Paged is { Count: null, IsLoading: true });

    /// <summary>Gets why nothing could be read, or <see langword="null"/>. What is wrong with one page is said by its rows.</summary>
    internal Exception? Error => Lazy is { } lazy ? lazy.Error : Paged is { Count: null } paged ? paged.Error : null;

    /// <summary>Takes a list.</summary>
    /// <param name="items">The list, or <see langword="null"/> for an item that can have nothing in it.</param>
    public static implicit operator TreeItems<T>(BindableList<T>? items) => new(items);

    /// <summary>Takes items that are read when somebody opens the item.</summary>
    /// <param name="items">The items, or <see langword="null"/> for an item that can have nothing in it.</param>
    public static implicit operator TreeItems<T>(LazyItems<T>? items) => new(items);

    /// <summary>Takes items that are read page by page.</summary>
    /// <param name="items">The items, or <see langword="null"/> for an item that can have nothing in it.</param>
    public static implicit operator TreeItems<T>(PagedItems<T>? items) => new(items);

    /// <summary>Gets whether two are the same object.</summary>
    /// <param name="left">The first one.</param>
    /// <param name="right">The other one.</param>
    /// <returns>Whether they are.</returns>
    public static bool operator ==(TreeItems<T> left, TreeItems<T> right) => left.Equals(right);

    /// <summary>Gets whether two are not the same object.</summary>
    /// <param name="left">The first one.</param>
    /// <param name="right">The other one.</param>
    /// <returns>Whether they are not.</returns>
    public static bool operator !=(TreeItems<T> left, TreeItems<T> right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(TreeItems<T> other) => ReferenceEquals(_items, other._items);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TreeItems<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _items is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_items);

    /// <summary>Asks again for what could not be read.</summary>
    internal void TryAgain()
    {
        _ = Lazy?.LoadAsync();
        Paged?.Retry();
    }

    /// <summary>Goes through the items that are here.</summary>
    internal IEnumerable<T> GetHere()
    {
        if (List is { } list)
        {
            for (var i = 0; i < list.Count; i++)
            {
                yield return list[i];
            }
        }
        else if (Paged is { } paged)
        {
            for (var i = paged.FindLoaded(0); i < paged.ShownCount; i = paged.FindLoaded(i + 1))
            {
                yield return paged.GetItem(i);
            }
        }
    }
}
