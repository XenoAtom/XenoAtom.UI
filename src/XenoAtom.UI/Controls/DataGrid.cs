// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Buffers;
using System.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Inspection;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>Items in rows, with a column for each of their values. The user sorts and filters them, and changes the columns.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <example>
/// <code>
/// new DataGrid&lt;Service, string&gt;(services, static s => s.Name)
/// {
///     Name = "Services",
///     Columns =
///     {
///         new TextColumn&lt;Service&gt;("Name", static s => s.Name) { Width = Track.Share(1) },
///         new LampColumn&lt;Service&gt;("State", static s => s.Lamp, static s => s.State),
///         new NumberColumn&lt;Service, double&gt;("Memory", static s => s.Memory) { Format = "0.0", Unit = "MiB" },
///     },
/// };
/// </code>
/// </example>
/// <remarks>
/// <para>It is a list like <see cref="ListView{T, TKey}"/>: it has rows only for what can be seen, and selects, filters and groups the same way.</para>
/// <para>
/// The grid draws its cells itself, so many rows with many columns stay fast. Only a <see cref="VisualColumn{T}"/> and the cell in which somebody writes have visuals.
/// </para>
/// <para>
/// With a constructor that takes what is in an item, the grid is a tree with columns: one of them has the arrows, see <see cref="TreeColumn"/>. Each level is sorted by itself, so what is in an
/// item stays with it. The filters of the columns keep the items around what they find. There are no groups.
/// </para>
/// </remarks>
public sealed partial class DataGrid<T, TKey> : ItemsView<T, TKey>, IDataGrid, ITree, ITreeControl<T, TKey>, ICellTexts
    where TKey : notnull
{
    private readonly GridColumns<T> _columns;

    // Only when the items can have others in them.
    private readonly ITreePart<TKey>? _tree;

    // The cell in which somebody writes.
    private CellEdit? _edit;
    private EventHandler<RoutedEventArgs>? _onEditorFinished;

    // The order of the items for which the columns have their places.
    private int _order = -1;

    /// <summary>Initializes a new instance of the <see cref="DataGrid{T, TKey}"/> class.</summary>
    /// <param name="items">The items.</param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DataGrid(BindableList<T> items, Func<T, TKey> getKey) : this(new ListItems<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DataGrid{T, TKey}"/> class for items that are loaded when somebody looks at them.</summary>
    /// <param name="items">
    /// The items. The grid cannot sort and filter what is not here, so the function of the <see cref="PagedItems{T}"/> reads the <see cref="Sorts"/> and the <see cref="DataGridColumn.Filter"/>
    /// of the columns, and asks for the items in this order.
    /// </param>
    /// <param name="getKey">Gets what is different for each item, such as its name or its number.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DataGrid(PagedItems<T> items, Func<T, TKey> getKey) : this(new PagedSource<T>(items ?? throw new ArgumentNullException(nameof(items))), getKey)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DataGrid{T, TKey}"/> class for items that have others in them, such as the folders of a disk. One column has the arrows that open them.</summary>
    /// <param name="items">The items that are in no other one.</param>
    /// <param name="getKey">Gets what is different for each item of the tree. A number is better than a path, which another name of a folder changes for all in it.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DataGrid(BindableList<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren)
        : this(new TreeSource<T, TKey>(items ?? throw new ArgumentNullException(nameof(items)), getChildren ?? throw new ArgumentNullException(nameof(getChildren))), getKey)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="DataGrid{T, TKey}"/> class for items that have others in them, and are read page by page.</summary>
    /// <param name="items">The items that are in no other one. Their function reads the <see cref="Sorts"/> and the filters of the columns, as in a grid without a tree.</param>
    /// <param name="getKey">Gets what is different for each item of the tree. A number is better than a path, which another name of a folder changes for all in it.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DataGrid(PagedItems<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren)
        : this(new TreeSource<T, TKey>(items ?? throw new ArgumentNullException(nameof(items)), getChildren ?? throw new ArgumentNullException(nameof(getChildren))), getKey)
    {
    }

    private DataGrid(TreeSource<T, TKey> tree, Func<T, TKey> getKey) : this((ItemsSource<T>)tree, getKey)
    {
        _tree = new TreePart(this, tree);
        _columns.Totals = new ColumnTotals<T>(Columns, found =>
        {
            var control = (ITreeControl<T, TKey>)this;
            tree.Visit(control.Search, control.LevelQuery.Filter, found);
        });
    }

    private DataGrid(ItemsSource<T> source, Func<T, TKey> getKey) : base(source, getKey)
    {
        _columns = new GridColumns<T>(this);
        ScrollPart.Directions = ScrollDirections.Both;
        ScrollPart.GetWidthAcross = width => BesideColumns is var around ? _columns.GetTotal(Math.Max(0, width - around)) + around : 0;
        HeaderPart = new DataGridHeader(this, _columns);
        AddChild(HeaderPart);
        _columns.Totals = new ColumnTotals<T>(this, Columns, () => (Query.Filter, Refreshes), () => (source as ListItems<T>)?.Items
            ?? throw new InvalidOperationException($"{this} loads its items when somebody looks at them, so it has no total of all. Use {nameof(DataGridColumn.Footer)} for what the server says."));
        FooterPart = new DataGridFooter(this, _columns).IsVisible(() => ShowsFooter);
        AddChild(FooterPart);
    }

    /// <summary>Gets the room at both sides of the columns, in the whole pixels that the rows and the titles leave free.</summary>
    private double BesideColumns => Visual.Round(Rows.Padding, SystemWindow?.Scale ?? 1).Size.Width;

    /// <summary>Gets the columns, in their order. The user changes this order.</summary>
    public BindableList<DataGridColumn<T>> Columns => _columns.Items;

    /// <summary>
    /// Gets the columns by which the items are sorted, the most important one first. A click on a title changes it, and the app can do so too. Without one the items have the order of
    /// <see cref="ItemsView{T, TKey}.ItemOrder"/>.
    /// </summary>
    public BindableList<DataGridSort> Sorts => _columns.Sorts;

    /// <summary>
    /// Gets or sets how many of the first columns stay while the others are scrolled to the side. When there is no room for others beside them, all are scrolled. A negative number is as 0.
    /// </summary>
    [Bindable]
    public partial int FrozenColumns { get; set; }

    /// <summary>
    /// Gets or sets how many of the last columns stay at the end while the others are scrolled to the side, such as one with a sum. When there is no room for others beside them and the
    /// <see cref="FrozenColumns"/>, these are scrolled first. A negative number is as 0.
    /// </summary>
    [Bindable]
    public partial int FrozenColumnsAtEnd { get; set; }

    /// <summary>Gets or sets whether there is a field below each title in which the user filters the column.</summary>
    [Bindable]
    public partial bool ShowsFilters { get; set; }

    /// <summary>Gets or sets whether there is a row below all others with the <see cref="DataGridColumn.Footer"/> or the <see cref="NumberColumn{T, TValue}.Summary"/> of each column.</summary>
    [Bindable]
    public partial bool ShowsFooter { get; set; }

    /// <summary>
    /// Gets or sets whether the grid puts its items into the order of <see cref="Sorts"/>. With <see langword="false"/> the app does it, for example on another thread because there are very many:
    /// it reads <see cref="Sorts"/>, and changes the order in its <see cref="BindableList{T}"/>. The titles show the sorts in both cases.
    /// </summary>
    [Bindable]
    public partial bool SortsItems { get; set; } = true;

    /// <summary>
    /// Gets or sets whether Enter and a double click on a cell let somebody write in it. With <see langword="false"/> they are for the item, as in a column that nobody can write in, and only F2 and
    /// <see cref="BeginEdit"/> open the cell.
    /// </summary>
    [Bindable]
    public partial bool EditsWithEnter { get; set; } = true;

    /// <summary>Gets or sets the column to which the keys have gone, or <see langword="null"/>. Left and Right change it, and a press on a cell.</summary>
    [Bindable]
    public partial DataGridColumn? CurrentColumn { get; set; }

    /// <summary>Gets or sets which items of a tree are open, by their keys. See <see cref="TreeView{T, TKey}.Expanded"/>. Without a tree it does nothing.</summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ItemSelection<TKey> Expanded { get; set; } = new();

    /// <summary>Gets or sets the column with the arrows of a tree, or <see langword="null"/> for the first one. When it has no place, it is the first one too. Without a tree it does nothing.</summary>
    [Bindable]
    public partial DataGridColumn? TreeColumn { get; set; }

    /// <summary>Gets or sets what the <see cref="ItemsView{T, TKey}.ItemFilter"/> does in a tree. The filters of the columns are always a search. Without a tree it does nothing.</summary>
    [Bindable]
    public partial TreeFilterMode FilterMode { get; set; }

    /// <summary>
    /// Gets or sets what gets the ground of a row, such as <see cref="ThemeColor.FaultSoft"/> for an item that needs somebody, or <see langword="null"/> for all without one. For a row with the usual
    /// ground it returns <see langword="null"/>. A cell can have another one, see <see cref="CellWriter.Fill"/>. Not everybody sees colors, so a text or an icon says it too.
    /// </summary>
    [Bindable]
    public partial Func<T, ThemeColor?>? RowFill { get; set; }

    /// <summary>Gets whether somebody writes in a cell.</summary>
    [Bindable]
    public partial bool IsEditing { get; private set; }

    GridColumns IDataGrid.Columns => _columns;

    bool IDataGrid.IsTree => _tree is not null;

    int ITree.DeepestLevel => _tree?.DeepestLevel ?? 0;

    ItemsQuery<T> ITreeControl<T, TKey>.LevelQuery
    {
        get
        {
            var query = base.Query;
            return query with { Filter = FilterMode == TreeFilterMode.Levels ? query.Filter : null, Order = (SortsItems ? _columns.Order : null) ?? query.Order };
        }
    }

    Func<T, bool>? ITreeControl<T, TKey>.Search => Join(FilterMode == TreeFilterMode.Levels ? null : ItemFilter, _columns.Filter);

    /// <inheritdoc/>
    private protected override ItemsQuery<T> Query
    {
        get
        {
            if (_tree is not null)
            {
                // It filters and sorts each level itself.
                return default;
            }

            var query = base.Query;
            if (IsPaged)
            {
                return query;
            }

            var order = SortsItems ? _columns.Order : null;
            return query with { Filter = Join(query.Filter, _columns.Filter), Order = order ?? query.Order, CreateKeys = order is null ? null : _columns.KeyMaker };
        }
    }

    // Two filters in one, which has to be the same as long as they are.
    private (Func<T, bool> Own, Func<T, bool> OfColumns, Func<T, bool> Both)? _joined;

    private Func<T, bool>? Join(Func<T, bool>? own, Func<T, bool>? ofColumns)
    {
        if (own is null || ofColumns is null)
        {
            return own ?? ofColumns;
        }

        if (_joined is not { } last || last.Own != own || last.OfColumns != ofColumns)
        {
            _joined = last = (own, ofColumns, Create(own, ofColumns));
        }

        return last.Both;

        // Apart, because the object for the two is made at the begin of the method that has the function.
        static Func<T, bool> Create(Func<T, bool> own, Func<T, bool> ofColumns) => item => own(item) && ofColumns(item);
    }

    /// <summary>Lets somebody write in the cell of the current item and the <see cref="CurrentColumn"/>. In a column that nobody can write in, the first one that can is taken.</summary>
    /// <returns>
    /// Whether somebody can write there now. When they do so already, nothing changes. What they write in another cell goes to the app first, and when it is not valid, they stay there.
    /// </returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool BeginEdit()
    {
        VerifyAccess();
        Sync();
        if (!TryPeekCurrent(out var item))
        {
            return false;
        }

        var places = _columns.Bind.Places.Peek();
        var column = _columns.PeekCurrent() is DataGridColumn<T> current && current.CanEdit(item) ? current : null;
        for (var i = 0; column is null && i < places?.Items.Length; i++)
        {
            column = places.Items[i].Column is DataGridColumn<T> first && first.CanEdit(item) ? first : null;
        }

        return column is not null && Begin(column);
    }

    /// <summary>Ends what somebody writes in a cell.</summary>
    /// <param name="keeps">Whether the app gets the value. One that is not valid does not go to it.</param>
    /// <returns>Whether the edit has ended. It goes on when the value should be kept and is not valid.</returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool EndEdit(bool keeps)
    {
        VerifyAccess();
        if (_edit is not { } edit)
        {
            return true;
        }

        if (keeps && !edit.IsValid)
        {
            return false;
        }

        End(edit, keeps, takesKeyboard: true);
        return true;
    }

    /// <summary>Makes a column as wide as its title and the cells in view need, like a double click on its edge. What is not in view is not measured, because there can be millions of items.</summary>
    /// <param name="column">The column. Its <see cref="DataGridColumn.Width"/> is <see cref="Track.Auto"/> after this, with the limits that it had.</param>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The column is not one of this grid.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the width is bound to a value that cannot be written.</exception>
    public void Fit(DataGridColumn column)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(column);
        if (_columns.IndexOf(column) < 0)
        {
            throw new ArgumentException($"{column} is not a column of {this}.", nameof(column));
        }

        _columns.Fit(column);
    }

    /// <summary>Opens all items of a tree down to a level that are here. What is on its way, or comes later, stays closed.</summary>
    /// <param name="level">How many levels can be seen then below the items that are in no other one. With 0 nothing changes. To open everything, also what comes later, use <see cref="ItemSelection{TKey}.SetAll"/> of <see cref="Expanded"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the grid is no tree.</exception>
    public void ExpandTo(int level) => GetTree().ExpandTo(level);

    /// <summary>Opens one item of a tree after the other and goes to the last one, which is selected then. It waits for what has to be read on the way.</summary>
    /// <param name="path">The keys of the items: first one that is in no other one, and each next one in the one before.</param>
    /// <param name="cancellationToken">Ends the waiting. What is open then stays open.</param>
    /// <returns>Whether the last one was found. See <see cref="TreeView{T, TKey}.RevealAsync"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the grid is no tree.</exception>
    /// <exception cref="OperationCanceledException">Somebody has ended it with the <paramref name="cancellationToken"/>.</exception>
    public Task<bool> RevealAsync(IReadOnlyList<TKey> path, CancellationToken cancellationToken = default) => GetTree().RevealAsync(path, cancellationToken);

    /// <summary>Does the same as <see cref="RevealAsync"/>, for items whose places are known. So it finds them also in <see cref="PagedItems{T}"/>, and loads only their pages.</summary>
    /// <param name="path">The items: first one that is in no other one, and each next one in the one before.</param>
    /// <param name="cancellationToken">Ends the waiting. What is open then stays open.</param>
    /// <returns>Whether the last one was found. See <see cref="TreeView{T, TKey}.RevealAtAsync"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread, or the grid is no tree.</exception>
    /// <exception cref="OperationCanceledException">Somebody has ended it with the <paramref name="cancellationToken"/>.</exception>
    public Task<bool> RevealAtAsync(IReadOnlyList<TreeStep<TKey>> path, CancellationToken cancellationToken = default) => GetTree().RevealAtAsync(path, cancellationToken);

    private ITreePart<TKey> GetTree() => _tree ?? throw new InvalidOperationException($"{this} is no tree. Its constructor did not get what is in an item.");

    bool ITree.Open(ItemRow row, bool isOpen) => _tree?.Open(row, isOpen) == true;

    void ITree.TryAgain(TreeWaitingRow row) => _tree?.TryAgain(row);

    void ITree.OnFocusLeft(ItemRow row, Visual? next)
    {
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{T, bool})"/>
    public DataGrid<T, TKey> Filter(Func<T, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{Func{T, bool}})"/>
    public DataGrid<T, TKey> Filter(Func<Func<T, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<T, bool>?>(filter));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Comparison{T})"/>
    public DataGrid<T, TKey> Order(Comparison<T> order)
    {
        ItemOrder = order;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Func{Comparison{T}})"/>
    public DataGrid<T, TKey> Order(Func<Comparison<T>?> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Bind.ItemOrder.BindTo(new Computed<Comparison<T>?>(order));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.GroupBy(Func{T, string})"/>
    public DataGrid<T, TKey> GroupBy(Func<T, string> group)
    {
        ItemGroup = group;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.GroupBy(Func{Func{T, string}})"/>
    public DataGrid<T, TKey> GroupBy(Func<Func<T, string>?> group)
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
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Grid;
    }

    /// <summary>Lets the user drag rows: all selected ones when the pressed row is one of them, and otherwise this one.</summary>
    /// <param name="create">Gets the items in their order when a drag begins, and returns what is dragged, or <see langword="null"/> for nothing.</param>
    /// <returns>The grid.</returns>
    /// <remarks>With <see cref="PagedItems{T}"/> no drag begins while a selected item is not here, because the app would not hear of it.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">There is such a function already.</exception>
    public DataGrid<T, TKey> DragItems(Func<IReadOnlyList<T>, DragData?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Drags.SetSource(create);
        return this;
    }

    /// <summary>Lets the user drop something on a row.</summary>
    /// <typeparam name="TData">What a row takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="over">Called for each move over the row of an item. It sets <see cref="DropEvent.Effect"/> to <see cref="DropEffect.None"/> where the item takes nothing. The data is <see langword="null"/> as long as nobody knows it.</param>
    /// <param name="drop">Called when it was dropped on the row of an item.</param>
    /// <returns>The grid.</returns>
    /// <remarks>What no row takes goes to the <c>Drop</c> of the grid.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public DataGrid<T, TKey> DropOnItems<TData>(Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(over, drop);
        return this;
    }

    /// <summary>Lets the user drop something between two rows.</summary>
    /// <typeparam name="TData">What the grid takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="drop">Called when it was dropped, with the index at which it belongs into the <see cref="BindableList{T}"/>.</param>
    /// <returns>The grid.</returns>
    /// <remarks>While the grid filters, sorts or groups its items, or loads them later, a place between two rows says nothing, and it takes nothing there.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="drop"/> is <see langword="null"/>.</exception>
    public DataGrid<T, TKey> DropBetweenItems<TData>(Action<DropEvent, int, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(drop);
        return this;
    }

    /// <inheritdoc cref="TreeView{T, TKey}.DropInTree"/>
    /// <returns>The grid.</returns>
    /// <exception cref="InvalidOperationException">The grid is no tree.</exception>
    public DataGrid<T, TKey> DropInTree<TData>(Action<DropEvent, TreePlace<T>, TData?> over, Action<DropEvent, TreePlace<T>, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(((TreePart)GetTree()).Items, over, drop);
        return this;
    }

    /// <summary>
    /// Lets the user move the rows to another place, with the pointer, and with Alt and the arrows. The grid moves the items in the <see cref="BindableList{T}"/> of the app. In a tree they also go into other
    /// items, with all that is in them.
    /// </summary>
    /// <returns>The grid.</returns>
    /// <remarks>It is not possible while the grid filters, sorts or groups its items, or loads them later, and not with the pointer while somebody selects cells.</remarks>
    public DataGrid<T, TKey> CanMoveItems() => CanMoveItems(static () => true);

    /// <summary>Lets the user move the rows to another place while a function says so. See <see cref="CanMoveItems()"/>.</summary>
    /// <param name="canMove">Called when the user begins, and for each move.</param>
    /// <returns>The grid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="canMove"/> is <see langword="null"/>.</exception>
    public DataGrid<T, TKey> CanMoveItems(Func<bool> canMove)
    {
        ArgumentNullException.ThrowIfNull(canMove);
        if (_tree is not null)
        {
            _tree.LetMove(canMove);
        }
        else
        {
            Drags.SetMove(canMove);
        }

        return this;
    }

    /// <summary>Lets the user move the items of a tree to those places that a function allows. See <see cref="CanMoveItems()"/>.</summary>
    /// <param name="canMove">Called for each move of the pointer, with an item and the place to which it would go. The grid never moves an item into itself.</param>
    /// <returns>The grid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="canMove"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The grid is no tree.</exception>
    public DataGrid<T, TKey> CanMoveItems(Func<T, TreePlace<T>, bool> canMove)
    {
        ArgumentNullException.ThrowIfNull(canMove);
        Drags.SetMove(((TreePart)GetTree()).Items, canMove);
        return this;
    }

    /// <inheritdoc/>
    RectF64 ITreeControl<T, TKey>.GetTreePlace(in RectF64 row)
    {
        using var untracked = Run.Untracked();
        if (_columns.TreeColumn is not { } column || _columns.Places is not { } places)
        {
            return row;
        }

        var index = places.IndexOf(column);
        var seen = ScrollPart.Scroller?.GetOffsetOnWay().X ?? ScrollPart.Offset.X;
        var (_, left, width) = places.Items[index];
        left += places.GetPart(index) switch
        {
            ColumnPart.Start => 0,
            ColumnPart.Scrolled => -seen,
            _ => places.EndLeft - places.ScrolledRight,
        };
        return RectF64.FromSize(IsRightToLeft ? row.Right - left - width : row.Left + left, row.Top, width, row.Height);
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item) => new DataGridRow(this, this, (row, part) => new DataGridCells<T>(row, _columns, part, item), () => GetRowText(item.Value));

    /// <inheritdoc/>
    private protected override string? GetDefaultText(T item)
    {
        foreach (var column in Columns)
        {
            if (column is TextColumn<T> { IsVisible: true })
            {
                return column.GetText(item);
            }
        }

        return base.GetDefaultText(item);
    }

    /// <inheritdoc/>
    private protected override void OnRowsFound(double seen)
    {
        _tree?.ShowPlaces();
        var room = ScrollPart.Viewport.Width - BesideColumns;
        var seenTop = ScrollPart.Scroller?.GetOffsetOnWay().Y ?? ScrollPart.Offset.Y;
        _columns.Update(Math.Max(0, room), ScrollPart.Offset, new PointF64(seen, seenTop), _order != OrderVersion);
        _order = OrderVersion;
        ((DataGridHeader)HeaderPart!).Update();
        if (ShowsFooter)
        {
            ((DataGridFooter)FooterPart!).Update();
        }

        foreach (var row in Rows.Rows)
        {
            (row as DataGridRow)?.UpdateParts();
        }

        ShowCells();

        if (_edit is { } edit && !edit.HasPlace)
        {
            // Its column has gone, or is among others now. The value goes to the app, and the app has no part in a frame.
            SystemWindow!.Application!.Loop.Post(static state => ((CellEdit)state!).EndWithoutColumn(), edit);
        }
    }

    private void EndWithoutColumn(CellEdit edit)
    {
        if (ReferenceEquals(edit, _edit) && !edit.HasPlace)
        {
            End(edit, edit.IsValid, takesKeyboard: edit.Cells.SystemWindow?.HasFocusPlaceIn(edit.Editor.Visual) == true);
        }
    }

    /// <inheritdoc/>
    string? IDataGrid.GetCurrentCellText(DataGridRow row)
        => _columns.Current is DataGridColumn<T> column && _columns.Places?.IndexOf(column) >= 0 && row.ScrolledPart is DataGridCells<T> cells
            ? $"{column.ShownTitle}: {column.GetText(cells.Item, UIStrings.Of(this))}{(column.GetDetail(cells.Item) is { Length: > 0 } detail ? $", {detail}" : "")}"
            : null;

    /// <inheritdoc/>
    ThemeColor? IDataGrid.GetRowFill(DataGridRow row) => RowFill is { } get && row.ScrolledPart is DataGridCells<T> cells ? get(cells.Item) : null;

    /// <inheritdoc/>
    void IDataGrid.OnFocusLeft(DataGridCells cells, Visual? next)
    {
        // A menu or a list that belongs to the editor can have the keyboard now.
        if (_edit is { } edit && ReferenceEquals(edit.Cells, cells) && !(next is not null && edit.Editor.Visual.IsSelfOrAround(next)))
        {
            End(edit, edit.IsValid, takesKeyboard: false);
        }
    }

    /// <inheritdoc/>
    private protected override bool IsFreePart(ItemRow row, in PointerEvent e) => row is DataGridRow cells && cells.IsFree(e);

    /// <inheritdoc/>
    private protected override bool OnRowPressed(ItemRow row, in PointerEvent e)
    {
        // The app can have taken the item out when it heard of the selection.
        Sync();
        if (row is not DataGridRow cells || row.Bind.Index.Peek() < 0 || cells.FindColumn(e) is not DataGridColumn<T> column)
        {
            return false;
        }

        _columns.Current = column;
        _columns.Show(column);
        if (SelectsCells)
        {
            PressCell(column, e);
        }

        if (e.Modifiers != KeyModifiers.None)
        {
            return false;
        }

        var item = ((DataGridCells<T>)cells.ScrolledPart).PeekItem();
        if (column.CanToggle(item))
        {
            _cellDrag?.End();
            Toggle(column, item, row.Bind.Index.Peek());
            return true;
        }

        if (e.ClickCount != 2 || row.Bind.Index.Peek() != Bind.CurrentIndex.Peek())
        {
            return false;
        }

        if (EditsWithEnter && column.CanEdit(item))
        {
            return Begin(column);
        }

        _tree?.Toggle(row);
        return false;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        _hint?.Close();
        if (_tree?.Press(ref e) != true)
        {
            _menuColumn = SelectsCells && e.Button == PointerButton.Right && FindCellsRow(e.Source) is { } row ? row.FindColumn(e) : null;
            base.OnPointerPressed(ref e);
            _menuColumn = null;
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        EndCellDrag(ref e);
        if (_tree?.Release(ref e) != true)
        {
            base.OnPointerReleased(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        _cellDrag?.End();
        _tree?.CancelPress();
        base.OnPointerCanceled();
    }

    /// <inheritdoc/>
    private protected override void SelectAll()
    {
        if (_tree?.SelectRows() != true)
        {
            base.SelectAll();
        }
    }

    /// <inheritdoc/>
    private protected override int FindSuccessor(int index) => _tree?.FindSuccessor(index) ?? base.FindSuccessor(index);

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        base.OnAttached();
        _tree?.Live(true);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        _cellDrag?.End();
        base.OnDetached();
        _tree?.Live(false);
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is DataGrid<T, TKey> grid && !Bind.Expanded.IsBound && !ReferenceEquals(Bind.Expanded.Peek(), grid.Bind.Expanded.Peek()))
        {
            Bind.Expanded.Peek().CopyFrom(grid.Bind.Expanded.Peek());
        }

        base.OnReloaded(old);
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        _hint?.Close();
        if (_edit is { } edit)
        {
            OnEditKey(ref e, edit);
        }
        else if (IsFocused)
        {
            _columns.OnKey();
            OnCellKey(ref e);
        }

        if (!e.IsHandled)
        {
            base.OnKeyDown(ref e);
        }
    }

    private void OnCellKey(ref KeyEvent e)
    {
        // The keys are for the items that are there now.
        Sync();
        if (CanTurnGroups && Bind.CurrentIndex.Peek() is var current && IsHeader(current) && OnHeaderKey(ref e, current))
        {
            return;
        }

        var (modifiers, column) = (e.Modifiers, (SelectsCells ? PeekActiveColumn() : _columns.PeekCurrent()) as DataGridColumn<T>);
        if ((_tree is not null && OnTreeKey(ref e, _tree, column)) || (SelectsCells && OnCellsKey(ref e)))
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right when modifiers == KeyModifiers.None:
                e.IsHandled = _columns.GoOn((e.Key == Key.Right) != IsRightToLeft ? 1 : -1);
                break;
            case Key.C when modifiers == PrimaryKey && RowDrag is not { HasData: true }:
                // With the data of the app Copy is for what is dragged, as Cut and Paste.
                e.IsHandled = true;
                CopyByKey();
                break;
            case Key.F2 when modifiers == KeyModifiers.None:
                e.IsHandled = BeginEdit();
                break;
            case Key.Enter when modifiers == KeyModifiers.None && EditsWithEnter && !e.IsRepeat && column is not null && TryPeekCurrent(out var edited) && column.CanEdit(edited):
                e.IsHandled = Begin(column);
                break;
            case Key.Space when modifiers == KeyModifiers.None && column is not null && TryPeekCurrent(out var item) && column.CanToggle(item):
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    Toggle(column, item, Bind.CurrentIndex.Peek());
                }

                break;
        }
    }

    /// <summary>Opens and closes items with the keys. In the other columns Left and Right only go to the next one.</summary>
    /// <returns>Whether nothing more is to do with the key.</returns>
    private bool OnTreeKey(ref KeyEvent e, ITreePart<TKey> tree, DataGridColumn<T>? column)
    {
        var current = Bind.CurrentIndex.Peek();
        if (e.Modifiers == KeyModifiers.Alt && e.Key is Key.Up or Key.Down)
        {
            return false;
        }

        if (current < 0 || (tree.OnKey(ref e, current, out var isBack) && e.IsHandled))
        {
            return e.IsHandled;
        }

        using var untracked = Run.Untracked();
        var treeColumn = _columns.TreeColumn;
        if (e.Key is not (Key.Left or Key.Right) || e.Modifiers != KeyModifiers.None || GetKind(current) != RowKind.Item || (column is not null && column != treeColumn))
        {
            return false;
        }

        if (tree.TryTurn(current, isOpen: !isBack) || (isBack && tree.GoToParent(current)))
        {
            e.IsHandled = true;
            return true;
        }

        // Nobody has been in a column yet: the keys have been for the one with the arrows.
        CurrentColumn = treeColumn;
        return false;
    }

    private void OnEditKey(ref KeyEvent e, CellEdit edit)
    {
        switch (e.Key)
        {
            case Key.Enter when e.Modifiers == KeyModifiers.None:
                e.IsHandled = true;
                _ = EndEdit(keeps: true);
                break;
            case Key.Escape when e.Modifiers == KeyModifiers.None:
                e.IsHandled = true;
                _ = EndEdit(keeps: false);
                break;
            case Key.Tab when e.Modifiers is KeyModifiers.None or KeyModifiers.Shift:
                e.IsHandled = true;
                EditNext(edit, e.Modifiers == KeyModifiers.Shift ? -1 : 1);
                break;
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End when !edit.IsValid:
                // It cannot leave the cell with something that nobody can take.
                e.IsHandled = true;
                break;
        }
    }

    private void OnEditorFinished(object? sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.Source, sender))
        {
            e.IsHandled = true;
            _ = EndEdit(keeps: true);
        }
    }

    /// <summary>Ends an edit, and goes on in the next cell of the same item.</summary>
    private void EditNext(CellEdit edit, int step)
    {
        // The app can change the items when it gets the value. The item can also have another key then, and still be at its place.
        var row = edit.Cells.Row!;
        FollowedRow = row.Bind.Index.Peek();
        var hasEnded = EndEdit(keeps: true);
        Sync();
        var index = row.Bind.Index.Peek() is >= 0 and var known ? known : FollowedRow;
        FollowedRow = -1;
        if (hasEnded && index >= 0 && index == Bind.CurrentIndex.Peek() && FindEditable(edit.Column, step) is { } next)
        {
            _ = Begin(next);
        }
    }

    /// <summary>Finds the next column of the row in which somebody can write.</summary>
    private DataGridColumn? FindEditable(DataGridColumn column, int step)
    {
        if (_columns.Bind.Places.Peek() is { } places && TryPeekCurrent(out var item))
        {
            for (var i = places.IndexOf(column) + step; i >= 0 && i < places.Items.Length; i += step)
            {
                // The app can just have taken it out, and the places are those of the last frame.
                if (places.Items[i].Column is DataGridColumn<T> { IsVisible: true } next && next.CanEdit(item) && _columns.IndexOf(next) >= 0)
                {
                    return next;
                }
            }
        }

        return null;
    }

    private bool Begin(DataGridColumn column)
    {
        if (_edit is { } edit && edit.Column == column && edit.Cells.Row!.Bind.Index.Peek() == Bind.CurrentIndex.Peek())
        {
            return true;
        }

        if (!EndEdit(keeps: true))
        {
            return false;
        }

        Sync();
        var current = Bind.CurrentIndex.Peek();
        if (current < 0 || !IsEffectivelyEnabled || Rows.FindCurrent(current) is not DataGridRow row || row.GetPart(column) is not DataGridCells<T> cells)
        {
            return false;
        }

        _columns.Current = column;
        _columns.Show(column);
        ScrollTo(current, Motion.None);
        var item = cells.PeekItem();
        var editor = ((DataGridColumn<T>)column).CreateEditor(item);
        if (editor.Visual.Name is null)
        {
            editor.Visual.Name = column.ShownTitle;
        }

        cells.StartEdit(column, editor.Visual);
        (_edit, IsEditing) = (new CellEdit(this, cells, (DataGridColumn<T>)column, editor), true);
        editor.Visual.AddHandler(CellEditing.FinishedEvent, _onEditorFinished ??= OnEditorFinished);
        if (editor.Visual.FocusFirst())
        {
            // As a field to which Tab has come: what somebody writes takes the place of all of it.
            SystemWindow!.FocusedVisual?.OnReachedByTab();
            ((DataGridColumn<T>)column).SelectForEdit(item, editor.Visual);
        }

        return true;
    }

    /// <summary>Takes the editor out of the cell, and gives its value to the app.</summary>
    private void End(CellEdit edit, bool keeps, bool takesKeyboard)
    {
        // Whatever the keyboard or the app does now, this edit has ended.
        (_edit, IsEditing) = (null, false);
        edit.Editor.Visual.RemoveHandler(CellEditing.FinishedEvent, _onEditorFinished!);
        if (takesKeyboard)
        {
            Focus();
        }

        edit.Cells.EndEdit(edit.Editor.Visual);
        Sync();
        if (keeps && edit.Cells.Row!.Bind.Index.Peek() >= 0)
        {
            // The app can have said meanwhile that nobody writes here.
            var item = edit.Cells.PeekItem();
            if (edit.Column.CanEdit(item))
            {
                Write(edit.Cells.Row!.Bind.Index.Peek(), () => edit.Editor.Write(item));
            }
        }
    }

    private bool TryPeekCurrent([System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T item)
    {
        using var untracked = Run.Untracked();
        return TryGetCurrent(out item);
    }

    (int Rows, int Columns) ICellTexts.CountCells()
    {
        Sync();
        return (ItemCount, Columns.Count(static column => column.IsVisible));
    }

    string ICellTexts.GetRowTitle(int row) => "";

    string ICellTexts.GetColumnTitle(int column) => GetVisibleColumn(column).ShownTitle;

    string? ICellTexts.GetCellText(int row, int column)
    {
        var index = GetRow(row);
        return GetKind(index) == RowKind.Item ? GetVisibleColumn(column).GetText(GetItem(index)) ?? "" : null;
    }

    private DataGridColumn<T> GetVisibleColumn(int number) => Columns.Where(static column => column.IsVisible).ElementAt(number);

    /// <summary>Gets what a screen reader says for a row. Nobody listens to hundreds of cells; Left and Right say each of them.</summary>
    private string GetRowText(T item)
    {
        const int MostCells = 32;
        var text = new StringBuilder();
        var words = UIStrings.Of(this);
        var all = _columns.Places is { } places ? places.Items : [];
        foreach (var place in all[..Math.Min(all.Length, MostCells)])
        {
            if (((DataGridColumn<T>)place.Column).GetText(item, words) is { Length: > 0 } cell)
            {
                text.Append(text.Length > 0 ? ", " : "").Append(cell);
            }

            if (((DataGridColumn<T>)place.Column).GetDetail(item) is { Length: > 0 } detail)
            {
                text.Append(text.Length > 0 ? ", " : "").Append(detail);
            }
        }

        return text.ToString();
    }

    /// <summary>A cell in which somebody writes.</summary>
    private sealed class CellEdit(DataGrid<T, TKey> grid, DataGridCells<T> cells, DataGridColumn<T> column, DataGridCellEditor<T> editor)
    {
        public DataGridCells<T> Cells => cells;

        public DataGridColumn<T> Column => column;

        public DataGridCellEditor<T> Editor => editor;

        /// <summary>Gets whether the cells still have this column.</summary>
        public bool HasPlace => ReferenceEquals(cells.Row!.GetPart(column), cells);

        public void EndWithoutColumn() => grid.EndWithoutColumn(this);

        public bool IsValid
        {
            get
            {
                using var untracked = Run.Untracked();
                return editor.Error is null;
            }
        }
    }
}
