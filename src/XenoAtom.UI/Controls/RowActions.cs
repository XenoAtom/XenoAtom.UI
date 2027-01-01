// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

using XenoAtom.UI.Input;

namespace XenoAtom.UI.Controls;

/// <summary>What the actions and the menu of a row ask its list.</summary>
internal interface IRowItems<T>
{
    /// <summary>Gets the item that a row has now.</summary>
    State<T> GetItemOf(ItemRow row);

    /// <summary>Gets the key of the item that a row has now. It is a new object each time.</summary>
    object GetKeyOf(ItemRow row);

    /// <summary>Gets whether a row still has the item of a key from <see cref="GetKeyOf"/>.</summary>
    bool HasKey(ItemRow row, object key);

    /// <summary>Gets the items that a menu of a row is about, or <see langword="null"/> when one of them is not here.</summary>
    /// <param name="row">The row.</param>
    /// <param name="keys">Gets their keys, for <see cref="HasAll"/>.</param>
    IReadOnlyList<T>? GetItemsWith(ItemRow row, out object? keys);

    /// <summary>Gets whether all items of a menu are still here.</summary>
    bool HasAll(object keys);
}

/// <summary>Shows the actions of rows, and opens their menu. Only an app that has some has this part, see <see cref="ItemAction{T}"/>.</summary>
internal abstract class RowActions<T>
{
    /// <summary>Finds which rows show their actions now.</summary>
    public abstract void Update(IReadOnlyList<ItemAction<T>> actions, ItemMenu<T>? menu);
}

/// <summary>The actions and the menu of the rows of a list.</summary>
internal sealed class RowActionsPart<T> : RowActions<T>
{
    private readonly ItemsView _list;
    private readonly IRowItems<T> _items;
    private readonly EventHandler<ContextRequestedEventArgs> _openMenu;

    // The row whose menu is open. It keeps its buttons, although the pointer is in the menu.
    private readonly State<ItemRow?> _menuRow = new(null);

    // What runs, and for which item. The buttons of all rows and the menu ask this, because the same item can come back in another row.
    private readonly List<(ItemAction<T> Action, object Key)> _running = [];

    // Another number when something runs or has ended, and when the app has changed its actions.
    private readonly State<int> _version = new(0);

    // The app can change its list of actions.
    private ItemAction<T>[] _actions = [];
    private ItemMenu<T>? _menu;
    private bool _listens;

    // What is open, and for which items. A row can get another one, and the menu is not about that.
    private Menu? _openedMenu;
    private object? _menuKey;
    private object? _menuKeys;

    // What the strips of the rows were made for.
    private object _look = new();

    public RowActionsPart(ItemsView list, IRowItems<T> items)
    {
        (_list, _items) = (list, items);
        _openMenu = OnContextRequested;
    }

    /// <inheritdoc/>
    public override void Update(IReadOnlyList<ItemAction<T>> actions, ItemMenu<T>? menu)
    {
        if (!ReferenceEquals(menu, _menu) || !AreSame(actions))
        {
            (_actions, _menu, _look) = ([.. actions], menu, new object());
            _version.Value = _version.Peek() + 1;
            foreach (var row in _list.Rows.Rows)
            {
                // What the old buttons hold belongs to the app.
                row.SetStrip(null);
            }

            Listen(_actions.Length > 0 || _menu is not null);
        }

        var (pointed, menuRow, keyRow) = (_list.PointedRow, _menuRow.Value, FindKeyRow());
        if (menuRow is not null && !(_items.HasKey(menuRow, _menuKey!) && (_menuKeys is null || _items.HasAll(_menuKeys)) && _list.HasMenuFor(menuRow)))
        {
            // This is the middle of a frame, in which the keyboard cannot go from the menu to the list.
            _list.SystemWindow!.Application!.Loop.Post(static state => ((Menu)state!).Close(), _openedMenu);
            menuRow = null;
        }

        foreach (var row in _list.Rows.Rows)
        {
            // Each row is asked first whether somebody writes in it. So its readers stay the same while the pointer goes from row to row, and nothing is allocated for them.
            var shows = row is { Kind: RowKind.Item, IsLifted: false, IsEdited: false }
                && (ReferenceEquals(row, pointed) || ReferenceEquals(row, menuRow) || ReferenceEquals(row, keyRow)) && _list.HasMenuFor(row);
            if (shows && !ReferenceEquals(row.Strip?.Look, _look))
            {
                row.SetStrip(CreateStrip(row));
            }

            (row.ShowsActions, row.IsMenuOpen) = (shows, ReferenceEquals(row, menuRow));
        }
    }

    private bool AreSame(IReadOnlyList<ItemAction<T>> actions)
    {
        if (actions.Count != _actions.Length)
        {
            return false;
        }

        for (var i = 0; i < _actions.Length; i++)
        {
            if (!ReferenceEquals(actions[i], _actions[i]))
            {
                return false;
            }
        }

        return true;
    }

    private void Listen(bool listens)
    {
        if (listens == _listens)
        {
            return;
        }

        _listens = listens;
        if (listens)
        {
            _list.ContextRequested += _openMenu;
        }
        else
        {
            _list.ContextRequested -= _openMenu;
        }
    }

    /// <summary>Gets the row to which the keys have gone, when somebody uses them: in the list, or in the buttons of the row. Who writes in a field of a row does not need the buttons over it.</summary>
    private ItemRow? FindKeyRow()
    {
        var (row, window) = (_list.CurrentRow, _list.SystemWindow);
        return row is not null && window is { IsFocusVisible: true }
            && (_list.HasKeyboard || (window.FocusedVisual is { IsTextTarget: false } focused && row.IsSelfOrAround(focused))) ? row : null;
    }

    private ActionStrip CreateStrip(ItemRow row)
    {
        using var untracked = Run.Untracked();
        var (item, menu) = (_items.GetItemOf(row), _menu);

        // Without a menu of the app, the button for it is there only for the actions that have no room.
        Button? more = null;
        more = new Button(new Icon(Icons.More)) { Kind = ButtonKind.Quiet, IsTool = true, IsInRow = true }.Name(() => UIStrings.Of(_list).More).Tooltip(() => UIStrings.Of(_list).More)
            .OnClicked(_ => Open(row, more!, position: null));
        var buttons = new OverflowRow(more) { Spacing = 1, KeepsMore = menu is null ? null : () => menu.ShownWhen?.Invoke(item.Value) != false };
        foreach (var action in _actions)
        {
            var button = Button.IconOnly(CreateCommand(action, row, item, key: null));
            (button.Kind, button.IsTool, button.IsInRow) = (ButtonKind.Quiet, true, true);
            buttons.Add(action.ShownWhen is { } isShown ? button.IsVisible(() => isShown(item.Value)) : button);
        }

        return new ActionStrip(row, buttons, _look);
    }

    /// <summary>Makes the command of an action for the item of a row. The row can get another item later, so nothing here keeps one.</summary>
    /// <param name="action">The action.</param>
    /// <param name="row">The row.</param>
    /// <param name="item">Its item.</param>
    /// <param name="key">For a menu the key of the item for which it has opened. Then the command is off when the row has another one, or when the app has taken the action away.</param>
    private Command CreateCommand(ItemAction<T> action, ItemRow row, State<T> item, object? key)
    {
        var (canExecute, checkedWhen) = (action.CanExecute, action.CheckedWhen);
        return new Command(action.Text, Execute)
        {
            Icon = action.Icon,
            CanExecute = canExecute is null && key is null && !action.IsAsync ? null : CanRun,
            CheckedWhen = checkedWhen is null ? null : () => checkedWhen(item.Value),
        };

        bool CanRun()
        {
            var (value, _) = (item.Value, _version.Value);
            return (key is null || (_items.HasKey(row, key) && Array.IndexOf(_actions, action) >= 0 && action.ShownWhen?.Invoke(value) != false))
                && !(action.IsAsync && IsRunning(action, row)) && canExecute?.Invoke(value) != false;
        }

        void Execute(CommandContext context)
        {
            if (action.IsAsync)
            {
                Start(action, row, item.Value, context);
            }
            else
            {
                action.Execute(item.Value);
            }
        }
    }

    private bool IsRunning(ItemAction<T> action, ItemRow row)
    {
        foreach (var (other, key) in _running)
        {
            if (ReferenceEquals(other, action) && _items.HasKey(row, key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Starts what takes a while. A command of its own tells the app of an exception as all do.</summary>
    private void Start(ItemAction<T> action, ItemRow row, T item, CommandContext context)
    {
        var run = (action, _items.GetKeyOf(row));
        _running.Add(run);
        _version.Value = _version.Peek() + 1;
        _ = new Command(action.Text, RunAsync).Run(context.Source, context.IsFromProgram);

        async Task RunAsync()
        {
            try
            {
                // The UI thread goes on, because it has the list of what runs.
                await action.ExecuteAsync(item);
            }
            finally
            {
                _running.Remove(run);
                _version.Value = _version.Peek() + 1;
            }
        }
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        // An app with a menu of its own for the whole list keeps that.
        if (e.IsHandled || !ReferenceEquals(_list.Input!.Find(Visual.ContextRequestedEvent), _openMenu) || _list.FindRowForMenu(e.Source as Visual, e.PositionInWindow is not null) is not { } row)
        {
            return;
        }

        e.IsHandled = Open(row, row, e.PositionInWindow);
    }

    /// <summary>Opens the menu of a row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="anchor">The row, or its button.</param>
    /// <param name="position">Where somebody has pressed, or <see langword="null"/>.</param>
    private bool Open(ItemRow row, Visual anchor, PointF64? position)
    {
        if (row.Kind != RowKind.Item)
        {
            return false;
        }

        // The menu of the app is about all that is selected. An action is about one item, so it is only in a menu for one, or in the one of the button that stands for actions without room.
        var item = _items.GetItemOf(row);
        var key = _items.GetKeyOf(row);
        var items = _items.GetItemsWith(row, out var keys);
        var (menu, isForOne) = ((Menu?)null, items is { Count: 1 });
        if (_menu is { } own && own.ShownWhen?.Invoke(item.Value) != false)
        {
            if (items is null)
            {
                return false;
            }

            menu = own.Create(items);
        }
        else if (!ReferenceEquals(anchor, row))
        {
            (isForOne, keys) = (true, null);
        }

        var added = new List<Visual>(_actions.Length + 1);
        foreach (var action in _actions)
        {
            if (isForOne && action.ShownWhen?.Invoke(item.Value) != false)
            {
                added.Add(new MenuItem(CreateCommand(action, row, item, key)));
            }
        }

        if (menu is null && added.Count == 0)
        {
            return false;
        }

        if (menu is not null && added.Count > 0)
        {
            added.Add(new MenuSeparator());
        }

        menu ??= new Menu();
        if (menu.IsOpen)
        {
            // The app gives the same menu each time, and it is still open at another row.
            menu.Close();
        }

        menu.InsertFirst(added);
        menu.Closed += OnClosed;
        (_menuRow.Value, _openedMenu, _menuKey, _menuKeys) = (row, menu, key, keys);
        menu.Open(_list, anchor, position);
        if (!menu.IsOpen)
        {
            OnClosed(menu, EventArgs.Empty);
        }

        return true;

        void OnClosed(object? sender, EventArgs e)
        {
            menu.Closed -= OnClosed;
            foreach (var visual in added)
            {
                menu.Remove(visual);
            }

            if (ReferenceEquals(_openedMenu, menu))
            {
                (_menuRow.Value, _openedMenu, _menuKey, _menuKeys) = (null, null, null, null);
            }
        }
    }
}
