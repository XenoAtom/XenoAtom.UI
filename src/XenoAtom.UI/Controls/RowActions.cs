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

    /// <summary>Gets the key of the item that a row has now, or <see langword="null"/> when it has none.</summary>
    object? GetKeyOf(ItemRow row);

    /// <summary>Gets the items that a menu of a row is about, or <see langword="null"/> when one of them is not here.</summary>
    IReadOnlyList<T>? GetItemsWith(ItemRow row);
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

    private IReadOnlyList<ItemAction<T>> _actions = [];
    private ItemMenu<T>? _menu;

    // What is open, and for which item. A row can get another item, and the menu is not about that one.
    private Menu? _openedMenu;
    private object? _menuKey;

    // What the strips of the rows were made for.
    private object _look = new();

    public RowActionsPart(ItemsView list, IRowItems<T> items)
    {
        (_list, _items) = (list, items);
        _openMenu = OnContextRequested;
        list.ContextRequested += _openMenu;
    }

    /// <inheritdoc/>
    public override void Update(IReadOnlyList<ItemAction<T>> actions, ItemMenu<T>? menu)
    {
        if (!ReferenceEquals(actions, _actions) || !ReferenceEquals(menu, _menu))
        {
            (_actions, _menu, _look) = (actions, menu, new object());
        }

        var (pointed, menuRow, keyRow) = (_list.PointedRow, _menuRow.Value, FindKeyRow());
        if (menuRow is not null && !Equals(_items.GetKeyOf(menuRow), _menuKey))
        {
            // This is the middle of a frame, in which the keyboard cannot go from the menu to the list.
            _list.SystemWindow!.Application!.Loop.Post(static state => ((Menu)state!).Close(), _openedMenu);
            menuRow = null;
        }

        foreach (var row in _list.Rows.Rows)
        {
            var shows = (ReferenceEquals(row, pointed) || ReferenceEquals(row, menuRow) || ReferenceEquals(row, keyRow))
                && row is { Kind: RowKind.Item, IsLifted: false, IsEdited: false } && (_actions.Count > 0 || _menu is not null);
            if (shows && !ReferenceEquals(row.Strip?.Look, _look))
            {
                row.SetStrip(CreateStrip(row));
            }

            (row.ShowsActions, row.IsMenuOpen) = (shows, ReferenceEquals(row, menuRow));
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
        var buttons = new OverflowRow(menu is null ? more : null) { Spacing = 1, GetImportance = button => ReferenceEquals(button, more) ? int.MaxValue - 1 : 0 };
        foreach (var action in _actions)
        {
            var button = Button.IconOnly(action.CreateCommand(item));
            (button.Kind, button.IsTool, button.IsInRow) = (ButtonKind.Quiet, true, true);
            buttons.Add(action.ShownWhen is { } isShown ? button.IsVisible(() => isShown(item.Value)) : button);
        }

        if (menu is not null)
        {
            buttons.Add(menu.ShownWhen is { } hasMenu ? more.IsVisible(() => hasMenu(item.Value)) : more);
        }

        return new ActionStrip(row, buttons, _look);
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

    private bool Open(ItemRow row, Visual anchor, PointF64? position)
    {
        if (row.Kind != RowKind.Item)
        {
            return false;
        }

        // The menu of the app is about all that is selected. An action is about one item, so it is only in a menu for one.
        var item = _items.GetItemOf(row);
        var (menu, isForOne) = ((Menu?)null, true);
        if (_menu is { } own && own.ShownWhen?.Invoke(item.Value) != false)
        {
            if (_items.GetItemsWith(row) is not { Count: > 0 } items)
            {
                return false;
            }

            (menu, isForOne) = (own.Create(items), items.Count == 1);
        }

        var added = new List<Visual>(_actions.Count + 1);
        foreach (var action in _actions)
        {
            if (isForOne && action.ShownWhen?.Invoke(item.Value) != false)
            {
                added.Add(new MenuItem(action.CreateCommand(item)));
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
        (_menuRow.Value, _openedMenu, _menuKey) = (row, menu, _items.GetKeyOf(row));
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
                (_menuRow.Value, _openedMenu, _menuKey) = (null, null, null);
            }
        }
    }
}
