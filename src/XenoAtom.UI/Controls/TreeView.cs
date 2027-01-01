// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using XenoAtom.Drawing.Text;
using XenoAtom.UI.Accessibility;
using XenoAtom.UI.Input;
using XenoAtom.UI.Rendering;

namespace XenoAtom.UI.Controls;

/// <summary>A list whose items can have others in them, such as the folders of a disk. Somebody opens an item to see them. It has rows only for what can be seen, as each list.</summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <example>
/// <code>
/// new TreeView&lt;Folder, string&gt;(disk.Folders, static f => f.Path, static f => f.Children)
/// {
///     Name = "Folders",
///     ItemText = static f => f.Name,
///     ItemIcon = static _ => Icons.Folder,
/// }
/// </code>
/// </example>
/// <remarks>
/// <para>What is in an item is a <see cref="BindableList{T}"/>, <see cref="LazyItems{T}"/> that are read when somebody opens the item, or <see cref="PagedItems{T}"/> of which only the pages are here that somebody looks at. The tree follows all of them. An item for which the function returns nothing cannot be opened.</para>
/// <para>A key belongs to one item of the whole tree. So the open items stay open, and the selected ones selected, while the items change.</para>
/// <para>
/// <see cref="ItemsView{T, TKey}.ItemFilter"/> and <see cref="ItemsView{T, TKey}.ItemOrder"/> count for each level alone: an item that the filter takes out goes with all that is in it. There are no groups. Both do nothing with <see cref="PagedItems{T}"/>, which are filtered and sorted where they come from.
/// </para>
/// </remarks>
public sealed partial class TreeView<T, TKey> : ItemsView<T, TKey>, ITree, ITreeOwner<T, TKey>
    where TKey : notnull
{
    private readonly TreeSource<T, TKey> _tree;
    private readonly Func<State<T>, Visual>? _create;

    // The row whose arrow a finger has pressed. The finger can still scroll.
    private TreeRow? _pressed;

    private (TreeRow Row, TextBox Editor, State<string> Text)? _edit;

    // Items that have another key since the last look, and are still the same.
    private List<(TKey Old, TKey Key)>? _renamed;

    // Selected items that the app has hidden since the last look.
    private List<TKey>? _hidden;

    // The last call of RevealAsync.
    private int _reveal;

    /// <summary>Initializes a new instance of the <see cref="TreeView{T, TKey}"/> class for items of the app. It shows the <see cref="ItemsView{T, TKey}.ItemText"/> of each one.</summary>
    /// <param name="items">The items that are in no other one.</param>
    /// <param name="getKey">Gets what is different for each item of the tree, such as its path or its number.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="getKey"/> or <paramref name="getChildren"/> is <see langword="null"/>.</exception>
    public TreeView(BindableList<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren) : this(items, getKey, getChildren, create: null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TreeView{T, TKey}"/> class for items of the app.</summary>
    /// <param name="items">The items that are in no other one.</param>
    /// <param name="getKey">Gets what is different for each item of the tree, such as its path or its number.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <param name="create">Makes the visual of an item behind its icon, or <see langword="null"/> for the <see cref="ItemsView{T, TKey}.ItemText"/>. As in a <see cref="ListView{T, TKey}"/>, another item can get it later.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="getKey"/> or <paramref name="getChildren"/> is <see langword="null"/>.</exception>
    public TreeView(BindableList<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren, Func<State<T>, Visual>? create)
        : this(new TreeSource<T, TKey>(items ?? throw new ArgumentNullException(nameof(items)), getChildren ?? throw new ArgumentNullException(nameof(getChildren))), getKey, create)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TreeView{T, TKey}"/> class for items that are read page by page. It shows the <see cref="ItemsView{T, TKey}.ItemText"/> of each one.</summary>
    /// <param name="items">The items that are in no other one. Only the pages that somebody looks at are here.</param>
    /// <param name="getKey">Gets what is different for each item of the tree, such as its path or its number.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="getKey"/> or <paramref name="getChildren"/> is <see langword="null"/>.</exception>
    public TreeView(PagedItems<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren) : this(items, getKey, getChildren, create: null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TreeView{T, TKey}"/> class for items that are read page by page.</summary>
    /// <param name="items">The items that are in no other one. Only the pages that somebody looks at are here.</param>
    /// <param name="getKey">Gets what is different for each item of the tree, such as its path or its number.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <param name="create">Makes the visual of an item behind its icon, or <see langword="null"/> for the <see cref="ItemsView{T, TKey}.ItemText"/>. As in a <see cref="ListView{T, TKey}"/>, another item can get it later.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="getKey"/> or <paramref name="getChildren"/> is <see langword="null"/>.</exception>
    public TreeView(PagedItems<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren, Func<State<T>, Visual>? create)
        : this(new TreeSource<T, TKey>(items ?? throw new ArgumentNullException(nameof(items)), getChildren ?? throw new ArgumentNullException(nameof(getChildren))), getKey, create)
    {
    }

    private TreeView(TreeSource<T, TKey> tree, Func<T, TKey> getKey, Func<State<T>, Visual>? create) : base(tree, getKey)
    {
        (_tree, _create) = (tree, create);
        tree.SetOwner(this);
    }

    /// <summary>Gets or sets which items are open, by their keys. The app can read and change it, keep it for the next start, and share it. With <see cref="ItemSelection{TKey}.HasAll"/> all are open, also those that come later.</summary>
    /// <remarks>It has the same comparer as the <see cref="ItemsView{T, TKey}.Selection"/>, when the app gives one.</remarks>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ItemSelection<TKey> Expanded { get; set; } = new();

    /// <summary>Gets or sets what gets the icon of an item, or <see langword="null"/> without icons.</summary>
    [Bindable]
    public partial Func<T, IconData?>? ItemIcon { get; set; }

    /// <summary>Gets or sets what lets the user write another name for an item with F2, or <see langword="null"/>. See <see cref="BeginRename"/>.</summary>
    [Bindable]
    public partial TreeRename<T>? Rename { get; set; }

    /// <summary>Gets whether somebody writes another name now.</summary>
    [Bindable]
    public partial bool IsRenaming { get; private set; }

    [Bindable]
    private partial int DeepestLevel { get; set; }

    int ITree.DeepestLevel => DeepestLevel;

    ItemsQuery<T> ITreeOwner<T, TKey>.LevelQuery
        => base.Query is { Group: null } query
            ? query.IsEmpty ? query with { Language = null, GroupOrder = null } : query with { GroupOrder = null }
            : throw new InvalidOperationException($"{this} is a tree, so it cannot have groups.");

    int ITreeOwner<T, TKey>.LastCurrent => Bind.CurrentIndex.Peek();

    /// <inheritdoc/>
    /// <remarks>The tree filters and sorts each level itself.</remarks>
    private protected override ItemsQuery<T> Query => default;

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{T, bool})"/>
    public TreeView<T, TKey> Filter(Func<T, bool> filter)
    {
        ItemFilter = filter;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Filter(Func{Func{T, bool}})"/>
    public TreeView<T, TKey> Filter(Func<Func<T, bool>?> filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Bind.ItemFilter.BindTo(new Computed<Func<T, bool>?>(filter));
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Comparison{T})"/>
    public TreeView<T, TKey> Order(Comparison<T> order)
    {
        ItemOrder = order;
        return this;
    }

    /// <inheritdoc cref="ListView{T, TKey}.Order(Func{Comparison{T}})"/>
    public TreeView<T, TKey> Order(Func<Comparison<T>?> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        Bind.ItemOrder.BindTo(new Computed<Comparison<T>?>(order));
        return this;
    }

    /// <summary>Lets the user write another name for the current item in its row. Enter or a press outside keeps it, Escape does not.</summary>
    /// <returns>
    /// Whether they can write now: <see cref="Rename"/> has to say how. When they do so already, nothing changes. The name of another item goes to the app first, and when it is not valid, they stay there.
    /// </returns>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public bool BeginRename()
    {
        VerifyAccess();
        Sync();
        if (_edit is { } edit)
        {
            var isSame = edit.Row.Bind.Index.Peek() == Bind.CurrentIndex.Peek();
            if (isSame || edit.Editor.Error is not null)
            {
                return isSame;
            }
        }

        EndRename(keeps: true, takesKeyboard: false);
        Sync();
        var index = Bind.CurrentIndex.Peek();
        if (Bind.Rename.Peek() is not { } rename || index < 0 || !_tree.IsLoaded(index) || !IsEffectivelyEnabled || Rows.FindCurrent(index) is not TreeRow row)
        {
            return false;
        }

        var item = GetItem(index);
        if (rename.GetName(item) is not { } name)
        {
            return false;
        }

        ScrollTo(index, Motion.None);
        var text = new State<string>(name);
        var editor = new TextBox { Name = GetItemText(item) }.Text(text).Validate(next => next == name ? null : rename.Validate?.Invoke(GetEditedItem(item), next));
        row.StartEdit(editor);
        (_edit, IsRenaming) = ((row, editor, text), true);
        editor.Focus();
        editor.Select(new SemanticSelection(0, Math.Clamp(rename.GetSelected?.Invoke(item, name) ?? name.Length, 0, name.Length)));
        return true;
    }

    /// <summary>Opens all items down to a level that are here. What is on its way, or comes later, stays closed.</summary>
    /// <param name="level">How many levels can be seen then below the items that are in no other one. With 0 nothing changes. To open everything, also what comes later, use <see cref="ItemSelection{TKey}.SetAll"/> of <see cref="Expanded"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ExpandTo(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        VerifyAccess();
        using var untracked = Run.Untracked();
        Expanded.Add(_tree.GetKeysTo(level));
    }

    /// <summary>Opens one item after the other and goes to the last one, which is selected then. It waits for what has to be read on the way.</summary>
    /// <param name="path">The keys of the items: first one that is in no other one, and each next one in the one before.</param>
    /// <returns>Whether the last one was found. It is not when one of them is not there or could not be read, or when somebody wants to go somewhere else meanwhile.</returns>
    /// <remarks>Of <see cref="PagedItems{T}"/> only the first page and those that are here are looked through. For another one, say where the item is, with <see cref="RevealAtAsync"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public async Task<bool> RevealAsync(IReadOnlyList<TKey> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return await RevealAtAsync([.. path.Select(static key => new TreeStep<TKey>(key))]);
    }

    /// <summary>Does the same as <see cref="RevealAsync"/>, for items whose places are known. So it finds them also in <see cref="PagedItems{T}"/>, and loads only their pages.</summary>
    /// <param name="path">The items: first one that is in no other one, and each next one in the one before.</param>
    /// <returns>
    /// Whether the last one was found. It is not when one of them is not there or could not be read, or when somebody wants to go somewhere else meanwhile. When another item is at the place of a step, the
    /// item is still found on the same page, and never the other one taken for it.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public async Task<bool> RevealAtAsync(IReadOnlyList<TreeStep<TKey>> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        VerifyAccess();
        var (reveal, ways, selection, window) = (++_reveal, Ways, Bind.Selection.Peek(), SystemWindow);
        var version = selection.Version;
        PageHold<T>? hold = null;
        try
        {
            for (var i = 0; i < path.Count; i++)
            {
                // While it waits, all rows can have moved.
                Sync();
                var parent = FindOnPath(path, i);
                if (i > 0 && parent < 0)
                {
                    return false;
                }

                // The page of the one before is not needed any more: the item is open.
                hold?.Dispose();
                hold = _tree.Hold(parent, path[i].Place ?? 0);
                if (hold is not null)
                {
                    await hold.Loaded;
                    if (!IsStillWanted())
                    {
                        return false;
                    }

                    Sync();
                }

                var row = FindOnPath(path, i + 1);
                if (row < 0)
                {
                    return false;
                }

                if (i == path.Count - 1)
                {
                    Go(row, KeyModifiers.None);
                    return true;
                }

                var lazy = _tree.GetItems(row).Lazy;
                Expanded.Add(path[i].Key);
                if (lazy is { IsLoaded: false })
                {
                    await lazy.LoadAsync();
                    if (!IsStillWanted() || !lazy.IsLoaded)
                    {
                        return false;
                    }
                }
            }
        }
        finally
        {
            hold?.Dispose();
        }

        return false;

        bool IsStillWanted() => reveal == _reveal && ways == Ways && IsStill(selection, version) && (window is null || SystemWindow is not null);
    }

    /// <summary>Lets the user drag rows: all selected ones when the pressed row is one of them, and otherwise this one.</summary>
    /// <param name="create">Gets the items in their order when a drag begins, and returns what is dragged, or <see langword="null"/> for nothing.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">There is such a function already.</exception>
    public TreeView<T, TKey> DragItems(Func<IReadOnlyList<T>, DragData?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Drags.SetSource(create);
        return this;
    }

    /// <summary>Lets the user drop something on a row. An item that is closed opens when somebody rests above it.</summary>
    /// <typeparam name="TData">What a row takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="over">Called for each move over the row of an item. It sets <see cref="DropEvent.Effect"/> to <see cref="DropEffect.None"/> where the item takes nothing. The data is <see langword="null"/> as long as nobody knows it.</param>
    /// <param name="drop">Called when it was dropped on the row of an item.</param>
    /// <returns>The tree.</returns>
    /// <remarks>What no row takes goes to the <c>Drop</c> of the tree.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public TreeView<T, TKey> DropOnItems<TData>(Action<DropEvent, T, TData?> over, Action<DropEvent, T, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(over, drop);
        return this;
    }

    TKey ITreeOwner<T, TKey>.GetKey(T item) => GetKey(item);

    void ITreeOwner<T, TKey>.OnTouched() => Rows.Invalidate();

    void ITreeOwner<T, TKey>.OnKeyChanged(TKey old, TKey key)
    {
        (_renamed ??= []).Add((old, key));
        KeepLater(isFirst: _renamed.Count == 1);
    }

    bool ITreeOwner<T, TKey>.TryGetLastKey(int lastRow, [MaybeNullWhen(false)] out TKey key) => TryGetLastKey(lastRow, out key);

    bool ITreeOwner<T, TKey>.WantsHidden
    {
        get
        {
            using var untracked = Run.Untracked();
            return Bind.Selection.Peek() is { HasAll: false, IsEmpty: false };
        }
    }

    void ITreeOwner<T, TKey>.OnHidden(TKey key)
    {
        if (Bind.Selection.Peek().Contains(key))
        {
            (_hidden ??= []).Add(key);
            KeepLater(isFirst: _hidden.Count == 1);
        }
    }

    bool ITree.Open(TreeRow row, bool isOpen)
    {
        Sync();
        return row.Bind.Index.Peek() is >= 0 and var index && Open(index, isOpen);
    }

    void ITree.TryAgain(TreeWaitingRow row)
    {
        Sync();
        if (row.Bind.Index.Peek() is >= 0 and var index && index < _tree.Count && _tree.HasFailed(index))
        {
            _tree.GetItems(index).TryAgain();
        }
    }

    void ITree.OnFocusLeft(TreeRow row, Visual? next)
    {
        // A menu of the field can have the keyboard now.
        if (_edit is { } edit && ReferenceEquals(edit.Row, row) && !(next is not null && edit.Editor.IsSelfOrAround(next)))
        {
            EndRename(keeps: true, takesKeyboard: false);
        }
    }

    /// <inheritdoc/>
    /// <remarks>These are the rows. What is in a closed item is not meant, because nobody sees it. When items come in pages, nobody knows the keys of all rows, and then it is all that the tree has.</remarks>
    private protected override void SelectAll()
    {
        if (IsPaged)
        {
            base.SelectAll();
        }
        else if (_tree.Count > 0)
        {
            SelectRange(0, _tree.Count - 1, keepsOthers: false);
        }
    }

    /// <inheritdoc/>
    private protected override int FindSuccessor(int index) => _tree.Successor is >= 0 and var next ? next : index;

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item)
    {
        var row = new TreeRow(this, this, () => GetItemText(item.Value), ItemIcon is null ? null : () => ItemIcon?.Invoke(item.Value));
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
        DeepestLevel = _tree.DeepestLevel;
        foreach (var row in Rows.Rows)
        {
            var index = row.Bind.Index.Peek();
            if (row is TreeRow item)
            {
                (item.Level, item.HasChildren, item.IsExpanded) = (_tree.GetLevel(index), _tree.HasChildren(index), _tree.IsOpen(index));
                item.ShowLoading(_tree.IsOpen(index) && _tree.GetItems(index).IsLoading);
                var (place, count) = _tree.GetPlaceInLevel(index);
                item.Place = new SemanticPosition(place, count);
            }
            else if (row is TreeWaitingRow waiting && index >= 0)
            {
                (waiting.Level, waiting.HasFailed, waiting.Message) = (_tree.GetLevel(index), _tree.HasFailed(index), _tree.GetError(index)?.Message ?? "");
            }
        }
    }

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
        _tree.Live(true);
    }

    /// <inheritdoc/>
    protected override void OnDetached()
    {
        base.OnDetached();
        _pressed = null;
        EndRename(keeps: false, takesKeyboard: false);
        _tree.Live(false);
    }

    /// <inheritdoc/>
    protected internal override void OnReloaded(Visual old)
    {
        if (old is TreeView<T, TKey> tree && !Bind.Expanded.IsBound && !ReferenceEquals(Bind.Expanded.Peek(), tree.Bind.Expanded.Peek()))
        {
            Bind.Expanded.Peek().CopyFrom(tree.Bind.Expanded.Peek());
        }

        base.OnReloaded(old);
    }

    /// <inheritdoc/>
    protected internal override void Describe(ref Semantics semantics)
    {
        base.Describe(ref semantics);
        semantics.Role = Role.Tree;
    }

    /// <inheritdoc/>
    protected internal override void OnPointerPressed(ref PointerEvent e)
    {
        if (e.Button == PointerButton.Left && FindRow(e.Source) is TreeRow row && row.HitsArrow(e.GetPosition(row)))
        {
            e.IsHandled = true;
            if (e.Kind == PointerKind.Touch)
            {
                _pressed = row;
            }
            else
            {
                Toggle(row);
            }

            return;
        }

        base.OnPointerPressed(ref e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (_pressed is { } row)
        {
            _pressed = null;
            if (e.Button == PointerButton.Left && e is { IsInside: true, IsDragging: false })
            {
                e.IsHandled = true;
                Toggle(row);
            }

            return;
        }

        base.OnPointerReleased(ref e);
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        _pressed = null;
        base.OnPointerCanceled();
    }

    /// <inheritdoc/>
    private protected override bool OnRowPressed(ItemRow row, in PointerEvent e)
    {
        if (e.ClickCount == 2 && e.Modifiers == KeyModifiers.None && row is TreeRow item)
        {
            Toggle(item);
        }

        return false;
    }

    /// <inheritdoc/>
    protected internal override void OnKeyDown(ref KeyEvent e)
    {
        if (_edit is not null)
        {
            OnRenameKey(ref e);
        }
        else if (IsFocused)
        {
            Sync();
            OnTreeKey(ref e, Bind.CurrentIndex.Peek());
        }

        if (!e.IsHandled)
        {
            base.OnKeyDown(ref e);
        }
    }

    private string? GetItemText(T item) => ItemText is { } get ? get(item) : GetDefaultText(item);

    private void OnTreeKey(ref KeyEvent e, int current)
    {
        if (current < 0 || (e.Modifiers & ~KeyModifiers.Alt) != 0)
        {
            return;
        }

        var forward = IsRightToLeft ? Key.Left : Key.Right;
        var isAlone = e.Modifiers == KeyModifiers.None;
        if (_tree.HasFailed(current))
        {
            if (isAlone && e.Key is Key.Enter or Key.Space)
            {
                e.IsHandled = true;
                if (!e.IsRepeat)
                {
                    _tree.GetItems(current).TryAgain();
                }
            }
            else if (isAlone && e.Key is Key.Left or Key.Right && e.Key != forward)
            {
                e.IsHandled = true;
                Go(_tree.GetParent(current), KeyModifiers.None);
            }

            return;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right when !isAlone:
                e.IsHandled = true;
                OpenAll(current, e.Key == forward);
                return;
            case Key.Left or Key.Right when e.Key == forward:
                e.IsHandled = true;
                if (!_tree.IsOpen(current))
                {
                    _ = Open(current, isOpen: true);
                }
                else if (_tree.GetEnd(current) > current + 1)
                {
                    Go(current + 1, KeyModifiers.None);
                }

                return;
            case Key.Left or Key.Right:
                e.IsHandled = true;
                if (!_tree.IsOpen(current) || !_tree.HasChildren(current) || !Open(current, isOpen: false))
                {
                    Go(_tree.GetParent(current), KeyModifiers.None);
                }

                return;
            case Key.F2 when isAlone:
                e.IsHandled = BeginRename();
                return;
        }

        switch (e.PhysicalKey)
        {
            case PhysicalKey.NumPadAdd when isAlone:
                e.IsHandled = true;
                _ = Open(current, isOpen: true);
                break;
            case PhysicalKey.NumPadSubtract when isAlone:
                e.IsHandled = true;
                _ = Open(current, isOpen: false);
                break;
            case PhysicalKey.NumPadMultiply when isAlone:
                e.IsHandled = true;
                OpenAll(current, isOpen: true);
                break;
        }
    }

    private void OnRenameKey(ref KeyEvent e)
    {
        switch (e.Key)
        {
            case Key.Enter or Key.Tab when (e.Modifiers & ~KeyModifiers.Shift) == 0:
                e.IsHandled = true;
                if (_edit!.Value.Editor.Error is null)
                {
                    EndRename(keeps: true, takesKeyboard: true);
                }

                break;
            case Key.Escape when e.Modifiers == KeyModifiers.None:
                e.IsHandled = true;
                EndRename(keeps: false, takesKeyboard: true);
                break;
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End when _edit!.Value.Editor.Error is not null:
                // Nobody leaves the field with a name that the item cannot have.
                e.IsHandled = true;
                break;
        }
    }

    private void EndRename(bool keeps, bool takesKeyboard)
    {
        if (_edit is not var (row, editor, text))
        {
            return;
        }

        // Whatever the keyboard or the app does now, this has ended.
        using var untracked = Run.Untracked();
        var isValid = editor.Error is null;
        (_edit, IsRenaming) = (null, false);
        if (takesKeyboard)
        {
            Focus();
        }

        row.EndEdit(editor);
        Sync();
        if (keeps && isValid && Bind.Rename.Peek() is { } rename && row.Bind.Index.Peek() is >= 0 and var index && _tree.IsLoaded(index) && GetItem(index) is var item && rename.GetName(item) != text.Value)
        {
            rename.SetName(item, text.Value);
            Sync();
            KeepRenamed();
        }
    }

    /// <summary>Gets the item that somebody renames, as it is now.</summary>
    private T GetEditedItem(T item) => _edit?.Row.Bind.Index.Peek() is >= 0 and var index && index < _tree.Count && _tree.IsLoaded(index) ? GetItem(index) : item;

    private void KeepLater(bool isFirst)
    {
        if (isFirst && SystemWindow?.Application is { } application)
        {
            // This can be the middle of a frame, in which nobody can change what is selected.
            application.Loop.Post(static state =>
            {
                var tree = (TreeView<T, TKey>)state!;
                tree.KeepRenamed();
                if (tree._hidden is { } hidden)
                {
                    tree._hidden = null;
                    tree.Bind.Selection.Peek().Remove(hidden);
                }
            }, this);
        }
    }

    /// <summary>What was open or selected with its old key is so with the new one, and what was the only closed one still is.</summary>
    private void KeepRenamed()
    {
        if (_renamed is not { Count: > 0 } renamed)
        {
            return;
        }

        _renamed = null;
        foreach (var (old, key) in renamed)
        {
            foreach (var keys in (ReadOnlySpan<ItemSelection<TKey>>)[Bind.Expanded.Peek(), Bind.Selection.Peek()])
            {
                using var untracked = Run.Untracked();
                var isIn = keys.Contains(old);
                if (isIn != keys.HasAll)
                {
                    _ = isIn ? keys.Remove(old) : keys.Add(old);
                    _ = isIn ? keys.Add(key) : keys.Remove(key);
                }
            }
        }
    }

    /// <summary>Finds the row of the last one of the first steps of a path, or -1.</summary>
    private int FindOnPath(IReadOnlyList<TreeStep<TKey>> path, int count)
    {
        var row = -1;
        for (var i = 0; i < count; i++)
        {
            var (parent, (key, place)) = (row, path[i]);
            row = place is { } known ? _tree.FindIn(parent, key, known) : -1;
            row = row < 0 ? _tree.FindIn(parent, key) : row;
            if (row < 0)
            {
                break;
            }
        }

        return row;
    }

    private void Toggle(TreeRow row)
    {
        Sync();
        if (row.Bind.Index.Peek() is >= 0 and var index)
        {
            _ = Open(index, !_tree.IsOpen(index));
        }
    }

    /// <summary>Opens or closes an item.</summary>
    /// <returns>Whether it is so now. An item without something in it cannot be opened.</returns>
    private bool Open(int index, bool isOpen)
    {
        using var untracked = Run.Untracked();
        if (!_tree.IsLoaded(index) || (isOpen && !_tree.HasChildren(index)))
        {
            return false;
        }

        if (_tree.IsOpen(index) == isOpen)
        {
            return true;
        }

        var (expanded, key) = (Bind.Expanded.Peek(), GetKey(index));
        if (isOpen)
        {
            _tree.Toggles(index);
            _ = expanded.Add(key);
            if (_tree.GetItems(index) is { Error: not null } failed)
            {
                failed.TryAgain();
            }
        }
        else
        {
            var lazy = _tree.GetItems(index).Lazy;
            LeaveBelow(index);
            _tree.Toggles(index);
            _ = expanded.Remove(key);
            Sync();
            lazy?.CancelUnseen();
        }

        Sync();
        return true;
    }

    /// <summary>Opens or closes an item with all in it that is here.</summary>
    private void OpenAll(int index, bool isOpen)
    {
        using var untracked = Run.Untracked();
        var keys = _tree.GetKeysBelow(index, withEmpty: !isOpen);
        if (isOpen)
        {
            Bind.Expanded.Peek().Add(keys);

            // What was never read has no keys below it, and begins with itself.
            _ = Open(index, isOpen: true);
        }
        else
        {
            var lazy = _tree.GetItems(index).Lazy;
            LeaveBelow(index);
            Bind.Expanded.Peek().Remove(keys);
            Sync();
            lazy?.CancelUnseen();
        }

        Sync();
    }

    /// <summary>What is hidden is neither the current item nor selected any more. Otherwise a key for the selection would do something with what nobody sees.</summary>
    private void LeaveBelow(int index)
    {
        var (end, current, selection) = (_tree.GetEnd(index), Bind.CurrentIndex.Peek(), Bind.Selection.Peek());
        var hidden = new List<TKey>();
        for (var i = _tree.FindLoaded(index + 1); i < end && !selection.HasAll && selection.Keys.Count > hidden.Count; i = _tree.FindLoaded(i + 1))
        {
            if (GetKey(i) is var key && selection.Contains(key))
            {
                hidden.Add(key);
            }
        }

        if (current > index && current < end)
        {
            GoTo(index);
        }

        if (hidden.Count > 0)
        {
            Select((hidden, GetKey(index)), static (selection, keys) => selection.Replace([.. selection.Keys.Except(keys.hidden, selection.Comparer), keys.Item2]));
        }
    }
}
