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
    public ListView(BindableList<T> items, Func<T, TKey> getKey, Func<State<T>, Visual> create) : base(items, getKey)
    {
        ArgumentNullException.ThrowIfNull(create);
        _create = create;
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
