// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Input;
using XenoAtom.UI.Phases;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>The places of an app, of which one is open: the pages of a window, or the folders of a mailbox. In a narrow window it is a strip of icons.</summary>
/// <typeparam name="T">The type of the places. Two that are equal are the same place.</typeparam>
/// <example>
/// <code>
/// var place = new State&lt;Page&gt;(pages[0]);
/// var list = new NavigationList&lt;Page&gt;(place, pages)
/// {
///     Name = "Places",
///     ItemText = static page => page.Title,
///     ItemIcon = static page => page.Icon,
///     ItemGroup = static page => page.Group,
///     ItemNumber = static page => page.Waiting.Value,
/// }.ShowsNames(() => window.Size.Width > 700);
/// </code>
/// </example>
/// <remarks>
/// <para>The arrow keys open the next place at once, and so do the first letters of its name. One place stays open, also after a press with Ctrl.</para>
/// <para>
/// The list writes its <see cref="ItemsView{T, TKey}.Selection"/> itself: it follows <see cref="Value"/>. What the functions read of a place changes the row when it changes, but for the group, the
/// filter and the order see <see cref="ItemsView{T, TKey}.Refresh"/>.
/// </para>
/// </remarks>
public sealed partial class NavigationList<T> : ItemsView<T, T>
    where T : notnull
{
    private readonly BindableList<T> _places;
    private readonly Comparison<string> _groupOrder;
    private Run? _follow;

    private bool _hadNames = true;

    // The place to which the list has scrolled.
    private (bool IsThere, T? Place) _shown;

    /// <summary>Initializes a new instance of the <see cref="NavigationList{T}"/> class.</summary>
    /// <param name="value">The open place, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="places">The places.</param>
    public NavigationList(Source<T> value, params ReadOnlySpan<T> places) : this(value, new BindableList<T>(places.ToArray()))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="NavigationList{T}"/> class for places that come and go.</summary>
    /// <param name="value">The open place, such as a <see cref="State{T}"/>. A choice writes it.</param>
    /// <param name="places">The places.</param>
    /// <exception cref="ArgumentNullException"><paramref name="places"/> is <see langword="null"/>.</exception>
    public NavigationList(Source<T> value, BindableList<T> places) : base(new ListItems<T>(places ?? throw new ArgumentNullException(nameof(places))), static place => place)
    {
        _places = places;
        _groupOrder = CompareGroups;
        GroupHeader = static group => new TextBlock(() => group.Value.Name).Trimming(TextTrimming.End);
        this.Value(value);
    }

    /// <summary>Called when somebody has gone to another place with the pointer, with a key or with a screen reader, and not when the app sets it.</summary>
    [RoutedEvent]
    public partial event EventHandler<ChosenEventArgs<T>>? Chosen;

    /// <summary>Gets or sets the open place. When it is not in the list, none is open there.</summary>
    [Bindable]
    public partial T Value { get; set; } = default!;

    /// <summary>Gets or sets whether the names are there. Without them the list is as narrow as its icons, and a name comes as a hint. By default <see langword="true"/>.</summary>
    /// <remarks>A place without an icon has the first letter of its name there, a group has a line, and a number that asks for something is a dot.</remarks>
    [Bindable]
    public partial bool ShowsNames { get; set; } = true;

    /// <summary>Gets or sets what gets the icon of a place, or <see langword="null"/> without icons.</summary>
    [Bindable]
    public partial Func<T, IconData?>? ItemIcon { get; set; }

    /// <summary>Gets or sets what gets the number at the end of a row, such as how many things are in a place, or <see langword="null"/> without numbers. The function returns <see langword="null"/> for a place without one.</summary>
    [Bindable]
    public partial Func<T, int?>? ItemNumber { get; set; }

    /// <summary>Gets or sets what says whether the number of a place asks for something, such as updates that wait. It has the color of a signal then.</summary>
    [Bindable]
    public partial Func<T, bool>? UrgentWhen { get; set; }

    /// <summary>Gets or sets what gets how deep a place is in others, or <see langword="null"/> when all are beside each other. The first level is 0, and each one begins a little later.</summary>
    [Bindable]
    public partial Func<T, int>? ItemLevel { get; set; }

    /// <inheritdoc/>
    /// <remarks>The app has written the places in their order, so the groups come in it too.</remarks>
    private protected override ItemsQuery<T> Query => base.Query is { Group: not null, GroupOrder: null } query ? query with { GroupOrder = _groupOrder } : base.Query;

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{T, bool})"/>
    public NavigationList<T> Filter(Func<T, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{Func{T, bool}})"/>
    public NavigationList<T> Filter(Func<Func<T, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<T, bool>?>(filter));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Comparison{T})"/>
    public NavigationList<T> Order(Comparison<T> order)
    {
        ItemOrder = order;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Func{Comparison{T}})"/>
    public NavigationList<T> Order(Func<Comparison<T>?> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Bind.ItemOrder.BindTo(new Computed<Comparison<T>?>(order));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.GroupBy(Func{T, string})"/>
    public NavigationList<T> GroupBy(Func<T, string> group)
    {
        ItemGroup = group;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.GroupBy(Func{Func{T, string}})"/>
    public NavigationList<T> GroupBy(Func<Func<T, string>?> group)
    {
        ArgumentNullException.ThrowIfNull(group);
        Bind.ItemGroup.BindTo(new Computed<Func<T, string>?>(group));
        return this;
    }

    /// <inheritdoc/>
    internal override ListHeaderKind HeaderLook => ShowsNames ? ListHeaderKind.Plain : ListHeaderKind.Line;

    /// <inheritdoc/>
    internal override void UpdateItems()
    {
        base.UpdateItems();
        if (ShowsNames is var names && names != _hadNames)
        {
            _hadNames = names;
            Rows.ForgetWidth();
        }
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item) => new NavigationRow(this, new Place(this, item));

    /// <inheritdoc/>
    private protected override string? GetDefaultText(T item) => item as string ?? $"{item}";

    /// <inheritdoc/>
    protected override ControlRenderer GetRenderer(Skin skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        return skin.GetListView(this);
    }

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        _follow = Window!.Queue.Add(Follow);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _follow?.Dispose();
        _follow = null;
        base.OnDetached();
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        base.OnReloaded(old);
        if (old is NavigationList<T> list)
        {
            Write(list.Bind.Value.Peek());
        }
    }

    /// <inheritdoc/>
    private protected override void OnSelected()
    {
        if (Bind.Selection.Peek().TryPeekOnly(out var place) && !IsSame(place, Bind.Value.Peek()))
        {
            Write(place);
            base.OnSelected();
            if (HasListener(ChosenEvent))
            {
                Raise(ChosenEvent, new ChosenEventArgs<T>(place));
            }
        }

        // Somebody has pressed the open place with Ctrl, or the app wants another one than the user.
        Select(Bind.Value.Peek());
    }

    private static bool IsSame(T? a, T? b) => EqualityComparer<T>.Default.Equals(a, b);

    /// <summary>Goes with the value, and finds its row again when others come and go.</summary>
    private void Follow()
    {
        var value = Value;
        SyncItems();
        using var untracked = Run.Untracked();
        Select(value);
        if (value is null || IndexOf(value) is not (>= 0 and var index))
        {
            _shown = default;
            return;
        }

        if (_shown.IsThere && IsSame(_shown.Place, value))
        {
            SetCurrentIndex(index);
        }
        else
        {
            _shown = (true, value);
            if (index != Bind.CurrentIndex.Peek())
            {
                GoTo(index);
            }
        }
    }

    private void Select(T? value)
    {
        var selection = Bind.Selection.Peek();
        if (value is null)
        {
            selection.Clear();
        }
        else
        {
            selection.Set(value);
        }
    }

    private void Write(T value)
    {
        if (((Binding)Bind.Value).CanBeWritten())
        {
            Value = value;
        }
    }

    private int CompareGroups(string a, string b)
    {
        if (ItemGroup is not { } getName || a == b)
        {
            return 0;
        }

        foreach (var place in _places)
        {
            var name = getName(place);
            if (name == a)
            {
                return -1;
            }

            if (name == b)
            {
                return 1;
            }
        }

        return string.CompareOrdinal(a, b);
    }

    /// <summary>What a row shows of its place.</summary>
    private sealed class Place(NavigationList<T> list, State<T> item) : INavigationPlace
    {
        public string Text => (list.ItemText is { } get ? get(item.Value) : list.GetDefaultText(item.Value)) ?? "";

        public IconData? Icon => list.ItemIcon?.Invoke(item.Value);

        public bool HasIconRoom => list.ItemIcon is not null;

        public string? Number => list.ItemNumber?.Invoke(item.Value)?.ToString("N0", CultureInfo.CurrentCulture);

        public bool IsUrgent => list.UrgentWhen?.Invoke(item.Value) == true;

        public int Level => Math.Max(0, list.ItemLevel?.Invoke(item.Value) ?? 0);

        public bool ShowsName => list.ShowsNames;
    }
}
