// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A list of items, each one in a row with any visual. It has rows only for what can be seen, so a million items cost no more than a few.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <example>
/// <code>
/// new ListView&lt;Service, string&gt;(services, static s => s.Name, static s => new HStack(
///     new TextBlock(() => s.Value.Name).Grow(1),
///     new TextBlock(() => $"{s.Value.Memory} MiB")))
/// {
///     Name = "Services",
///     ItemText = static s => s.Name,
/// };
/// </code>
/// </example>
/// <remarks>
/// <para>
/// A row gets its item as a <see cref="State{T}"/>, as in a <see cref="ForEach{T, TKey}"/>. When the row is scrolled away, the state gets another item, and the visual stays. So read the
/// item in functions, and keep nothing about it in the visual: what somebody turns on belongs into the item, or the row does not know it any more after a scroll.
/// </para>
/// <para>The items are in a <see cref="BindableList{T}"/>. When it changes, the rows that can be seen move, and the first of them keeps its place.</para>
/// </remarks>
public sealed partial class ListView<T, TKey> : ItemsView<T, TKey>
    where TKey : notnull
{
    private readonly Func<State<T>, Visual> _create;

    /// <summary>Initializes a new instance of the <see cref="ListView{T, TKey}"/> class.</summary>
    /// <param name="items">The items.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ListView(BindableList<T> items, Func<T, TKey> getKey, Func<State<T>, Visual> create) : base(new ListItems<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
        ArgumentNullException.ThrowIfNull(create);
        _create = create;
    }

    /// <summary>Gets or sets what says whether the list shows an item, or <see langword="null"/> for all. <see cref="Filter(Func{Func{T, bool}})"/> binds it.</summary>
    /// <remarks>
    /// What the filter reads of an item is no dependency. An item that is written again into the <see cref="BindableList{T}"/> is looked at again, and <see cref="Refresh"/> looks at all.
    /// </remarks>
    [Bindable]
    public partial Func<T, bool>? ItemFilter { get; set; }

    /// <summary>
    /// Gets or sets what compares two items for the order of the rows, or <see langword="null"/> for the order of the items. Items that are equal stay in their order.
    /// <see cref="Order(Func{Comparison{T}})"/> binds it.
    /// </summary>
    /// <remarks>What it reads of an item is no dependency, as with <see cref="ItemFilter"/>.</remarks>
    [Bindable]
    public partial Comparison<T>? ItemOrder { get; set; }

    [Bindable]
    private partial int Refreshes { get; set; }

    /// <inheritdoc/>
    private protected override ItemsQuery<T> Query => new(ItemFilter, ItemOrder, Refreshes);

    /// <summary>Shows only some of the items.</summary>
    /// <param name="filter">Says whether an item is there.</param>
    /// <returns>The list.</returns>
    public ListView<T, TKey> Filter(Func<T, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <summary>Shows only some of the items, and others when a value changes that the function reads.</summary>
    /// <param name="filter">Reads the values, and makes the filter from them. A filter that is a new one looks at all items again.</param>
    /// <returns>The list.</returns>
    /// <example>
    /// <code>
    /// list.Filter(() =&gt;
    /// {
    ///     var term = search.Value;
    ///     return s =&gt; s.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase);
    /// });
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException"><paramref name="filter"/> is <see langword="null"/>.</exception>
    public ListView<T, TKey> Filter(Func<Func<T, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<T, bool>?>(filter));
        return this;
    }

    /// <summary>Shows the items in another order.</summary>
    /// <param name="order">Compares two items.</param>
    /// <returns>The list.</returns>
    public ListView<T, TKey> Order(Comparison<T> order)
    {
        ItemOrder = order;
        return this;
    }

    /// <summary>Shows the items in another order, and in a new one when a value changes that the function reads.</summary>
    /// <param name="order">Reads the values, and makes what compares two items.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="order"/> is <see langword="null"/>.</exception>
    public ListView<T, TKey> Order(Func<Comparison<T>?> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Bind.ItemOrder.BindTo(new Computed<Comparison<T>?>(order));
        return this;
    }

    /// <summary>Asks the <see cref="ItemFilter"/> and the <see cref="ItemOrder"/> again for all items, because something in them has changed.</summary>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void Refresh()
    {
        VerifyAccess();
        Refreshes = Bind.Refreshes.Peek() + 1;
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item)
    {
        var row = new ListRow(this);
        row.SetContent(_create(item) ?? throw new InvalidOperationException($"{this} has got no visual for {item.Value}."));
        return row;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListView(this);
    }
}
