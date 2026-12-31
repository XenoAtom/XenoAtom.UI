// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A list with a check box for each item. A press on a row or Space turns it on and off.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <example>
/// <code>
/// var chosen = new ItemSelection&lt;string&gt;();
/// new SelectionList&lt;Folder, string&gt;(folders, static f => f.Path)
/// {
///     Name = "Folders to copy",
///     ItemText = static f => f.Name,
///     Checked = chosen,
///     ShowsAll = true,
/// };
/// </code>
/// </example>
/// <remarks>
/// <para>What is checked is kept by its key, as the selection of each list. So it stays while a filter hides an item, or while the items change.</para>
/// <para>For a few choices that are always the same, some <see cref="CheckBox"/> in a <see cref="VStack"/> are simpler.</para>
/// </remarks>
public sealed partial class SelectionList<T, TKey> : ItemsView<T, TKey>, ICheckList
    where TKey : notnull
{
    private readonly Func<State<T>, Visual>? _create;

    // For what the items were counted.
    private (ItemSelection<TKey>? Checked, int Version, int Items) _counted;

    // Whether somebody has changed what is checked. Only then it outlives a hot reload.
    private bool _isUsed;

    /// <summary>Initializes a new instance of the <see cref="SelectionList{T, TKey}"/> class that shows the <see cref="ItemsView{T, TKey}.ItemText"/> of the items.</summary>
    /// <param name="items">The items.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> or <paramref name="getKey"/> is <see langword="null"/>.</exception>
    public SelectionList(BindableList<T> items, Func<T, TKey> getKey) : this(items, getKey, create: null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SelectionList{T, TKey}"/> class.</summary>
    /// <param name="items">The items.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <param name="create">Makes the visual of an item beside its check box, or <see langword="null"/> for the <see cref="ItemsView{T, TKey}.ItemText"/>. As in a <see cref="ListView{T, TKey}"/>, another item can get it later.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> or <paramref name="getKey"/> is <see langword="null"/>.</exception>
    public SelectionList(BindableList<T> items, Func<T, TKey> getKey, Func<State<T>, Visual>? create) : base(new ListItems<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
        _create = create;
        SelectionMode = SelectionMode.None;
        // One line each: with large texts in a narrow list, the rows need the height.
        var all = new CheckBox(new TextBlock(() => UIStrings.Of(this).SelectAll) { MaxLines = 1, Trimming = TextTrimming.End })
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Grow(1).IsOn(() => All == SemanticToggle.On).IsMixed(() => All == SemanticToggle.Mixed).IsEnabled(() => ItemCount > 0).OnToggled(_ => TurnAll());
        var count = new TextBlock(() => UIStrings.Of(this).GetResultCount(CheckedCount.ToString("N0", CultureInfo.CurrentCulture), ItemCount.ToString("N0", CultureInfo.CurrentCulture))) { Color = ThemeColor.InkFaint, Kind = TextKind.BodySmall, MaxLines = 1, Trimming = TextTrimming.End };
        HeaderPart = new VStack(new HStack(all, count) { Spacing = 8, Padding = new InsetsF64(12, 6) }, new Rule()).IsVisible(() => ShowsAll);
        AddChild(HeaderPart);
    }

    /// <summary>Called when somebody has checked an item or taken its check away. A change that the app makes itself does not call it.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? CheckedChanged;

    /// <summary>Gets or sets which items are checked. The app can read and change it, and share it.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ItemSelection<TKey> Checked { get; set; } = new();

    /// <summary>
    /// Gets or sets whether a line above the items has a check box for all of them, and says how many are checked. It counts only the items that the list shows: with a filter it leaves the hidden ones as they are.
    /// </summary>
    [Bindable]
    public partial bool ShowsAll { get; set; }

    /// <summary>Gets whether all items that the list shows are checked, or some, or none.</summary>
    [Bindable]
    private partial SemanticToggle All { get; set; } = SemanticToggle.Off;

    [Bindable]
    private partial int CheckedCount { get; set; }

    /// <inheritdoc/>
    private protected override bool TakesSpace => true;

    bool ICheckList.Toggle(CheckRow row)
    {
        Sync();
        var index = row.Bind.Index.Peek();
        if ((uint)index >= (uint)RowCount || GetKind(index) != RowKind.Item)
        {
            return false;
        }

        SetCurrentIndex(index);
        Turn(index);
        return true;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{T, bool})"/>
    public SelectionList<T, TKey> Filter(Func<T, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{Func{T, bool}})"/>
    public SelectionList<T, TKey> Filter(Func<Func<T, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<T, bool>?>(filter));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Comparison{T})"/>
    public SelectionList<T, TKey> Order(Comparison<T> order)
    {
        ItemOrder = order;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Func{Comparison{T}})"/>
    public SelectionList<T, TKey> Order(Func<Comparison<T>?> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Bind.ItemOrder.BindTo(new Computed<Comparison<T>?>(order));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.GroupBy(Func{T, string})"/>
    public SelectionList<T, TKey> GroupBy(Func<T, string> group)
    {
        ItemGroup = group;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.GroupBy(Func{Func{T, string}})"/>
    public SelectionList<T, TKey> GroupBy(Func<Func<T, string>?> group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Bind.ItemGroup.BindTo(new Computed<Func<T, string>?>(group));
        return this;
    }

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListView(this);
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        base.OnReloaded(old);
        if (old is SelectionList<T, TKey> list && list._isUsed && !Bind.Checked.IsBound && !ReferenceEquals(Bind.Checked.Peek(), list.Bind.Checked.Peek()))
        {
            _isUsed = true;
            Bind.Checked.Peek().CopyFrom(list.Bind.Checked.Peek());
        }
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item)
    {
        var row = new CheckRow(this, this, () => GetItemText(item.Value));
        row.SetContent(_create is null
            ? new TextBlock(() => GetItemText(item.Value)) { MaxLines = 1, Trimming = TextTrimming.End }
            : _create(item) ?? throw new InvalidOperationException($"{this} has got no visual for {item.Value}."));
        return row;
    }

    /// <inheritdoc/>
    private protected override string? GetDefaultText(T item) => item as string ?? $"{item}";

    /// <inheritdoc/>
    private protected override void OnRowsFound(double seen)
    {
        var chosen = Checked;
        _ = chosen.Keys;
        foreach (var row in Rows.Rows)
        {
            if (row is CheckRow item && row.Bind.Index.Peek() is >= 0 and var index)
            {
                item.IsChecked = chosen.Contains(GetKey(index));
            }
        }

        if (ShowsAll && _counted != (chosen, chosen.Version, ItemsVersion))
        {
            _counted = (chosen, chosen.Version, ItemsVersion);
            var count = 0;
            for (var i = 0; i < Bind.RowCount.Peek(); i++)
            {
                count += GetKind(i) == RowKind.Item && chosen.Contains(GetKey(i)) ? 1 : 0;
            }

            CheckedCount = count;
            All = count == 0 ? SemanticToggle.Off : count == ItemCount ? SemanticToggle.On : SemanticToggle.Mixed;
        }
    }

    /// <inheritdoc/>
    private protected override bool OnRowPressed(ItemRow row, in PointerEvent e)
    {
        Sync();
        if (row.Bind.Index.Peek() is >= 0 and var index)
        {
            Turn(index);
        }

        return true;
    }

    /// <inheritdoc/>
    private protected override void PressSpace(int index, KeyModifiers modifiers) => Turn(index);

    private string? GetItemText(T item) => ItemText is { } get ? get(item) : GetDefaultText(item);

    /// <summary>Checks an item, or takes its check away.</summary>
    private void Turn(int index)
    {
        var (chosen, key) = (Bind.Checked.Peek(), GetKey(index));
        if (!chosen.Remove(key))
        {
            chosen.Add(key);
        }

        OnUsed();
    }

    /// <summary>Checks all items that the list shows, or none of them when all are checked already.</summary>
    private void TurnAll()
    {
        Sync();
        var chosen = Bind.Checked.Peek();

        // The keys are those of now, whatever somebody does who hears of the change.
        TKey[] keys = [.. GetKeys(0, RowCount - 1)];
        if (Array.TrueForAll(keys, chosen.Contains))
        {
            chosen.Remove(keys);
        }
        else
        {
            chosen.Add(keys);
        }

        OnUsed();
    }

    private void OnUsed()
    {
        _isUsed = true;
        Raise(CheckedChangedEvent);
    }
}
