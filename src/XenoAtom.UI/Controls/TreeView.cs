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
public sealed partial class TreeView<T, TKey> : ItemsView<T, TKey>, ITree, ITreeControl<T, TKey>
    where TKey : notnull
{
    private readonly TreePart _tree;

    // What the rows were made with.
    private RowParts _parts;
    private RowEdit? _edit;

    // The marks that names have got.
    private List<TextSpan[]>? _marks;

    /// <summary>Initializes a new instance of the <see cref="TreeView{T, TKey}"/> class for items of the app.</summary>
    /// <param name="items">The items that are in no other one.</param>
    /// <param name="getKey">Gets what is different for each item of the tree, such as its path or its number.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="getKey"/> or <paramref name="getChildren"/> is <see langword="null"/>.</exception>
    public TreeView(BindableList<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren)
        : this(new TreeSource<T, TKey>(items ?? throw new ArgumentNullException(nameof(items)), getChildren ?? throw new ArgumentNullException(nameof(getChildren))), getKey)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TreeView{T, TKey}"/> class for items that are read page by page.</summary>
    /// <param name="items">The items that are in no other one. Only the pages that somebody looks at are here.</param>
    /// <param name="getKey">Gets what is different for each item of the tree, such as its path or its number.</param>
    /// <param name="getChildren">Gets what is in an item, the same object each time: a list, <see cref="LazyItems{T}"/>, <see cref="PagedItems{T}"/>, or <see cref="TreeItems{T}.None"/> when nothing can be in it. What it reads is no dependency: write the item again when it has another list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/>, <paramref name="getKey"/> or <paramref name="getChildren"/> is <see langword="null"/>.</exception>
    public TreeView(PagedItems<T> items, Func<T, TKey> getKey, Func<T, TreeItems<T>> getChildren)
        : this(new TreeSource<T, TKey>(items ?? throw new ArgumentNullException(nameof(items)), getChildren ?? throw new ArgumentNullException(nameof(getChildren))), getKey)
    {
    }

    private TreeView(TreeSource<T, TKey> tree, Func<T, TKey> getKey) : base(tree, getKey) => _tree = new TreePart(this, tree);

    /// <summary>Gets or sets which items are open, by their keys. The app can read and change it, keep it for the next start, and share it. With <see cref="ItemSelection{TKey}.HasAll"/> all are open, also those that come later.</summary>
    /// <remarks>It has the same comparer as the <see cref="ItemsView{T, TKey}.Selection"/>, when the app gives one.</remarks>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    [Bindable]
    public partial ItemSelection<TKey> Expanded { get; set; } = new();

    /// <summary>Gets or sets what gets the icon of an item, or <see langword="null"/> without icons.</summary>
    [Bindable]
    public partial Func<T, IconData?>? ItemIcon { get; set; }

    /// <summary>Gets or sets what gets the color of the icon of an item, such as one for each kind of file, or <see langword="null"/>. With <see cref="ThemeColor.Inherited"/> an item has the usual color.</summary>
    [Bindable]
    public partial Func<T, ThemeColor>? ItemIconColor { get; set; }

    /// <summary>Gets or sets what gets the color of the text of an item, such as for a file that has changed, or <see langword="null"/>. With <see cref="ThemeColor.Inherited"/> an item has the usual color.</summary>
    [Bindable]
    public partial Func<T, ThemeColor>? ItemColor { get; set; }

    /// <summary>Gets or sets what gets a second line of an item, in smaller text, or <see langword="null"/>. Where the function gets <see langword="null"/>, the item has one line.</summary>
    [Bindable]
    public partial Func<T, string?>? ItemDetail { get; set; }

    /// <summary>
    /// Gets or sets what gets a short text at the end of the row, such as a time or a size, or <see langword="null"/>. It is at the same edge on each level. A long name is cut before it, and the
    /// <see cref="ItemsView{T, TKey}.ItemActions"/> take its place while they are there.
    /// </summary>
    [Bindable]
    public partial Func<T, string?>? ItemEnd { get; set; }

    /// <summary>
    /// Gets or sets what makes a visual in the place of the icon, such as a small picture, or <see langword="null"/>. It gets the item and its row, as <see cref="ItemContent"/> does.
    /// </summary>
    [Bindable]
    public partial Func<State<T>, TreeRow, Visual>? IconContent { get; set; }

    /// <summary>
    /// Gets or sets what makes the visual of an item behind its icon, or <see langword="null"/> for the <see cref="ItemsView{T, TKey}.ItemText"/>. The arrow, the icon, the end and the actions
    /// stay as they are.
    /// </summary>
    /// <remarks>
    /// The function gets the item and its row. A row that is scrolled away shows another item later, so the visual reads the item in functions, and keeps nothing of it. The row says whether it
    /// is pointed at, selected or open: <c>new TextBlock(() =&gt; item.Value.Name).Color(() =&gt; row.IsHovered ? ThemeColor.Ink : ThemeColor.InkSoft)</c>.
    /// </remarks>
    [Bindable]
    public partial Func<State<T>, TreeRow, Visual>? ItemContent { get; set; }

    /// <summary>
    /// Gets or sets what makes a small visual behind the name of an item, such as a number, a letter or a sign that something runs, or <see langword="null"/>. It gets the item and its row, as
    /// <see cref="ItemContent"/> does. Where a row has no room for it beside some letters of the name, it is left out.
    /// </summary>
    [Bindable]
    public partial Func<State<T>, TreeRow, Visual>? BadgeContent { get; set; }

    /// <summary>
    /// Gets or sets what makes a visual at the end of the row, or <see langword="null"/> for the <see cref="ItemEnd"/>. It gets the item and its row, as <see cref="ItemContent"/> does.
    /// </summary>
    [Bindable]
    public partial Func<State<T>, TreeRow, Visual>? EndContent { get; set; }

    /// <summary>Gets or sets what gives the items check boxes, or <see langword="null"/> without them. Space checks the current item then, or all selected ones, and Space with Ctrl or Command selects.</summary>
    [Bindable]
    public partial TreeChecks<T>? Checks { get; set; }

    /// <summary>
    /// Gets or sets letters that are marked in the texts of the items, such as those in a search field, or <see langword="null"/>. Capital letters are the same as small ones. An
    /// <see cref="ItemContent"/> marks its own texts.
    /// </summary>
    [Bindable]
    public partial string? MarkedText { get; set; }

    /// <summary>Gets or sets whether a line goes down from each open item along what is in it, so that one sees in a deep tree what belongs together. By default it is off.</summary>
    [Bindable]
    public partial bool ShowsLines { get; set; }

    /// <summary>Gets or sets what lets the user write another name for an item with F2, or <see langword="null"/>. See <see cref="BeginRename"/>.</summary>
    [Bindable]
    public partial TreeRename<T>? Rename { get; set; }

    /// <summary>Gets whether somebody writes another name now.</summary>
    [Bindable]
    public partial bool IsRenaming { get; private set; }

    /// <summary>Gets or sets what the <see cref="ItemsView{T, TKey}.ItemFilter"/> does in the tree.</summary>
    [Bindable]
    public partial TreeFilterMode FilterMode { get; set; }

    int ITree.DeepestLevel => _tree.DeepestLevel;

    ItemsQuery<T> ITreeControl<T, TKey>.LevelQuery => FilterMode == TreeFilterMode.Levels ? base.Query : base.Query with { Filter = null };

    Func<T, bool>? ITreeControl<T, TKey>.Search => FilterMode == TreeFilterMode.Levels ? null : ItemFilter;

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
        if (Bind.Rename.Peek() is not { } rename || index < 0 || !_tree.Source.IsLoaded(index) || !IsEffectivelyEnabled || Rows.FindCurrent(index) is not TreeRow row)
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
        var editor = rename.CreateField(GetItemText(item) ?? name, text, next => next == name ? null : rename.Validate?.Invoke(GetEditedItem(item), next));
        row.StartEdit(editor);
        (_edit, IsRenaming) = (new RowEdit(row, editor, text), true);
        editor.Focus();
        editor.Select(new SemanticSelection(0, Math.Clamp(rename.GetSelected?.Invoke(item, name) ?? name.Length, 0, name.Length)));
        return true;
    }

    /// <summary>Opens all items down to a level that are here. What is on its way, or comes later, stays closed.</summary>
    /// <param name="level">How many levels can be seen then below the items that are in no other one. With 0 nothing changes. To open everything, also what comes later, use <see cref="ItemSelection{TKey}.SetAll"/> of <see cref="Expanded"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    public void ExpandTo(int level) => _tree.ExpandTo(level);

    /// <summary>Opens one item after the other and goes to the last one, which is selected then. It waits for what has to be read on the way.</summary>
    /// <param name="path">The keys of the items: first one that is in no other one, and each next one in the one before.</param>
    /// <param name="cancellationToken">Ends the waiting. What is open then stays open.</param>
    /// <returns>Whether the last one was found. It is not when one of them is not there or could not be read, or when somebody wants to go somewhere else meanwhile.</returns>
    /// <remarks>Of <see cref="PagedItems{T}"/> only the first page and those that are here are looked through. For another one, say where the item is, with <see cref="RevealAtAsync"/>.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <exception cref="OperationCanceledException">Somebody has ended it with the <paramref name="cancellationToken"/>.</exception>
    public Task<bool> RevealAsync(IReadOnlyList<TKey> path, CancellationToken cancellationToken = default) => _tree.RevealAsync(path, cancellationToken);

    /// <summary>Does the same as <see cref="RevealAsync"/>, for items whose places are known. So it finds them also in <see cref="PagedItems{T}"/>, and loads only their pages.</summary>
    /// <param name="path">The items: first one that is in no other one, and each next one in the one before.</param>
    /// <param name="cancellationToken">Ends the waiting. What is open then stays open.</param>
    /// <returns>
    /// Whether the last one was found. It is not when one of them is not there or could not be read, or when somebody wants to go somewhere else meanwhile. When another item is at the place of a step, the
    /// item is still found on the same page, and never the other one taken for it.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The calling thread is not the UI thread.</exception>
    /// <exception cref="OperationCanceledException">Somebody has ended it with the <paramref name="cancellationToken"/>.</exception>
    public Task<bool> RevealAtAsync(IReadOnlyList<TreeStep<TKey>> path, CancellationToken cancellationToken = default) => _tree.RevealAtAsync(path, cancellationToken);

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

    /// <summary>
    /// Lets the user drop something at a place in the tree: between two items on each level, or on an item that can have others in it. A line begins at the level where it will be, and below the last item in
    /// another one the pointer says with its place from the side in which one of them it goes. An item that is closed opens when somebody rests above it.
    /// </summary>
    /// <typeparam name="TData">What the tree takes, as with <see cref="DragDropFluent"/>.</typeparam>
    /// <param name="over">Called for each move over a place. It sets <see cref="DropEvent.Effect"/> to <see cref="DropEffect.None"/> where nothing can go. The data is <see langword="null"/> as long as nobody knows it.</param>
    /// <param name="drop">Called when it was dropped. The app puts it into its list.</param>
    /// <returns>The tree.</returns>
    /// <remarks>While the tree filters or sorts its items, and where they come in pages, there are no places between two, but still those on an item. There is none in an item of this tree that somebody drags.</remarks>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public TreeView<T, TKey> DropInTree<TData>(Action<DropEvent, TreePlace<T>, TData?> over, Action<DropEvent, TreePlace<T>, TData> drop)
        where TData : class
    {
        ArgumentNullException.ThrowIfNull(over);
        ArgumentNullException.ThrowIfNull(drop);
        Drags.AddTarget(_tree.Source, over, drop);
        return this;
    }

    /// <summary>Lets the user move items to another place in the tree, with all that is in them: with the pointer, with Cut and Paste, and with Alt and the arrows among those beside them.</summary>
    /// <returns>The tree.</returns>
    /// <remarks>
    /// The tree moves the items in the <see cref="BindableList{T}"/> of the app. So it is not possible in <see cref="LazyItems{T}"/> and <see cref="PagedItems{T}"/>, and not while the tree filters or sorts its
    /// items. Where the app has to do more, it uses <see cref="DragItems"/> and <see cref="DropInTree"/>.
    /// </remarks>
    public TreeView<T, TKey> CanMoveItems() => CanMoveItems(static (_, _) => true);

    /// <summary>Lets the user move items to those places that a function allows. See <see cref="CanMoveItems()"/>.</summary>
    /// <param name="canMove">Called for each move of the pointer, with an item and the place to which it would go. The tree never moves an item into itself.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="canMove"/> is <see langword="null"/>.</exception>
    public TreeView<T, TKey> CanMoveItems(Func<T, TreePlace<T>, bool> canMove)
    {
        ArgumentNullException.ThrowIfNull(canMove);
        Drags.SetMove(_tree.Source, canMove);
        return this;
    }

    bool ITree.Open(ItemRow row, bool isOpen) => _tree.Open(row, isOpen);

    void ITree.TryAgain(TreeWaitingRow row) => _tree.TryAgain(row);

    void ITree.OnFocusLeft(ItemRow row, Visual? next)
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
        if (!_tree.SelectRows())
        {
            base.SelectAll();
        }
    }

    /// <inheritdoc/>
    private protected override int FindSuccessor(int index) => _tree.FindSuccessor(index);

    /// <inheritdoc/>
    /// <remarks>A row has only the parts for which there is a function, so with one more each row is made again. Another function for the same part is only read again.</remarks>
    private protected override bool TakeRowParts()
    {
        var parts = new RowParts(ItemContent, IconContent, BadgeContent, EndContent, Checks is not null, !string.IsNullOrEmpty(MarkedText), ItemIcon is not null, ItemIconColor is not null, ItemColor is not null, ItemDetail is not null, ItemEnd is not null);
        var isOther = parts != _parts;
        _parts = parts;
        return isOther;
    }

    /// <inheritdoc/>
    private protected override ItemRow CreateRow(State<T> item)
    {
        var row = new TreeRow(this, this, () => GetItemText(item.Value), ItemIcon is null ? null : () => ItemIcon?.Invoke(item.Value),
            ItemIconColor is null ? null : () => ItemIconColor?.Invoke(item.Value) ?? default);
        row.SetContent(Create(ItemContent, item, row) ?? CreateName(item));
        row.SetParts(CreateCheck(item, row), Create(IconContent, item, row), Create(BadgeContent, item, row), CreateDetail(item), Create(EndContent, item, row) ?? CreateEnd(item));
        return row;
    }

    private TextBlock CreateName(State<T> item)
    {
        // Who marks letters reads the text of the block, and does not ask the app for it again.
        var hasMarks = !string.IsNullOrEmpty(MarkedText);
        var name = hasMarks ? new TextBlock { MaxLines = 1, Trimming = TextTrimming.End }.Text(() => GetItemText(item.Value)) : CreateText(item);
        if (ItemColor is not null)
        {
            name.Color(() => ItemColor?.Invoke(item.Value) ?? default);
        }

        return hasMarks ? name.Spans(() => FindMarks(name.Text, MarkedText)) : name;
    }

    /// <summary>Finds the letters to mark in a text. Many names have them at the same places, so that a scroll mostly finds marks that are there already.</summary>
    private TextSpan[]? FindMarks(string? text, string? letters)
    {
        // More marks in one name would help nobody, and more sets than this come only from very different names.
        const int Most = 16;
        const int MostSets = 256;
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(letters))
        {
            return null;
        }

        Span<int> starts = stackalloc int[Most];
        var count = 0;
        for (var start = 0; count < Most && text.IndexOf(letters, start, StringComparison.OrdinalIgnoreCase) is >= 0 and var next; start = next + letters.Length)
        {
            starts[count++] = next;
        }

        if (count == 0)
        {
            return null;
        }

        starts = starts[..count];
        var sets = _marks ??= [];
        foreach (var set in sets)
        {
            if (AreAt(set, starts, letters.Length))
            {
                return set;
            }
        }

        if (sets.Count == MostSets)
        {
            sets.Clear();
        }

        var marks = new TextSpan[count];
        for (var i = 0; i < count; i++)
        {
            marks[i] = new TextSpan(starts[i], letters.Length) { Weight = 700, Color = ThemeColor.AccentInk };
        }

        sets.Add(marks);
        return marks;

        static bool AreAt(TextSpan[] set, ReadOnlySpan<int> starts, int length)
        {
            if (set.Length != starts.Length || set[0].Length != length)
            {
                return false;
            }

            for (var i = 0; i < set.Length; i++)
            {
                if (set[i].Start != starts[i])
                {
                    return false;
                }
            }

            return true;
        }
    }

    private CheckBox? CreateCheck(State<T> item, TreeRow row)
    {
        if (Checks is not { } parts)
        {
            return null;
        }

        // It asks the app once for all that the box shows.
        var state = new Computed<(bool IsShown, bool? IsOn)>(() => Checks is { } checks && checks.ShownWhen?.Invoke(item.Value) != false ? (true, checks.IsChecked(item.Value)) : default);
        var box = parts.CreateBox().Name(() => GetItemText(item.Value)).IsOn(() => state.Value.IsOn == true).IsMixed(() => state.Value.IsOn is null).IsVisible(() => state.Value.IsShown);
        return box.OnToggled(_ =>
        {
            if (row.Bind.Index.Peek() is >= 0 and var index)
            {
                Focus();
                SetCurrentIndex(index);
                Turn([item.Peek()], item.Peek());
            }
        });
    }

    /// <summary>Gives all items the state that the first one gets by a press.</summary>
    private void Turn(IReadOnlyList<T> items, T first)
    {
        if (Bind.Checks.Peek() is not { } checks)
        {
            return;
        }

        var isOn = checks.IsChecked(first) != true;
        foreach (var item in items)
        {
            if (checks.ShownWhen?.Invoke(item) != false)
            {
                checks.SetChecked(item, isOn);
            }
        }
    }

    /// <inheritdoc/>
    private protected override bool TakesSpace => Checks is not null || base.TakesSpace;

    /// <inheritdoc/>
    private protected override void PressSpace(int index, KeyModifiers modifiers)
    {
        if (modifiers != KeyModifiers.None || Bind.Checks.Peek() is not { } checks)
        {
            base.PressSpace(index, modifiers);
        }
        else if (Rows.FindCurrent(index) is { } row && ((IRowItems<T>)this).GetItemsWith(row, out _) is { } items && GetItem(index) is var item && checks.ShownWhen?.Invoke(item) != false)
        {
            Turn(items, item);
        }
    }

    private TextBlock? CreateDetail(State<T> item) => ItemDetail is null ? null : CreateSmallText(() => ItemDetail?.Invoke(item.Value), TextKind.BodySmall);

    private TextBlock? CreateEnd(State<T> item) => ItemEnd is null ? null : CreateSmallText(() => ItemEnd?.Invoke(item.Value), TextKind.Inherited);

    /// <summary>Makes a line that is not there without a text. It asks the item once: a second reader of the same value would allocate for each item.</summary>
    private static TextBlock CreateSmallText(Func<string?> getText, TextKind kind)
    {
        var line = new TextBlock { Kind = kind, MaxLines = 1, Trimming = TextTrimming.End }.Text(getText);
        return line.IsVisible(() => line.Text is { Length: > 0 });
    }

    /// <inheritdoc/>
    private protected override string? GetDefaultText(T item) => item as string ?? $"{item}";

    /// <inheritdoc/>
    private protected override void OnRowsFound(double seen) => _tree.ShowPlaces();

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
        if (!_tree.Press(ref e))
        {
            base.OnPointerPressed(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerReleased(ref PointerEvent e)
    {
        if (!_tree.Release(ref e))
        {
            base.OnPointerReleased(ref e);
        }
    }

    /// <inheritdoc/>
    protected internal override void OnPointerCanceled()
    {
        _tree.CancelPress();
        base.OnPointerCanceled();
    }

    /// <inheritdoc/>
    private protected override bool OnRowPressed(ItemRow row, in PointerEvent e)
    {
        if (e.ClickCount == 2 && e.Modifiers == KeyModifiers.None && row is TreeRow)
        {
            _tree.Toggle(row);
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

    private void OnTreeKey(ref KeyEvent e, int current)
    {
        if (_tree.OnKey(ref e, current, out var isBack) || e.Modifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left or Key.Right when isBack:
                e.IsHandled = true;
                if (!_tree.TryTurn(current, isOpen: false))
                {
                    _ = _tree.GoToParent(current);
                }

                break;
            case Key.Left or Key.Right:
                e.IsHandled = true;
                if (!_tree.TryTurn(current, isOpen: true))
                {
                    _tree.GoInto(current);
                }

                break;
            case Key.F2:
                e.IsHandled = BeginRename();
                break;
        }
    }

    private void OnRenameKey(ref KeyEvent e)
    {
        switch (e.Key)
        {
            case Key.Enter or Key.Tab when (e.Modifiers & ~KeyModifiers.Shift) == 0:
                e.IsHandled = true;
                if (_edit!.Editor.Error is null)
                {
                    EndRename(keeps: true, takesKeyboard: true);
                }

                break;
            case Key.Escape when e.Modifiers == KeyModifiers.None:
                e.IsHandled = true;
                EndRename(keeps: false, takesKeyboard: true);
                break;
            case Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End when _edit!.Editor.Error is not null:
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
        if (keeps && isValid && Bind.Rename.Peek() is { } rename && row.Bind.Index.Peek() is >= 0 and var index && _tree.Source.IsLoaded(index) && GetItem(index) is var item && rename.GetName(item) != text.Value)
        {
            rename.SetName(item, text.Value);
            Sync();
            _tree.KeepRenamed();
        }
    }

    /// <summary>Gets the item that somebody renames, as it is now.</summary>
    private T GetEditedItem(T item) => _edit?.Row.Bind.Index.Peek() is >= 0 and var index && index < _tree.Source.Count && _tree.Source.IsLoaded(index) ? GetItem(index) : item;

    /// <summary>The name that somebody writes now, in its row.</summary>
    private sealed record RowEdit(TreeRow Row, TextBox Editor, State<string> Text);

    /// <summary>What a row is made of.</summary>
    private readonly record struct RowParts(Func<State<T>, TreeRow, Visual>? Content, Func<State<T>, TreeRow, Visual>? IconContent, Func<State<T>, TreeRow, Visual>? Badge, Func<State<T>, TreeRow, Visual>? EndContent,
        bool HasChecks, bool HasMarks, bool HasIcon, bool HasIconColor, bool HasColor, bool HasDetail, bool HasEnd);
}
