// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Globalization;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using DefaultValueAttribute = System.ComponentModel.DefaultValueAttribute;

namespace XenoAtom.UI.Controls;

/// <summary>
/// What all lists have in common: rows only for the items that can be seen, a current item to which the keys go, and items that are selected. <see cref="ListView{T, TKey}"/> shows
/// any visual for an item.
/// </summary>
/// <remarks>
/// <para>
/// The list has the keyboard itself, and its current row shows where the keys go. Controls in this row can be reached with Tab. A row that somebody has used, for example by writing
/// in a field, is never given to another item.
/// </para>
/// <para>In a panel it takes the room that is left. Without a limit, such as in a scroll viewer, it is as high as its first ten rows.</para>
/// </remarks>
public abstract partial class ItemsView : Control, IItemList
{
    // How many rows it wants to show without a reason for more.
    internal const int NaturalRows = 10;

    private readonly ItemRows _rows;
    private readonly TypeToFind _typed = new();

    private int _rangeStart = -1;
    private int _ways;

    private Visual? _lastFocused;

    // The row whose press counts when the button goes up: a finger can scroll too, and who presses one of several selected rows can drag all of them.
    private ItemRow? _waiting;

    // What a click uses, where one is enough: the item that was pressed, and its row.
    private RoutedEventArgs? _click;
    private ItemRow? _clickRow;

    /// <summary>Gets or sets a row that changes move with its item, also when the item has another key after them. It is -1 when the item has gone.</summary>
    private protected int FollowedRow { get; set; } = -1;

    /// <summary>Gets or sets what lets the user drag the rows and drop something on them, or <see langword="null"/> when the app wants neither.</summary>
    private protected RowDrag? RowDrag { get; set; }

    /// <summary>Gets whether somebody drags the row at an index.</summary>
    internal bool IsLifted(int index) => RowDrag?.IsLifted(index) == true;

    private protected ItemsView()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        _rows = new ItemRows(this);
        ScrollPart = new ScrollViewer(_rows) { LeavesKeys = true, TellsMinHeight = true };
        AddChild(ScrollPart);
        EmptyPart = new If(() => HasNoItems && (EmptyContent is not null || HasEmptyState), CreateEmpty);
        AddChild(EmptyPart);
    }

    /// <summary>Called when a person or a program has selected other items. A change that the app makes itself does not call it.</summary>
    [RoutedEvent]
    public partial event EventHandler<RoutedEventArgs>? SelectionChanged;

    /// <summary>Gets or sets how many items can be selected. By default one.</summary>
    [Bindable]
    public partial SelectionMode SelectionMode { get; set; } = SelectionMode.One;

    /// <summary>Gets how rows are selected now. A grid in which somebody selects cells has no selected rows.</summary>
    internal SelectionMode RowSelection => SelectsCells ? SelectionMode.None : SelectionMode;

    /// <summary>Gets whether the keys and the pointer select cells, and no rows.</summary>
    internal virtual bool SelectsCells => false;

    /// <summary>Called when somebody has gone to a row with a key or a press while they select cells.</summary>
    /// <param name="extends">Whether what is selected goes on up to this row.</param>
    private protected virtual void OnWentWithCells(bool extends)
    {
    }

    /// <summary>
    /// Gets or sets whether one click uses an item, as a double click and Enter do. By default a click only selects it. It is for a list that opens what somebody presses, such as in a side bar. The
    /// arrows still only go from item to item.
    /// </summary>
    [Bindable]
    public partial bool ActivatesOnClick { get; set; }

    /// <summary>
    /// Gets or sets the height of all rows, or <see cref="double.NaN"/>, the default, when each row is as high as its content. With a height, a row is never measured before it
    /// is seen, so the scroll bar is exact.
    /// </summary>
    [Bindable, DefaultValue(double.NaN)]
    public partial double RowHeight { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets how the rows that can be seen go to another place when a few items come, go or move. By default <see cref="Motion.None"/>: they are there at once. So they are in any
    /// case after many changes at once, and while the list is scrolled.
    /// </summary>
    [Bindable]
    public partial Motion RowMotion { get; set; }

    /// <summary>
    /// Gets or sets the height of the headers of groups, or <see cref="double.NaN"/>, the default. Then they are as high as <see cref="RowHeight"/> says, and without it as high as their content. High
    /// rows, such as those with a picture, need it.
    /// </summary>
    [Bindable, DefaultValue(double.NaN)]
    public partial double GroupHeaderHeight { get; set; } = double.NaN;

    /// <summary>
    /// Gets or sets what the headers of groups look like. By default a band that stays at the top while its items are scrolled. With <see cref="ListHeaderKind.Plain"/> only the text is there, which
    /// is quieter between pictures. A <see cref="NavigationList{T}"/> chooses it by itself.
    /// </summary>
    [Bindable]
    public partial ListHeaderKind GroupHeaderKind { get; set; }

    /// <summary>
    /// Gets or sets the names of the groups that are closed, so that only their header is there, or <see langword="null"/> when nobody can close a group. That is the default. With a set the headers
    /// have an arrow. A click on a header closes and opens its group, and the keys go to it too: Left closes it, Right opens it, and Space does both, and so does Enter in a list that uses it (<see cref="ItemsView{T, TKey}.Activated"/>).
    /// </summary>
    /// <remarks>
    /// The app can read and change it, keep it for the next time, and share it between two lists. <see cref="ItemSelection{TKey}.SetAll"/> closes all groups, also those that come later.
    /// An item in a closed group is there as one that a filter hides: it stays selected, and it has no row, so <see cref="ItemsView{T, TKey}.IndexOf"/> does not find it.
    /// </remarks>
    /// <example>
    /// <code>
    /// new DataGrid&lt;Service, string&gt;(services, static service => service.Name) { ClosedGroups = new() }.GroupBy(static service => service.State);
    /// </code>
    /// </example>
    [Bindable]
    public partial ItemSelection<string>? ClosedGroups { get; set; }

    /// <summary>
    /// Gets or sets what makes the visual that the list shows while it has no items, or <see langword="null"/>. It says what belongs here, and has the action that brings it.
    /// </summary>
    [Bindable]
    public partial Func<Visual>? EmptyContent { get; set; }

    /// <summary>Gets the index of the item to which the keys have gone, or -1.</summary>
    [Bindable]
    public partial int CurrentIndex { get; private protected set; } = -1;

    /// <summary>Gets the number of items that the list shows, also of those without a visual.</summary>
    [Bindable]
    public partial int ItemCount { get; private set; }

    /// <summary>Gets whether the list has looked at its items, and there are none. While it still looks, it says nothing about them.</summary>
    [Bindable]
    private protected partial bool HasNoItems { get; set; }

    /// <summary>
    /// Gets whether the list still shows its former items in their former order, because it sorts, filters or groups more than 10,000 of them. It does this in parts, so that the window goes on
    /// meanwhile, and then all rows change at once. What the list says about its rows is true for those that it shows.
    /// </summary>
    /// <remarks>A test waits for it: <c>app.WaitUntil(() => !list.IsArranging)</c>.</remarks>
    [Bindable]
    public partial bool IsArranging { get; private protected set; }

    /// <summary>Gets the number of rows. An index of the list is one of a row: with groups each header is a row too.</summary>
    /// <remarks>After a change of the items it is another one from the next frame on, or as soon as the list is asked for a row, such as with <see cref="GoTo"/>.</remarks>
    [Bindable]
    public partial int RowCount { get; private set; }

    /// <summary>Gets what scrolls the rows. A renderer gives it its place.</summary>
    public ScrollViewer ScrollPart { get; }

    /// <summary>Gets what stands above the rows and does not go up and down with them, such as the titles of columns, or <see langword="null"/>. A renderer gives it its place, and draws it last.</summary>
    public Visual? HeaderPart { get; private protected init; }

    /// <summary>Gets what stands below the rows and does not go up and down with them, such as the sums of columns, or <see langword="null"/>. A renderer gives it its place, and draws it last.</summary>
    public Visual? FooterPart { get; private protected init; }

    /// <summary>Gets what shows the <see cref="EmptyContent"/>. A renderer gives it its place.</summary>
    public Visual EmptyPart { get; }

    /// <summary>Gets whether the list itself has the keyboard, and not a control in a row. It keeps it while a menu of it is open.</summary>
    [Bindable]
    internal partial bool HasKeyboard { get; private set; }

    /// <summary>Gets the space around what each item shows, for a list whose app decides it.</summary>
    internal virtual InsetsF64 ItemPadding => default;

    /// <summary>Gets what the places of the items depend on, for a list with several ones in a line.</summary>
    internal virtual TileSettings TileSettings => default;

    /// <summary>Makes what knows the places of the items. It is called before the constructor of the list runs.</summary>
    internal virtual ItemLayout CreateLayout() => new ItemHeights();

    /// <summary>Gets the row of the current item.</summary>
    [Bindable]
    internal partial ItemRow? CurrentRow { get; private set; }

    /// <summary>Gets or sets the row under the pointer, or <see langword="null"/>. Only what shows the actions of a row reads it, so that the pointer finds no rows again in other lists.</summary>
    [Bindable]
    internal partial ItemRow? PointedRow { get; set; }

    internal ItemRows Rows => _rows;

    /// <summary>Gets what the headers of the groups look like. It decides too whether they stay at the top.</summary>
    internal virtual ListHeaderKind HeaderLook => GroupHeaderKind;

    /// <inheritdoc/>
    protected internal override bool IsPointerTarget => true;

    /// <inheritdoc/>
    protected internal override bool IsFocusable => true;

    CultureInfo IItemList.Language => UIStrings.Of(this).Language;

    /// <summary>Makes an item the current one, and scrolls to it. It is not selected by this.</summary>
    /// <param name="index">The index of its row. For the header of a group, the first item of the group is taken, unless <see cref="ClosedGroups"/> lets the keys go to headers.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not in the list.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void GoTo(int index)
    {
        VerifyAccess();
        Sync();
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)RowCount, nameof(index));
        SetCurrent(FindUsable(index), Motion.None);
    }

    /// <summary>Scrolls as little as necessary to show an item. The current item stays the same.</summary>
    /// <param name="index">The index.</param>
    /// <param name="motion">How long it takes. A long way is always made at once.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not in the list.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ScrollTo(int index, Motion motion)
    {
        VerifyAccess();
        Sync();
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)RowCount, nameof(index));
        _rows.GoTo(index, motion);
        OnWentTo(index);
    }

    /// <summary>For a renderer: measures the rows.</summary>
    /// <param name="context">The context of <see cref="Rendering.ControlRenderer{TControl}.Measure"/>.</param>
    /// <param name="padding">The space around all rows. It scrolls with them.</param>
    /// <returns>The size.</returns>
    public SizeHints MeasureContent(Rendering.MeasureContext context, InsetsF64 padding)
    {
        _rows.Padding = padding;
        var hints = context.Measure(ScrollPart, context.Constraints);
        return hints with { Min = new SizeF64(hints.Min.Width, 0), Natural = new SizeF64(hints.Natural.Width, hints.Min.Height), GrowX = 1, GrowY = 1, ShrinkX = 1, ShrinkY = 1 };
    }

    int IItemList.ItemCount => RowCount;

    bool IItemList.CanUse(int index) => CanUse(index) || CanTurnGroups;

    string IItemList.GetText(int index) => GetItemText(index) ?? "";

    int IItemList.FindHere(int index) => FindLoaded(index);

    /// <summary>Takes the changes of the items. A run that calls this runs again after the next one.</summary>
    internal abstract void SyncItems();

    /// <summary>Takes the changes of the items, at the start of a frame in which the rows are found again.</summary>
    internal virtual void UpdateItems() => SyncItems();

    /// <summary>Gets a number for how all rows look, beside their items and the sizes of the theme. With another one the list forgets how high and how wide they were.</summary>
    internal virtual int RowLook => 0;

    /// <summary>Makes a row for an item, with a visual in it.</summary>
    internal abstract ItemRow CreateRow(int index);

    /// <summary>Lets a row show another item. When it fails, the row can show anything.</summary>
    internal abstract void SetItem(ItemRow row, int index);

    /// <summary>Gets the text by which somebody finds an item.</summary>
    private protected abstract string? GetItemText(int index);

    /// <summary>Gets whether a row has an item, which somebody can select, use and drag. The header of a group has none.</summary>
    private bool CanUse(int index) => !IsHeader(index);

    /// <summary>Gets whether the headers of groups close and open them. Then the keys go to the headers too. A line has no room for an arrow.</summary>
    internal bool CanTurnGroups => HasClosableGroups && HeaderLook != ListHeaderKind.Line;

    /// <summary>Gets whether the app lets somebody close groups.</summary>
    internal abstract bool HasClosableGroups { get; }

    /// <summary>Gets whether a row is the header of a closed group.</summary>
    internal abstract bool IsClosedHeader(int index);

    /// <summary>Closes or opens a group, and goes to its header.</summary>
    /// <param name="index">The row of the header.</param>
    /// <param name="isOpen">Whether it is open afterwards, or <see langword="null"/> for the other way around.</param>
    /// <returns>Whether that has changed something.</returns>
    internal abstract bool TurnGroup(int index, bool? isOpen);

    /// <summary>Gets whether Left and Right close and open a group. Where the items are beside each other, they go to the next one.</summary>
    private protected virtual bool ArrowsTurnGroups => true;

    /// <summary>Goes to a row and shows it.</summary>
    private protected void ShowRow(int index) => SetCurrent(index, ControlMotions.Scroll);

    /// <summary>Gets whether a row is the header of a group.</summary>
    internal abstract bool IsHeader(int index);

    /// <summary>Remembers which items are there now.</summary>
    /// <returns>What finds the first rows, one after the other, with an item that has come since then. It returns <see langword="null"/> when there are none, or when the list is too long to compare.</returns>
    internal abstract Func<(int First, int Count)?> WatchNew();

    /// <summary>Gets where a row is in the window, or <see langword="null"/> when nobody can see it.</summary>
    internal abstract RectF64? FindInWindow(int index);

    /// <summary>Gets what a row has to be for what it shows.</summary>
    internal abstract RowKind GetKind(int index);

    /// <summary>Tells where the items come from which ones are needed.</summary>
    internal abstract void TellNeed(ReadOnlySpan<ItemRow> rows, bool isShown);

    /// <summary>Gets whether there is something to say about a list without items, such as that they are on their way.</summary>
    private protected abstract bool HasEmptyState { get; }

    /// <summary>Makes what stands in a list without items.</summary>
    private protected abstract Visual CreateEmpty();

    /// <summary>Gets whether the item of a row could not be loaded.</summary>
    private protected abstract bool HasFailed(int index);

    /// <summary>Gets the rows of a group with its header, or <see langword="null"/> without groups.</summary>
    internal abstract (int First, int End)? FindGroup(int index);

    /// <summary>Gets how many items are before a row.</summary>
    private protected abstract int GetItemsBefore(int index);

    /// <summary>Gets the row of an item by its number.</summary>
    private protected abstract int GetRow(int item);

    private protected abstract bool IsItemSelected(int index);

    /// <summary>Gets whether more than one item is selected.</summary>
    private protected abstract bool HasSeveralSelected { get; }

    /// <summary>Selects one item and no other one.</summary>
    private protected abstract void SelectOnly(int index);

    /// <summary>Selects an item that is not selected, or the other way around.</summary>
    private protected abstract void Toggle(int index);

    /// <summary>Selects all items between two.</summary>
    /// <param name="from">One of them.</param>
    /// <param name="to">The other one, which can be before it.</param>
    /// <param name="keepsOthers">Whether the items that are selected already stay so.</param>
    private protected abstract void SelectRange(int from, int to, bool keepsOthers);

    private protected abstract void SelectAll();

    /// <summary>Finds the first row from an index on whose item is here, or the number of rows.</summary>
    private protected abstract int FindLoaded(int index);

    /// <summary>Selects no item any more.</summary>
    private protected abstract void SelectNothing();

    /// <summary>Gets what tells the app that somebody wants to use an item, or <see langword="null"/> when nobody listens.</summary>
    private protected abstract RoutedEventArgs? CreateActivation(int index);

    /// <summary>Tells the app that somebody wants to use an item.</summary>
    private protected abstract void Activate(RoutedEventArgs activation);

    /// <summary>Gets whether the app wants to know that somebody opens an item beside what is open.</summary>
    private protected abstract bool HasActivationApart { get; }

    /// <summary>Tells the app that somebody wants to open an item beside what is open. An item that is not here does nothing.</summary>
    private protected abstract void ActivateApart(int index);

    /// <summary>Called when another item is the current one.</summary>
    private protected abstract void OnCurrentChanged();

    /// <summary>Called when a person or a program wants to see an item, also when it can be seen already.</summary>
    private protected virtual void OnWentTo(int index)
    {
    }

    /// <summary>Called when a selection with Shift begins at another item.</summary>
    private protected abstract void OnRangeStarted();

    /// <summary>Takes one change of the items, in the order in which they have happened.</summary>
    private protected void ApplyChange(in ListChange change)
    {
        RowCount = Bind.RowCount.Peek() + change.Kind switch
        {
            ListChangeKind.Insert => change.Count,
            ListChangeKind.Remove => -change.Count,
            _ => 0,
        };
        _rows.Apply(change);
        if (change.Kind == ListChangeKind.Replace)
        {
            return;
        }

        _box?.Follow(change);
        _rangeStart = ItemRows.MoveIndex(_rangeStart, change);
        FollowedRow = ItemRows.MoveIndex(FollowedRow, change);
        var current = Bind.CurrentIndex.Peek();
        if (current >= 0)
        {
            var next = ItemRows.MoveIndex(current, change);

            // After an item that has gone comes the next one, or the last one. Whether that is a header is only known after the last change.
            CurrentIndex = next >= 0 ? next : Math.Min(change.Index, RowCount - 1);
        }
    }

    /// <summary>Gets how far the current row is from the top of the content, when the user sees it, and otherwise <see cref="double.NaN"/>.</summary>
    private protected double GetSeenTop()
    {
        if (Bind.CurrentIndex.Peek() is >= 0 and var current && current < _rows.Count && ScrollPart.Scroller is { } scroller)
        {
            var ((top, height), offset) = (_rows.GetPlace(current), scroller.GetOffsetOnWay().Y);
            if (top + height > offset && top < offset + ScrollPart.Bind.Viewport.Peek().Height)
            {
                return top;
            }
        }

        return double.NaN;
    }

    /// <summary>All changes are known, and the rows have the indices of their items, or -1 when these have gone.</summary>
    /// <param name="items">The number of items.</param>
    /// <param name="count">The number of rows when all can be other ones, or -1.</param>
    /// <param name="old">The index of the current item before.</param>
    /// <param name="found">The index at which it was found by its key, or -1 when it was not looked for or has gone.</param>
    /// <param name="hasGone">Whether it was looked for, and has gone.</param>
    /// <param name="top">Where the user has seen it, or <see cref="double.NaN"/>.</param>
    private protected void FinishChanges(int items, int count, int old, int found, bool hasGone, double top)
    {
        ItemCount = items;
        if (count >= 0)
        {
            RowCount = count;
            _rows.Reset(count);
            _box?.Reset(count);
        }

        if (found >= 0)
        {
            CurrentIndex = found;
        }
        else if (hasGone)
        {
            var next = FindSuccessor(count >= 0 || Bind.CurrentIndex.Peek() < 0 ? old : Bind.CurrentIndex.Peek());
            CurrentIndex = FindUsable(Math.Min(next, Bind.RowCount.Peek() - 1));
        }

        // Who works with a row that can be seen finds it at the same place.
        _rows.FinishChanges(found >= 0 && !double.IsNaN(top) ? (found, top) : null);
        RowDrag?.FinishChanges();
        OnCurrentChanged();
    }

    /// <summary>Gets the row to which the keys go when the current item has gone. By default it is what comes at its place, or the header of its group when this was closed.</summary>
    /// <param name="index">The row at its place. It can be behind the last one.</param>
    private protected virtual int FindSuccessor(int index) => CanTurnGroups && IsClosedHeader(index - 1) ? index - 1 : index;

    /// <summary>Makes an item the current one without scrolling to it.</summary>
    private protected void SetCurrentIndex(int index)
    {
        CurrentIndex = index;
        OnCurrentChanged();
    }

    /// <summary>Gets or sets where a selection with Shift begins, or -1.</summary>
    private protected int RangeStart
    {
        get => _rangeStart;
        set
        {
            _rangeStart = value;
            OnRangeStarted();
        }
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _lastFocused = null;
        _box?.End();
    }

    /// <summary>Goes to the row in which somebody works. The keys go on from there.</summary>
    internal void FollowFocus()
    {
        // The visual with the keyboard is the list, in a row, or in a menu of one of them. A control in a row shows by itself that it has the keyboard, and the color of the list would hide when
        // the list gets it back. A menu changes nothing.
        var focused = SystemWindow!.FocusedVisual;
        var isInside = focused is not null && IsSelfOrAround(focused);
        HasKeyboard = ReferenceEquals(focused, this) || (isInside && Bind.HasKeyboard.Peek() && !Window.IsInPlace(this, focused));
        if (!ReferenceEquals(focused, _lastFocused))
        {
            _lastFocused = focused;
            if (isInside && FindRow(focused)?.Bind.Index.Peek() is >= 0 and var index)
            {
                SetCurrent(index, motion: null);
            }
        }
    }

    /// <summary>Called when each item that can be seen has its row.</summary>
    /// <param name="seen">How far the user sees the content scrolled to the side.</param>
    private protected virtual void OnRowsFound(double seen)
    {
    }

    /// <summary>Called when each item that can be seen has its row.</summary>
    /// <param name="seen">How far the user sees the content scrolled to the side.</param>
    internal void UpdateRows(double seen)
    {
        OnRowsFound(seen);
        var current = CurrentIndex;
        foreach (var row in _rows.Rows)
        {
            var index = row.Bind.Index.Peek();
            row.IsCurrent = index == current;
            row.ItemNumber = GetItemsBefore(index);
            if (row is WaitingRow waiting)
            {
                waiting.HasFailed = HasFailed(index);
            }

            row.IsSelected = !row.IsHeader && RowSelection != SelectionMode.None && IsItemSelected(index);
        }

        CurrentRow = current >= 0 ? _rows.Find(current) : null;
        UpdateActions();
        _box?.OnRowsFound();
    }

    /// <summary>Finds which rows show their actions, when there are some.</summary>
    private protected abstract void UpdateActions();

    /// <summary>Gets whether a row has a menu, with actions of the row or of the app.</summary>
    internal abstract bool HasMenuFor(ItemRow row);

    /// <summary>Finds the row whose menu somebody wants to see, and makes it the current one.</summary>
    /// <param name="source">What was pressed, or what has the keyboard.</param>
    /// <param name="isPressed">Whether it was pressed. Then the menu is about the row there, and with a key about the current one.</param>
    /// <returns>The row, or <see langword="null"/> when there is none.</returns>
    internal ItemRow? FindRowForMenu(Visual? source, bool isPressed)
    {
        Sync();
        var index = FindRow(source)?.Bind.Index.Peek() ?? (isPressed ? -1 : Bind.CurrentIndex.Peek());
        if ((uint)index >= (uint)RowCount || !CanUse(index))
        {
            return null;
        }

        if (isPressed)
        {
            GoForMenu(index);
        }
        else
        {
            SetCurrent(index, Motion.None);
        }

        return _rows.FindCurrent(index);
    }

    /// <summary>Goes to the row whose menu opens. The menu is about what is selected, or about this row.</summary>
    private void GoForMenu(int index)
    {
        if (SelectsCells && IsMenuForCells(index))
        {
            return;
        }

        SetCurrent(index, motion: null);
        if (RowSelection != SelectionMode.None && !IsSelectedNow(index))
        {
            RangeStart = index;
            SelectOnly(index);
        }
    }

    /// <summary>Gets whether Tab goes to the controls in a visual of this list. It does in the current row, and in one that has the keyboard already.</summary>
    internal virtual bool TakesTab(ItemRow row) => row.Bind.Index.Peek() == Bind.CurrentIndex.Peek();

    /// <inheritdoc/>
    /// <remarks>A row that goes gives the keyboard to its list, and not to a control in the next row.</remarks>
    internal override bool KeepsFocus => true;

    internal bool SelectByTool(ItemRow row)
    {
        Sync();
        var index = row.Bind.Index.Peek();
        if (RowSelection == SelectionMode.None || (uint)index >= (uint)RowCount || !CanUse(index))
        {
            return false;
        }

        RangeStart = index;
        SetCurrent(index, Motion.None);
        SelectOnly(index);
        return true;
    }

    internal bool ActivateByTool(ItemRow row)
    {
        Sync();
        var index = row.Bind.Index.Peek();
        if ((uint)index >= (uint)RowCount || !CanUse(index))
        {
            return false;
        }

        SetCurrent(index, Motion.None);
        if (CreateActivation(index) is { } activation)
        {
            Activate(activation);
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        semantics.Role = Role.List;
        semantics.ItemCount = ItemCount;
        semantics.ActiveItem = CurrentRow;
        semantics.States |= IsArranging ? SemanticStates.Busy : 0;
        if (ItemCount > 0)
        {
            semantics.Actions |= SemanticActions.GoToItem;
        }
    }

    /// <inheritdoc/>
    protected internal override bool OnAction(in SemanticRequest request)
    {
        if (request.Action != SemanticActions.GoToItem)
        {
            return base.OnAction(request);
        }

        Sync();
        if (!int.TryParse(request.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var item) || item >= ItemCount)
        {
            return false;
        }

        SetCurrent(GetRow(item), Motion.None);
        return true;
    }

    /// <inheritdoc/>
    protected internal override TextInputRequest? GetTextInput() => _typed.GetRequest(this);

    /// <inheritdoc/>
    protected internal override void OnTextInput(in TextInputEvent e)
    {
        Sync();
        Go(_typed.OnText(e, this, Bind.CurrentIndex.Peek()), KeyModifiers.None);
    }

    /// <inheritdoc/>
    protected internal override void OnFocusGot()
    {
        _typed.Start(SystemWindow!);
        Sync();
        if (RowCount > 0 && SystemWindow!.IsFocusVisible)
        {
            // Who comes with the keyboard sees where the keys go: to the row where they were, or to the first one in view.
            var current = Bind.CurrentIndex.Peek();
            SetCurrent(current >= 0 ? current : FindUsable(Math.Max(0, _rows.FindIndex(ScrollPart.Bind.Offset.Peek().Y))), ControlMotions.Scroll);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (_box is { HasPointer: true })
        {
            // Another button, while the first one draws.
            e.IsHandled = true;
            return;
        }

        Sync();
        _click = null;
        var row = FindRow(e.Source);
        var index = row?.Bind.Index.Peek() ?? -1;
        if (e.Button != PointerButton.Right && row?.Strip?.IsSelfOrAround((Visual)e.Source!) == true)
        {
            // Beside a button of the row, or on one that is off. Nobody means the item there.
            e.IsHandled = true;
            return;
        }

        if (CanTurnGroups && e is { Button: PointerButton.Left, Modifiers: KeyModifiers.None } && IsHeader(index))
        {
            e.IsHandled = true;
            if (e.Kind == PointerKind.Touch)
            {
                // The finger can want to scroll.
                _waiting = row;
            }
            else
            {
                TurnGroup(index, isOpen: null);
            }

            return;
        }

        var canDraw = e.Button == PointerButton.Left && e.Kind != PointerKind.Touch && RowSelection == SelectionMode.Several;
        if (index < 0 || !CanUse(index))
        {
            if (canDraw && IsEmptyPlace(row, e))
            {
                e.IsHandled = true;
                (_box ??= CreateBox()).Press(e);
                if ((e.Modifiers & (KeyModifiers.Shift | PrimaryKey)) == 0)
                {
                    SelectNothing();
                }
            }

            return;
        }

        if (e.Button == PointerButton.Right)
        {
            GoForMenu(index);
            return;
        }

        if (e.Button == PointerButton.Middle && HasActivationApart)
        {
            e.IsHandled = true;
            _waiting = row;
            return;
        }

        if (e.Button != PointerButton.Left)
        {
            return;
        }

        e.IsHandled = true;
        if (e.Modifiers == PrimaryKey && RowSelection != SelectionMode.Several && HasActivationApart)
        {
            // Where only one item is selected, this has no other meaning.
            _waiting = row;
            return;
        }

        // Where somebody selects cells, the pointer draws a range of them.
        var isDraggable = !SelectsCells && RowDrag is { CanDrag: true };
        if (SelectsCells)
        {
            RowDrag?.Press(-1);
        }

        if (canDraw && e.ClickCount == 1 && (!isDraggable || (IsFreePart(row!, e) && !IsSelectedNow(index))))
        {
            // Nobody drags the item from here. What is selected already is dragged from everywhere.
            RowDrag?.Press(-1);
            isDraggable = false;
            (_box ??= CreateBox()).Press(e);
        }

        if (e.Kind == PointerKind.Touch || (e.ClickCount == 1 && (e.Modifiers & KeyModifiers.Shift) == 0 && isDraggable && WouldTakeOut(index, (e.Modifiers & PrimaryKey) != 0)))
        {
            _waiting = row;
            return;
        }

        Press(row!, index, e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerMoved(ref PointerEvent e)
    {
        if (_box is { IsPressed: true } box)
        {
            e.IsHandled = true;
            if (e.IsDragging)
            {
                box.MoveTo(e.PositionInWindow);
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (_box is { IsPressed: true } box && e.Button == PointerButton.Left)
        {
            e.IsHandled = box.HasPointer;
            _click = box.IsDrawn ? null : _click;
            box.Finish();
        }

        var row = _waiting;
        _waiting = null;
        RowDrag?.Press(-1);
        if (row is null || e.Button is not (PointerButton.Left or PointerButton.Middle) || !e.IsInside || e.IsDragging)
        {
            return;
        }

        Sync();
        if (row.Bind.Index.Peek() is >= 0 and var index)
        {
            e.IsHandled = true;
            if (IsHeader(index))
            {
                TurnGroup(index, isOpen: null);
            }
            else if (e.Button == PointerButton.Middle || (e.Modifiers == PrimaryKey && RowSelection != SelectionMode.Several && HasActivationApart))
            {
                // What is open stays as it is, and so does the selection.
                ActivateApart(index);
            }
            else
            {
                Press(row, index, e);
                _ = Click();
            }
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerClicked(ref PointerEvent e)
    {
        // The pointer can have gone to another row. When it has not, the app can have given the row another item, or none.
        if (!e.IsHandled && (!e.IsDragging || ReferenceEquals(FindRow(e.Source), _clickRow)))
        {
            e.IsHandled = Click();
        }

        _click = null;
    }

    /// <summary>Uses the item that was pressed, where one click is enough.</summary>
    private bool Click()
    {
        if (_click is not { } activation)
        {
            return false;
        }

        _click = null;
        Activate(activation);
        return true;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        (_waiting, _click) = (null, null);
        RowDrag?.Press(-1);
        _box?.End();
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (e.Key == Key.Escape && _box is { IsDrawn: true } box)
        {
            e.IsHandled = true;
            box.Cancel();
            return;
        }

        Sync();
        var (current, modifiers) = (Bind.CurrentIndex.Peek(), e.Modifiers);
        if (e.Key is Key.Left or Key.Right or Key.Home or Key.End && SystemWindow?.FocusedVisual is { } focused && CurrentRow?.Strip?.IsSelfOrAround(focused) == true)
        {
            // These go from one button of the row to the next one.
            return;
        }

        if (modifiers == KeyModifiers.Alt && GetMoveStep(e.Key) is not 0 and var step && IsFocused && current >= 0 && RowDrag?.Move(step) == true)
        {
            e.IsHandled = true;
            return;
        }

        if ((modifiers & ~(KeyModifiers.Shift | PrimaryKey)) == 0 && FindWithKey(current, e.Key) is >= 0 and var next)
        {
            e.IsHandled = true;
            if (!IsFocused)
            {
                // The key comes from a control in a row. An edit ends there, and the app can change the items because of it.
                Focus();
                Sync();
                next = FindWithKey(Bind.CurrentIndex.Peek(), e.Key);
            }

            Go(next, modifiers);
            return;
        }

        if (IsFocused && CanTurnGroups && IsHeader(current) && OnHeaderKey(ref e, current))
        {
            return;
        }

        if (!IsFocused)
        {
            // A control in a row leaves only the ways to other rows to the list. A letter that it writes finds no item.
            return;
        }

        switch (e.Key)
        {
            case Key.A when modifiers == PrimaryKey && RowSelection == SelectionMode.Several:
                e.IsHandled = true;
                SelectAll();
                break;
            case Key.Enter when modifiers == KeyModifiers.None && current >= 0 && HasActivation:
                e.IsHandled = true;
                if (!e.IsRepeat && CreateActivation(current) is { } activation)
                {
                    Activate(activation);
                }

                break;
            case Key.Enter when modifiers == PrimaryKey && current >= 0 && HasActivationApart:
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    ActivateApart(current);
                }

                break;
            case Key.Space when !_typed.IsTyping(e.Time) && current >= 0 && TakesSpace && (modifiers & ~(KeyModifiers.Shift | PrimaryKey)) == 0:
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    PressSpace(current, modifiers);
                }

                break;
            case Key.Tab or Key.Escape or Key.Enter or Key.Menu:
                break;
            default:
                if (TypeToFind.CanWrite(modifiers, SystemWindow!) && e.Key is not (>= Key.F1 and <= Key.F24))
                {
                    Go(_typed.OnKey(ref e, SystemWindow!, this, current), KeyModifiers.None);
                }

                break;
        }
    }

    /// <summary>Handles a key while the header of a group is the current row.</summary>
    /// <returns>Whether it was for the header.</returns>
    private protected bool OnHeaderKey(ref KeyEvent e, int header)
    {
        if (e.Modifiers != KeyModifiers.None)
        {
            return false;
        }

        switch (e.Key)
        {
            case Key.Enter when HasActivation: // Otherwise it belongs to what is around the list, as at a row with an item.
            case Key.Space when !_typed.IsTyping(e.Time):
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    TurnGroup(header, isOpen: null);
                }

                return true;
            case Key.Left or Key.Right when ArrowsTurnGroups:
                e.IsHandled = true;
                var isOpen = (e.Key == Key.Right) != IsRightToLeft;
                if (!TurnGroup(header, isOpen) && isOpen)
                {
                    // It is open already, so the key goes into it.
                    Go(header + 1, KeyModifiers.None);
                }

                return true;
            default:
                return false;
        }
    }

    /// <summary>Gets whether somebody is writing a text that finds an item. Then a space belongs to it.</summary>
    private protected bool IsTyping(TimeSpan time) => _typed.IsTyping(time);

    /// <summary>Gets whether Enter does something here. Otherwise it belongs to what is around the list, such as the main button of a dialog.</summary>
    private protected abstract bool HasActivation { get; }

    internal KeyModifiers PrimaryKey => GetPrimaryKey(this);

    /// <summary>Gets the key with which a click selects something beside the rest: Ctrl, or Command on a Mac.</summary>
    internal static KeyModifiers GetPrimaryKey(Visual visual) => visual.SystemWindow?.Application?.KeyboardStyle == KeyboardStyle.Mac ? KeyModifiers.System : KeyModifiers.Control;

    /// <summary>Brings the indices up to date before somebody uses them. A change of the items can wait for the next frame.</summary>
    private protected void Sync()
    {
        using var untracked = Run.Untracked();
        SyncItems();
    }

    /// <summary>Gets whether a press on a row would take it, or others, out of the selection.</summary>
    private bool WouldTakeOut(int index, bool toggles) => RowSelection != SelectionMode.None && IsSelectedNow(index) && (toggles || HasSeveralSelected);

    private bool IsSelectedNow(int index)
    {
        using var untracked = Run.Untracked();
        return IsItemSelected(index);
    }

    /// <summary>Finds the row in which something was pressed.</summary>
    /// <returns>The index of the row, or -1 when nobody can use it.</returns>
    internal int FindPressed(Visual? pressed)
    {
        Sync();
        return FindRow(pressed) is { } row && row.Bind.Index.Peek() is >= 0 and var index && CanUse(index) && !row.HasOwnPress(pressed!) ? index : -1;
    }

    /// <summary>Finds the row around a visual.</summary>
    private protected ItemRow? FindRow(Visual? visual)
    {
        for (; visual is not null && !ReferenceEquals(visual, this); visual = visual.PlaceParent)
        {
            if (visual is ItemRow row && ReferenceEquals(row.Owner, this))
            {
                return row;
            }
        }

        return null;
    }

    /// <summary>Gets how many places a key moves an item with Alt, or 0.</summary>
    private protected virtual int GetMoveStep(Key key) => key switch
    {
        Key.Up => -1,
        Key.Down => 1,
        _ => 0,
    };

    /// <summary>Finds the item to which a key goes, or -1 when it is no key for the list.</summary>
    private protected virtual int FindWithKey(int current, Key key)
    {
        // A page is as long as the rows at this place are high. One of them stays in view.
        var page = 1;
        if (key is Key.PageDown or Key.PageUp && RowCount > 0)
        {
            var (from, viewport) = (Math.Max(current, 0), ScrollPart.Bind.Viewport.Peek().Height);
            var (top, height) = _rows.GetPlace(from);
            page = Math.Abs(_rows.FindIndex(key == Key.PageDown ? top + viewport - height : top + height - viewport) - from);
        }

        return ItemWay.Find(this, current, key, page);
    }

    /// <summary>Goes through the rows with a key that somebody else has got.</summary>
    private protected void GoWithKey(Key key)
    {
        Sync();
        Go(FindWithKey(Bind.CurrentIndex.Peek(), key), KeyModifiers.None);
    }

    private int FindUsable(int index)
    {
        if (index < 0)
        {
            return -1;
        }

        var found = ItemWay.Find(this, index, 1);
        return found >= 0 ? found : ItemWay.Find(this, index, -1);
    }

    /// <summary>Gets how often somebody has gone to an item with a key or a press.</summary>
    private protected int Ways => _ways;

    /// <summary>Goes to an item with a key.</summary>
    private protected void Go(int index, KeyModifiers modifiers)
    {
        if (index < 0)
        {
            return;
        }

        _ways++;
        var from = _rangeStart >= 0 ? _rangeStart : Bind.CurrentIndex.Peek();
        SetCurrent(index, ControlMotions.Scroll, keepsCells: true);
        if (SelectsCells)
        {
            SelectCellsTo(from, index, modifiers);
        }
        else if (RowSelection == SelectionMode.Several && (modifiers & KeyModifiers.Shift) != 0)
        {
            RangeStart = from >= 0 ? from : index;
            SelectRange(_rangeStart, index, keepsOthers: (modifiers & PrimaryKey) != 0);
        }
        else if (RowSelection != SelectionMode.None && (modifiers & PrimaryKey) == 0)
        {
            RangeStart = index;
            SelectOnly(index);
        }
    }

    /// <summary>Gets whether the menu that opens is about the selected cells. Otherwise it is about the cell that was pressed, which is the current one then.</summary>
    /// <param name="index">The row that was pressed.</param>
    private protected virtual bool IsMenuForCells(int index) => false;

    /// <summary>Called when a drag has begun: its end is no click on an item.</summary>
    private protected void ForgetClick() => _click = null;

    private void SelectCellsTo(int from, int index, KeyModifiers modifiers)
    {
        var extends = (modifiers & KeyModifiers.Shift) != 0;
        RangeStart = extends && from >= 0 ? from : index;
        OnWentWithCells(extends);
    }

    /// <summary>Called when somebody has pressed a row, after it was selected.</summary>
    /// <param name="row">The row. The app can have changed the items meanwhile.</param>
    /// <param name="e">The press.</param>
    /// <returns>Whether the press was for something in the row, so that a double click does not use the item.</returns>
    private protected virtual bool OnRowPressed(ItemRow row, in PointerEvent e) => false;

    private void Press(ItemRow row, int index, in PointerEvent e)
    {
        _ways++;
        var (modifiers, clicks) = (e.Modifiers, e.ClickCount);
        var from = _rangeStart >= 0 ? _rangeStart : Bind.CurrentIndex.Peek();

        // The app can change the items when it hears of the selection, and the user means the one that was pressed.
        var activation = modifiers == KeyModifiers.None && clicks == (ActivatesOnClick ? 1 : 2) ? CreateActivation(index) : null;
        if (ActivatesOnClick)
        {
            (_click, _clickRow, activation) = (activation, row, null);
        }

        SetCurrent(index, ControlMotions.Scroll, keepsCells: true);
        var isPrimary = (modifiers & PrimaryKey) != 0;
        if (SelectsCells)
        {
            SelectCellsTo(from, index, modifiers);
        }
        else if (RowSelection == SelectionMode.Several && (modifiers & KeyModifiers.Shift) != 0)
        {
            RangeStart = from >= 0 ? from : index;
            SelectRange(_rangeStart, index, isPrimary);
        }
        else if (RowSelection != SelectionMode.None)
        {
            Choose(index, isPrimary);
        }

        if (OnRowPressed(row, e))
        {
            RowDrag?.Press(-1);
            _box?.End();
            _click = null;
        }
        else if (activation is not null)
        {
            Activate(activation);
        }
    }

    /// <summary>Selects an item alone, or adds it to the others and takes it out again.</summary>
    private void Choose(int index, bool toggles)
    {
        RangeStart = index;
        if (toggles && (RowSelection == SelectionMode.Several || IsSelectedNow(index)))
        {
            Toggle(index);
        }
        else
        {
            SelectOnly(index);
        }
    }

    /// <summary>Gets whether Space does something with the current item.</summary>
    private protected virtual bool TakesSpace => RowSelection != SelectionMode.None;

    /// <summary>Does what Space does with an item.</summary>
    private protected virtual void PressSpace(int index, KeyModifiers modifiers)
    {
        if (RowSelection == SelectionMode.Several && (modifiers & KeyModifiers.Shift) != 0)
        {
            RangeStart = _rangeStart >= 0 ? _rangeStart : index;
            SelectRange(_rangeStart, index, keepsOthers: true);
            return;
        }

        Choose(index, toggles: RowSelection == SelectionMode.Several || (modifiers & PrimaryKey) != 0);
    }

    /// <summary>Makes an item the current one.</summary>
    /// <param name="index">The index.</param>
    /// <param name="motion">How the list scrolls to it, or <see langword="null"/> when it stays where it is.</param>
    /// <param name="keepsCells">Whether selected cells stay so, because the caller says what is selected then.</param>
    private protected void SetCurrent(int index, Motion? motion, bool keepsCells = false)
    {
        if (Bind.CurrentIndex.Peek() != index)
        {
            CurrentIndex = index;
            OnCurrentChanged();
            if (SelectsCells && !keepsCells)
            {
                RangeStart = index;
                OnWentWithCells(extends: false);
            }
        }

        if (index >= 0 && motion is { } way)
        {
            _rows.GoTo(index, way);
            OnWentTo(index);
        }
    }
}
