// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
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

    /// <summary>Initializes a new instance of the <see cref="ListView{T, TKey}"/> class for items that are loaded when somebody looks at them.</summary>
    /// <param name="items">The items. Where they come from has to filter and sort them, so <see cref="ItemFilter"/>, <see cref="ItemOrder"/> and <see cref="ItemGroup"/> cannot be used.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ListView(PagedItems<T> items, Func<T, TKey> getKey, Func<State<T>, Visual> create) : base(new PagedSource<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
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

    /// <summary>
    /// Gets or sets what gets the name of the group of an item, or <see langword="null"/> without groups. Items with the same name are together under a header, which stays at the top while its
    /// items are scrolled.
    /// </summary>
    /// <remarks>
    /// The header is a row too and has an index, but it is no item: nobody can select it, and the keys go past it. What the function reads of an item is no dependency, as with
    /// <see cref="ItemFilter"/>.
    /// </remarks>
    [Bindable]
    public partial Func<T, string>? ItemGroup { get; set; }

    /// <summary>Gets or sets what compares the names of two groups, or <see langword="null"/> for the alphabet.</summary>
    [Bindable]
    public partial Comparison<string>? GroupOrder { get; set; }

    /// <summary>Gets or sets what makes the visual of a header, or <see langword="null"/> for one with the name and the number of the items. Another group can get the visual later, as with a row.</summary>
    [Bindable]
    public partial Func<State<ListGroup>, Visual>? GroupHeader { get; set; }

    [Bindable]
    private partial int Refreshes { get; set; }

    /// <inheritdoc/>
    private protected override ItemsQuery<T> Query => new(ItemFilter, ItemOrder, ItemGroup, GroupOrder, UIStrings.Of(this).Language, Refreshes);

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

    /// <summary>Puts items with the same name together under a header.</summary>
    /// <param name="group">Gets the name of the group of an item.</param>
    /// <returns>The list.</returns>
    public ListView<T, TKey> GroupBy(Func<T, string> group)
    {
        ItemGroup = group;
        return this;
    }

    /// <summary>Puts items with the same name together under a header, and in other groups when a value changes that the function reads.</summary>
    /// <param name="group">Reads the values, and makes what gets the name of the group of an item.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="group"/> is <see langword="null"/>.</exception>
    public ListView<T, TKey> GroupBy(Func<Func<T, string>?> group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Bind.ItemGroup.BindTo(new Computed<Func<T, string>?>(group));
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
    private protected override ItemRow CreateHeader(State<ListGroup> group)
    {
        var header = new ListHeader(this);
        header.SetContent(GroupHeader is { } create
            ? create(group) ?? throw new InvalidOperationException($"{this} has got no header for {group.Value}.")
            : new HStack(new TextBlock(() => group.Value.Name).Trimming(TextTrimming.End), new TextBlock().Color(() => IsEffectivelyEnabled ? ThemeColor.InkFaint : ThemeColor.InkOff).Text(() => group.Value.Count.ToString("N0", CultureInfo.CurrentCulture))) { Spacing = 8 });
        return header;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListView(this);
    }
}
