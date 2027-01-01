// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>
/// A list of items as tiles beside each other, such as the pictures of a folder. As many as there is room for stand in a line, and they grow until they fill it. It has tiles only for what
/// can be seen, so a million items cost no more than a few.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <example>
/// <code>
/// new TileView&lt;Photo, string&gt;(photos, static p => p.Path)
/// {
///     Name = "Photos",
///     TileWidth = 160,
///     ItemText = static p => p.Name,
///     ItemContent = static (p, _) => new VStack(
///         new Image { Height = 110 }.Source(() => p.Value.Thumbnail),
///         new TextBlock(() => p.Value.Name)),
/// };
/// </code>
/// </example>
/// <remarks>
/// <para>
/// Selection, groups, drags and the way to load items later are those of each <see cref="ItemsView{T, TKey}"/>. A tile gets its item as a <see cref="State{T}"/>, as a row of a
/// <see cref="ListView{T, TKey}"/> does.
/// </para>
/// <para>
/// All tiles have the same size. Without a <see cref="ItemsView.RowHeight"/> they are as high as the highest one that was seen. With an <see cref="ItemShape"/> they have the shape of their
/// items instead: each line fills the list from side to side, and is about as high as <see cref="ItemsView.RowHeight"/> says, or 180 units.
/// </para>
/// <para><see cref="ItemsView.RowMotion"/> has no effect: a tile that goes to another line would cross all others.</para>
/// </remarks>
public sealed partial class TileView<T, TKey> : ItemsView<T, TKey>, ITileItems
    where TKey : notnull
{
    // What the rows were made with.
    private Func<State<T>, TileRow, Visual>? _content;

    // Where the keys go up and down, also through a line that is shorter, and the item to which they have gone.
    private (int Index, double X) _way = (-1, 0);

    /// <summary>Initializes a new instance of the <see cref="TileView{T, TKey}"/> class.</summary>
    /// <param name="items">The items.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public TileView(BindableList<T> items, Func<T, TKey> getKey) : base(new ListItems<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TileView{T, TKey}"/> class for items that are loaded when somebody looks at them.</summary>
    /// <param name="items">The items. Where they come from has to filter and sort them, so <see cref="ItemsView{T, TKey}.ItemFilter"/>, <see cref="ItemsView{T, TKey}.ItemOrder"/> and <see cref="ItemsView{T, TKey}.ItemGroup"/> cannot be used.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public TileView(PagedItems<T> items, Func<T, TKey> getKey) : base(new PagedSource<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
    }

    /// <summary>Gets or sets what makes the visual of an item, or <see langword="null"/> for a line with its <see cref="ItemsView{T, TKey}.ItemText"/>.</summary>
    /// <remarks>
    /// The function gets the item and its row. A row that is scrolled away shows another item later, so the visual reads the item in functions, and keeps nothing of it. The row says whether it
    /// is pointed at or selected: <c>new TextBlock(() =&gt; item.Value.Name).Color(() =&gt; row.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft)</c>.
    /// </remarks>
    [Bindable]
    public partial Func<State<T>, TileRow, Visual>? ItemContent { get; set; }

    /// <summary>Gets or sets the least width of a tile. The tiles of a line grow until they fill it. In a list that is narrower, a tile is as wide as the list.</summary>
    [Bindable, DefaultValue(160d)]
    public partial double TileWidth { get; set; } = 160;

    /// <summary>Gets or sets the room between two tiles, and between two lines.</summary>
    [Bindable, DefaultValue(8d)]
    public partial double Spacing { get; set; } = 8;

    /// <summary>Gets or sets the space between the edge of a tile and what it shows. Without it, a picture goes to the edges, and the mark of a selected tile is drawn over it.</summary>
    [Bindable]
    public partial InsetsF64 TilePadding { get; set; } = new(8);

    /// <summary>
    /// Gets or sets a function that gets how much wider than high an item is, such as 1.5 for a photo. Then the tiles are a wall: they fill each line from side to side, and nothing is cut off a
    /// picture. By default there is none, and all tiles have one size.
    /// </summary>
    /// <remarks>
    /// It is asked for all items when something has changed, so it only reads what is known. When the shape of an item is known later, replace the item in the list. What is
    /// narrower than 0.4 or wider than 4 is taken as that.
    /// </remarks>
    [Bindable]
    public partial Func<T, double>? ItemShape { get; set; }

    /// <summary>Shows only some of the items.</summary>
    /// <param name="filter">Says whether an item is there.</param>
    /// <returns>The list.</returns>
    public TileView<T, TKey> Filter(Func<T, bool> filter)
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
    public TileView<T, TKey> Filter(Func<Func<T, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<T, bool>?>(filter));
        return this;
    }

    /// <summary>Shows the items in another order.</summary>
    /// <param name="order">Compares two items.</param>
    /// <returns>The list.</returns>
    public TileView<T, TKey> Order(Comparison<T> order)
    {
        ItemOrder = order;
        return this;
    }

    /// <summary>Shows the items in another order, and in a new one when a value changes that the function reads.</summary>
    /// <param name="order">Reads the values, and makes what compares two items.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="order"/> is <see langword="null"/>.</exception>
    public TileView<T, TKey> Order(Func<Comparison<T>?> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Bind.ItemOrder.BindTo(new Computed<Comparison<T>?>(order));
        return this;
    }

    /// <summary>Puts items with the same name together under a header.</summary>
    /// <param name="group">Gets the name of the group of an item.</param>
    /// <returns>The list.</returns>
    public TileView<T, TKey> GroupBy(Func<T, string> group)
    {
        ItemGroup = group;
        return this;
    }

    /// <summary>Puts items with the same name together under a header, and in other groups when a value changes that the function reads.</summary>
    /// <param name="group">Reads the values, and makes what gets the name of the group of an item.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="group"/> is <see langword="null"/>.</exception>
    public TileView<T, TKey> GroupBy(Func<Func<T, string>?> group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Bind.ItemGroup.BindTo(new Computed<Func<T, string>?>(group));
        return this;
    }

    /// <summary>Lets the tiles be a wall, on which each one has the shape of its item. See <see cref="ItemShape"/>.</summary>
    /// <param name="shape">Gets how much wider than high an item is.</param>
    /// <returns>The list.</returns>
    public TileView<T, TKey> ShapeBy(Func<T, double> shape)
    {
        ItemShape = shape;
        return this;
    }

    /// <summary>Lets the tiles be a wall or not, as a function says. See <see cref="ItemShape"/>.</summary>
    /// <param name="shape">Reads the values, and gets the function for the shape of an item, or <see langword="null"/> for tiles of one size.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="shape"/> is <see langword="null"/>.</exception>
    public TileView<T, TKey> ShapeBy(Func<Func<T, double>?> shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        Bind.ItemShape.BindTo(new Computed<Func<T, double>?>(shape));
        return this;
    }

    /// <summary>Lets the user drag tiles: all selected ones when the pressed tile is one of them, and otherwise this one.</summary>
    /// <param name="create">Gets the items in their order when a drag begins, and returns what is dragged, or <see langword="null"/> for nothing.</param>
    /// <returns>The list.</returns>
    /// <remarks>With <see cref="PagedItems{T}"/> no drag begins while a selected item is not here, because the app would not hear of it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">There is such a function already.</exception>
    public TileView<T, TKey> DragItems(Func<IReadOnlyList<T>, DragData?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Drags.SetSource(create);
        return this;
    }

    /// <summary>Lets the user drop something on a tile.</summary>
    /// <typeparam name="TData">What a tile takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="over">Called for each move over the tile of an item. It sets <see cref="DropEvent.Effect"/> to <see cref="DropEffect.None"/> where the item takes nothing. The data is <see langword="null"/> as long as nobody knows it.</param>
    /// <param name="drop">Called when it was dropped on the tile of an item.</param>
    /// <returns>The list.</returns>
    /// <remarks>What no tile takes goes to the <c>Drop</c> of the list.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public TileView<T, TKey> DropOnItems<TData>(Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(over, drop);
        return this;
    }

    /// <summary>Lets the user drop something between two tiles.</summary>
    /// <typeparam name="TData">What the list takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="drop">Called when it was dropped, with the index at which it belongs into the <see cref="BindableList{T}"/>.</param>
    /// <returns>The list.</returns>
    /// <remarks>While the list filters, sorts or groups its items, or loads them later, a place between two tiles says nothing, and it takes nothing there.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="drop"/> is <see langword="null"/>.</exception>
    public TileView<T, TKey> DropBetweenItems<TData>(Action<DropEvent, int, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(drop);
        return this;
    }

    /// <summary>Lets the user move the tiles to another place, with the pointer, and with Alt and the arrows to the left and the right. The list moves the items in its <see cref="BindableList{T}"/>.</summary>
    /// <returns>The list.</returns>
    /// <remarks>It is not possible while the list filters, sorts or groups its items, or loads them later.</remarks>
    public TileView<T, TKey> CanMoveItems() => CanMoveItems(static () => true);

    /// <summary>Lets the user move the tiles to another place while a function says so. See <see cref="CanMoveItems()"/>.</summary>
    /// <param name="canMove">Called when the user begins, and for each move.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="canMove"/> is <see langword="null"/>.</exception>
    public TileView<T, TKey> CanMoveItems(Func<bool> canMove)
    {
        ArgumentNullException.ThrowIfNull(canMove);
        Drags.SetMove(canMove);
        return this;
    }

    /// <inheritdoc/>
    internal override InsetsF64 ItemPadding => TilePadding;

    /// <inheritdoc/>
    internal override TileSettings TileSettings => new(TileWidth is > 0 and < 1e6 and var width ? width : 1, Spacing is > 0 and < 1e6 and var spacing ? spacing : 0, RowHeight is > 0 and < 1e6 and var height ? height : double.NaN, ItemShape);

    /// <inheritdoc/>
    internal override ItemLayout CreateLayout() => new TileLines(this);

    /// <inheritdoc/>
    (int First, int End)? ITileItems.FindGroup(int index) => FindGroup(index);

    /// <inheritdoc/>
    double ITileItems.GetShape(int index) => Bind.ItemShape.Peek() is { } get && TryGetItem(index, out var item) ? get(item) : 1;

    /// <inheritdoc/>
    private protected override int GetMoveStep(Key key) => key switch
    {
        Key.Left => IsRightToLeft ? 1 : -1,
        Key.Right => IsRightToLeft ? -1 : 1,
        _ => 0,
    };

    /// <inheritdoc/>
    private protected override bool ArrowsTurnGroups => false;

    /// <inheritdoc/>
    private protected override int FindWithKey(int current, Key key)
    {
        if (key is Key.Left or Key.Right)
        {
            // From the end of a line it goes on with the next one, as reading does.
            var step = GetMoveStep(key);
            var beside = ItemWay.Find(this, current < 0 && step < 0 ? RowCount - 1 : current + step, step);
            return beside >= 0 ? beside : current;
        }

        if (key is not (Key.Up or Key.Down or Key.PageUp or Key.PageDown) || current < 0 || RowCount == 0)
        {
            return base.FindWithKey(current, key);
        }

        var x = _way.Index == current ? _way.X : Rows.GetBounds(current).Center.X;
        var (line, isDown) = (Rows.GetLine(current), key is Key.Down or Key.PageDown);
        if (key is Key.PageUp or Key.PageDown)
        {
            // One line stays in view, and it goes on by one in any case.
            var ((top, height), viewport) = (Rows.GetPlace(current), ScrollPart.Bind.Viewport.Peek().Height);
            var far = Rows.GetLine(Math.Max(0, Rows.FindIndex(isDown ? top + viewport - height : Math.Max(0, top + height - viewport))));
            line = isDown && far.First > line.Last ? (far.First, far.First - 1) : !isDown && far.Last < line.First ? (far.Last + 1, far.Last) : line;
        }

        // Over the headers of groups, when the keys do not go to them.
        var next = isDown ? ItemWay.Find(this, line.Last + 1, 1) : ItemWay.Find(this, line.First - 1, -1);
        if (next < 0)
        {
            return current;
        }

        next = Rows.FindInLine(next, x);
        _way = (next, x);
        return next;
    }

    /// <inheritdoc/>
    private protected override bool TakeRowParts() => !ReferenceEquals(_content, _content = ItemContent);

    /// <inheritdoc/>
    private protected override string? GetDefaultText(T item) => item as string ?? (ItemContent is null ? $"{item}" : null);

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item)
    {
        var row = new TileRow(this);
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
