// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

namespace XenoAtom.UI.Controls;

/// <summary>Makes the menu for the items of a list, see <see cref="ItemsView{T, TKey}.ItemMenu"/>.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>
/// The function gets the items that the menu is about, in their order: all selected ones when the row is one of them, and otherwise only the one of the row. So it is the place for what somebody
/// does with several items:
/// <code>
/// files.ItemMenu = new(items =&gt; items is [var file]
///     ? new Menu(new MenuItem("Copy the path", () =&gt; Copy(file)), new MenuItem("Delete", () =&gt; Delete(items)))
///     : new Menu(new MenuItem($"Delete {items.Count} files", () =&gt; Delete(items))));
/// </code>
/// The menu closes when one of its items goes. When the app puts another object with the same key into the list, the function has still got the old one.
/// </remarks>
public sealed class ItemMenu<T>
{
    /// <summary>Initializes a new instance of the <see cref="ItemMenu{T}"/> class.</summary>
    /// <param name="create">Makes the menu, each time when somebody opens it. With <see langword="null"/> there are only the actions of the row.</param>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    public ItemMenu(Func<IReadOnlyList<T>, Menu?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Create = create;
        CreatePart = static (list, items) => new RowActionsPart<T>(list, items);
    }

    /// <summary>Gets what makes the menu.</summary>
    public Func<IReadOnlyList<T>, Menu?> Create { get; }

    /// <summary>Gets what says which items have the menu, or <see langword="null"/> for all of them. The others have no button for it.</summary>
    public Func<T, bool>? ShownWhen { get; init; }

    internal Func<ItemsView, IRowItems<T>, RowActions<T>> CreatePart { get; }
}
