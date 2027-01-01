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
/// new ListView&lt;Service, string&gt;(services, static s => s.Name)
/// {
///     Name = "Services",
///     ItemText = static s => s.Name,
///     ItemContent = static (s, _) => new HStack(
///         new TextBlock(() => s.Value.Name).Grow(1),
///         new TextBlock(() => $"{s.Value.Memory} MiB")),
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
    // What the rows were made with.
    private Func<State<T>, ListRow, Visual>? _content;

    /// <summary>Initializes a new instance of the <see cref="ListView{T, TKey}"/> class.</summary>
    /// <param name="items">The items.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ListView(BindableList<T> items, Func<T, TKey> getKey) : base(new ListItems<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ListView{T, TKey}"/> class for items that are loaded when somebody looks at them.</summary>
    /// <param name="items">The items. Where they come from has to filter and sort them, so <see cref="ItemsView{T, TKey}.ItemFilter"/>, <see cref="ItemsView{T, TKey}.ItemOrder"/> and <see cref="ItemsView{T, TKey}.ItemGroup"/> cannot be used.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ListView(PagedItems<T> items, Func<T, TKey> getKey) : base(new PagedSource<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
    }

    /// <summary>Gets or sets what makes the visual of an item, or <see langword="null"/> for a line with its <see cref="ItemsView{T, TKey}.ItemText"/>.</summary>
    /// <remarks>
    /// The function gets the item and its row. A row that is scrolled away shows another item later, so the visual reads the item in functions, and keeps nothing of it. The row says whether it
    /// is pointed at or selected: <c>new TextBlock(() =&gt; item.Value.Name).Color(() =&gt; row.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft)</c>.
    /// </remarks>
    [Bindable]
    public partial Func<State<T>, ListRow, Visual>? ItemContent { get; set; }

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

    /// <summary>Lets the user drag rows: all selected ones when the pressed row is one of them, and otherwise this one.</summary>
    /// <param name="create">Gets the items in their order when a drag begins, and returns what is dragged, or <see langword="null"/> for nothing.</param>
    /// <returns>The list.</returns>
    /// <remarks>With <see cref="PagedItems{T}"/> no drag begins while a selected item is not here, because the app would not hear of it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">There is such a function already.</exception>
    public ListView<T, TKey> DragItems(Func<IReadOnlyList<T>, DragData?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Drags.SetSource(create);
        return this;
    }

    /// <summary>Lets the user drop something on a row.</summary>
    /// <typeparam name="TData">What a row takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="over">Called for each move over the row of an item. It sets <see cref="DropEvent.Effect"/> to <see cref="DropEffect.None"/> where the item takes nothing. The data is <see langword="null"/> as long as nobody knows it.</param>
    /// <param name="drop">Called when it was dropped on the row of an item.</param>
    /// <returns>The list.</returns>
    /// <remarks>What no row takes goes to the <c>Drop</c> of the list.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ListView<T, TKey> DropOnItems<TData>(Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(over, drop);
        return this;
    }

    /// <summary>Lets the user drop something between two rows.</summary>
    /// <typeparam name="TData">What the list takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="drop">Called when it was dropped, with the index at which it belongs into the <see cref="BindableList{T}"/>.</param>
    /// <returns>The list.</returns>
    /// <remarks>While the list filters, sorts or groups its items, or loads them later, a place between two rows says nothing, and it takes nothing there.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="drop"/> is <see langword="null"/>.</exception>
    public ListView<T, TKey> DropBetweenItems<TData>(Action<DropEvent, int, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(drop);
        return this;
    }

    /// <summary>Lets the user move the rows to another place, with the pointer, and with Alt and the arrows. The list moves the items in its <see cref="BindableList{T}"/>.</summary>
    /// <returns>The list.</returns>
    /// <remarks>It is not possible while the list filters, sorts or groups its items, or loads them later.</remarks>
    public ListView<T, TKey> CanMoveItems() => CanMoveItems(static () => true);

    /// <summary>Lets the user move the rows to another place while a function says so. See <see cref="CanMoveItems()"/>.</summary>
    /// <param name="canMove">Called when the user begins, and for each move.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="canMove"/> is <see langword="null"/>.</exception>
    public ListView<T, TKey> CanMoveItems(Func<bool> canMove)
    {
        ArgumentNullException.ThrowIfNull(canMove);
        Drags.SetMove(canMove);
        return this;
    }

    /// <inheritdoc/>
    private protected override bool TakeRowParts() => !ReferenceEquals(_content, _content = ItemContent);

    /// <inheritdoc/>
    private protected override string? GetDefaultText(T item) => item as string ?? (ItemContent is null ? $"{item}" : null);

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item)
    {
        var row = new ListRow(this);
        row.SetContent(Create(ItemContent, item, row) ?? CreateText(item));
        return row;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListView(this);
    }
}
